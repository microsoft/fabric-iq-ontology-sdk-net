using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.FabricIQ.Ontology.E2E.Tests;

internal enum RecordedTestMode
{
    Live,
    Record,
    Playback
}

internal static class RecordedTestModeResolver
{
    public static RecordedTestMode Resolve()
    {
        var raw = TestContext.Parameters.Get("TestMode", "Playback");

        return raw.Trim().ToLowerInvariant() switch
        {
            "live" => RecordedTestMode.Live,
            "record" => RecordedTestMode.Record,
            _ => RecordedTestMode.Playback
        };
    }
}

internal sealed class RecordedTestSession : IAsyncDisposable
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly Uri _proxyBaseUri;
    private readonly Dictionary<string, string> _variables = new(StringComparer.OrdinalIgnoreCase);

    private RecordedTestSession(RecordedTestMode mode, Uri proxyBaseUri, string recordingId, string recordingFile)
    {
        Mode = mode;
        _proxyBaseUri = proxyBaseUri;
        RecordingId = recordingId;
        RecordingFile = recordingFile;
    }

    public RecordedTestMode Mode { get; }
    public string RecordingId { get; }
    public string RecordingFile { get; }
    public IReadOnlyDictionary<string, string> PlaybackVariables => _variables;

    public static async Task<RecordedTestSession> StartAsync()
    {
        var mode = RecordedTestModeResolver.Resolve();
        var proxyUri = ResolveProxyUri();

        if (mode != RecordedTestMode.Live)
        {
            var repoRoot = FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
            var autoStart = ReadBooleanParameter("AutoStartTestProxy", defaultValue: false);
            var available = await TestProxyProcessManager.IsAvailableAsync(proxyUri).ConfigureAwait(false);

            if (!available && autoStart)
            {
                await TestProxyProcessManager.EnsureStartedAsync(proxyUri, repoRoot).ConfigureAwait(false);
                available = await TestProxyProcessManager.IsAvailableAsync(proxyUri).ConfigureAwait(false);
            }

            if (!available)
            {
                var startCommand =
                    $"dotnet tool run test-proxy -- start -u --storage-location=\"{repoRoot.Replace("\\", "/")}\" -- --urls \"{proxyUri.GetLeftPart(UriPartial.Authority)}\"";

                throw new InvalidOperationException(
                    "Recorded mode requires a running test-proxy instance. " +
                    "Start it manually with: " + startCommand + " " +
                    "Or set TestRunParameters AutoStartTestProxy=true.");
            }
        }

        if (mode == RecordedTestMode.Live)
        {
            return new RecordedTestSession(mode, proxyUri, string.Empty, string.Empty);
        }

        using var client = CreateProxyHttpClient(proxyUri);

        var recordingFile = BuildRecordingFilePath();
        TestContext.Progress.WriteLine($"Recording file path: {recordingFile}");
        var payload = new Dictionary<string, string>
        {
            ["x-recording-file"] = recordingFile
        };

        var startPath = mode == RecordedTestMode.Record ? "/Record/Start" : "/Playback/Start";
        var startPayloadJson = JsonSerializer.Serialize(payload, s_jsonOptions);
        using var startRequest = new HttpRequestMessage(HttpMethod.Post, startPath)
        {
            Content = new StringContent(startPayloadJson, Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(startRequest).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var startResponseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(startResponseBody))
        {
            TestContext.Progress.WriteLine($"{startPath} response body: {startResponseBody}");
        }

        var recordingId = response.Headers.TryGetValues("x-recording-id", out var values)
            ? values.FirstOrDefault() ?? string.Empty
            : string.Empty;

        if (string.IsNullOrWhiteSpace(recordingId))
        {
            throw new InvalidOperationException("Test proxy did not return x-recording-id.");
        }

        var session = new RecordedTestSession(mode, proxyUri, recordingId, recordingFile);

        await ConfigureRequestMatcherAsync(client, recordingId).ConfigureAwait(false);

        if (mode == RecordedTestMode.Record)
        {
            await ConfigureGuidCompatibilitySanitizersAsync(client, recordingId).ConfigureAwait(false);
        }

        if (mode == RecordedTestMode.Playback)
        {
            if (!string.IsNullOrWhiteSpace(startResponseBody))
            {
                var vars = JsonSerializer.Deserialize<Dictionary<string, string>>(startResponseBody, s_jsonOptions);
                if (vars is not null)
                {
                    foreach (var item in vars)
                    {
                        session._variables[item.Key] = item.Value;
                    }
                }
            }

            await ConfigureGuidCompatibilitySanitizersAsync(client, recordingId).ConfigureAwait(false);
        }

        return session;
    }

    private static async Task ConfigureGuidCompatibilitySanitizersAsync(HttpClient client, string recordingId)
    {
        // Keep public recordings privacy-safe while preserving GUID-compatible values
        // for SDK model deserialization during playback.
        var replacements = new (string regex, string value)[]
        {
            ("\"id\"\\s*:\\s*\"Sanitized\"", "\"id\":\"00000001-0000-0040-8000-000000000000\""),
            ("\"workspaceId\"\\s*:\\s*\"Sanitized\"", "\"workspaceId\":\"00000000-0000-0000-0000-000000000000\""),
            ("\"folderId\"\\s*:\\s*\"Sanitized\"", "\"folderId\":\"00000000-0000-0000-0000-000000000000\""),
            ("\"sensitivityLabelId\"\\s*:\\s*\"Sanitized\"", "\"sensitivityLabelId\":\"00000000-0000-0000-0000-000000000000\"")
        };

        foreach (var (regex, value) in replacements)
        {
            try
            {
                var body = JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["regex"] = regex,
                    ["value"] = value,
                    ["groupForReplace"] = "0"
                }, s_jsonOptions);

                using var request = new HttpRequestMessage(HttpMethod.Post, "/Admin/AddSanitizer")
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };

                request.Headers.Add("x-recording-id", recordingId);
                request.Headers.Add("x-abstraction-identifier", "BodyRegexSanitizer");

                using var response = await client.SendAsync(request).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
            }
            catch (Exception ex)
            {
                TestContext.Progress.WriteLine($"Playback compatibility sanitizer skipped: {ex.Message}");
            }
        }
    }

    private static async Task ConfigureRequestMatcherAsync(HttpClient client, string recordingId)
    {
        var endpoints = new[]
        {
            "/Admin/AddMatcher",
            "/Admin/SetMatcher",
            "/Admin/AddBodilessMatcher"
        };

        foreach (var endpoint in endpoints)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };

                request.Headers.Add("x-recording-id", recordingId);
                request.Headers.Add("x-abstraction-identifier", "BodilessMatcher");

                using var response = await client.SendAsync(request).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch
            {
                // Try the next known endpoint variant.
            }
        }

        TestContext.Progress.WriteLine("Matcher configuration skipped: no compatible matcher endpoint found.");
    }

    public HttpPipelineTransport CreateTransport(HttpPipelineTransport? fallbackTransport = null)
    {
        var defaultTransport = fallbackTransport ?? CreateDefaultTransport(Mode, _proxyBaseUri);

        if (Mode == RecordedTestMode.Live)
        {
            return defaultTransport;
        }

        return new TestProxyTransport(
            defaultTransport,
            _proxyBaseUri,
            RecordingId,
            Mode == RecordedTestMode.Record ? "record" : "playback");
    }

    public string GenerateId(string prefix)
    {
        if (Mode == RecordedTestMode.Live)
        {
            return $"{prefix}_{Guid.NewGuid():N}";
        }

        if (_variables.TryGetValue($"id:{prefix}", out var existing))
        {
            return existing;
        }

        var generated = $"{prefix}_{ComputeStableNumericSuffix(prefix)}";
        _variables[$"id:{prefix}"] = generated;
        return generated;
    }

    private static string ComputeStableNumericSuffix(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        var number = BitConverter.ToUInt32(bytes, 0);
        return number.ToString();
    }

    public void SetVariable(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        _variables[key] = value;
    }

    public async ValueTask DisposeAsync()
    {
        if (Mode == RecordedTestMode.Live)
        {
            return;
        }

        using var client = CreateProxyHttpClient(_proxyBaseUri);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            Mode == RecordedTestMode.Record ? "/Record/Stop" : "/Playback/Stop");

        request.Headers.Add("x-recording-id", RecordingId);
        request.Headers.Add("x-recording-save", bool.TrueString);

        if (Mode == RecordedTestMode.Record)
        {
            var variablesJson = JsonSerializer.Serialize(_variables, s_jsonOptions);
            request.Content = new StringContent(variablesJson, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var stopResponseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(stopResponseBody))
        {
            TestContext.Progress.WriteLine($"/{(Mode == RecordedTestMode.Record ? "Record" : "Playback")}/Stop response body: {stopResponseBody}");
        }

        if (Mode == RecordedTestMode.Record)
        {
            SanitizeRecordingFileForRepository(RecordingFile);
        }

        TestContext.Progress.WriteLine($"Recording saved path exists: {File.Exists(RecordingFile)} ({RecordingFile})");
    }

    private static void SanitizeRecordingFileForRepository(string recordingFile)
    {
        if (string.IsNullOrWhiteSpace(recordingFile) || !File.Exists(recordingFile))
        {
            return;
        }

        try
        {
            var root = JsonNode.Parse(File.ReadAllText(recordingFile));
            if (root is not JsonObject rootObject)
            {
                return;
            }

            var entries = rootObject["Entries"] as JsonArray;
            if (entries is not null)
            {
                var idReplacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var ontologyUriIdReplacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                for (var i = 0; i < entries.Count; i++)
                {
                    if (entries[i] is not JsonObject entry)
                    {
                        continue;
                    }

                    if (entry["ResponseHeaders"] is JsonObject responseHeaders)
                    {
                        responseHeaders["Date"] = "Mon, 01 Jan 2001 00:00:00 GMT";
                        responseHeaders["RequestId"] = "00000000-0000-0000-0000-000000000000";
                        if (responseHeaders.ContainsKey("home-cluster-uri"))
                        {
                            responseHeaders["home-cluster-uri"] = "https://Sanitized.fabric.microsoft.com/";
                        }

                        if (responseHeaders.TryGetPropertyValue("Location", out var locationNode)
                            && locationNode is JsonValue locationValue
                            && locationValue.TryGetValue<string>(out var location)
                            && !string.IsNullOrWhiteSpace(location))
                        {
                            var sanitizedLocation = "https://api.fabric.microsoft.com/";

                            if (Uri.TryCreate(location, UriKind.Absolute, out var locationUri)
                                && !string.IsNullOrWhiteSpace(locationUri.AbsolutePath)
                                && !string.Equals(locationUri.AbsolutePath, "/", StringComparison.Ordinal))
                            {
                                sanitizedLocation = $"https://api.fabric.microsoft.com{locationUri.PathAndQuery}";
                            }
                            else if (responseHeaders.TryGetPropertyValue("x-ms-operation-id", out var opIdNode)
                                && opIdNode is JsonValue opIdValue
                                && opIdValue.TryGetValue<string>(out var opId)
                                && !string.IsNullOrWhiteSpace(opId))
                            {
                                sanitizedLocation = $"https://api.fabric.microsoft.com/v1/operations/{opId}";
                            }

                            responseHeaders["Location"] = sanitizedLocation;
                        }
                    }

                    if (entry.TryGetPropertyValue("RequestUri", out var requestUriNode)
                        && requestUriNode is JsonValue requestUriValue
                        && requestUriValue.TryGetValue<string>(out var requestUri)
                        && !string.IsNullOrWhiteSpace(requestUri))
                    {
                        var rewrittenUri = RewriteOntologyUriIds(requestUri, ontologyUriIdReplacements);
                        // Sanitize workspace IDs in the request URI to avoid environment-specific identifiers in recordings.
                        var sanitizedWorkspaceUri = Regex.Replace(
                            rewrittenUri,
                            @"(?<=/workspaces/)[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
                            "00000000-0000-0000-0000-000000000000");
                        entry["RequestUri"] = ApplyIdReplacementsToUri(sanitizedWorkspaceUri, idReplacements);
                    }

                    var displayNameCounter = 0;
                    var ontologyIdCounter = 0;
                    SanitizeJsonNode(entry["ResponseBody"], ref displayNameCounter, ref ontologyIdCounter, idReplacements);
                }

            }

            if (rootObject["Variables"] is JsonObject variables)
            {
                var variableKeys = variables.Select(kvp => kvp.Key).ToList();
                foreach (var key in variableKeys)
                {
                    if (string.Equals(key, "WorkspaceId", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(key, "workspaceId", StringComparison.OrdinalIgnoreCase))
                    {
                        variables[key] = "00000000-0000-0000-0000-000000000000";
                    }
                }
            }

            var output = rootObject.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(recordingFile, output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex)
        {
            TestContext.Progress.WriteLine($"Recording sanitization skipped due to error: {ex.Message}");
        }
    }

    private static void SanitizeJsonNode(
        JsonNode? node,
        ref int displayNameCounter,
        ref int ontologyIdCounter,
        Dictionary<string, string> idReplacements)
    {
        if (node is JsonObject obj)
        {
            var keys = obj.Select(kvp => kvp.Key).ToList();
            foreach (var key in keys)
            {
                var child = obj[key];

                if (string.Equals(key, "workspaceId", StringComparison.OrdinalIgnoreCase))
                {
                    obj[key] = "00000000-0000-0000-0000-000000000000";
                    continue;
                }

                if (string.Equals(key, "displayName", StringComparison.OrdinalIgnoreCase))
                {
                    displayNameCounter++;
                    obj[key] = $"SanitizedOntology{displayNameCounter:D3}";
                    continue;
                }

                if (string.Equals(key, "id", StringComparison.OrdinalIgnoreCase)
                    && child is JsonValue idValue
                    && idValue.TryGetValue<string>(out var idText)
                    && !string.IsNullOrWhiteSpace(idText))
                {
                    ontologyIdCounter++;
                    var replacement = BuildDeterministicGuidFromCounter(ontologyIdCounter).ToString();
                    idReplacements[idText] = replacement;
                    obj[key] = replacement;
                    continue;
                }

                if (string.Equals(key, "folderId", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "sensitivityLabelId", StringComparison.OrdinalIgnoreCase))
                {
                    obj[key] = "00000000-0000-0000-0000-000000000000";
                    continue;
                }

                SanitizeJsonNode(child, ref displayNameCounter, ref ontologyIdCounter, idReplacements);
            }
        }
        else if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                SanitizeJsonNode(array[i], ref displayNameCounter, ref ontologyIdCounter, idReplacements);
            }
        }
    }

    private static string ApplyIdReplacementsToUri(string uri, Dictionary<string, string> idReplacements)
    {
        if (idReplacements.Count == 0)
        {
            return uri;
        }

        var rewritten = uri;
        foreach (var pair in idReplacements)
        {
            if (!Guid.TryParse(pair.Key, out _))
            {
                continue;
            }

            rewritten = rewritten.Replace(pair.Key, pair.Value, StringComparison.OrdinalIgnoreCase);
        }

        return rewritten;
    }

    private static string RewriteOntologyUriIds(
        string uri,
        Dictionary<string, string> ontologyUriIdReplacements)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return uri;
        }

        return Regex.Replace(
            uri,
            @"/ontologies/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})",
            match =>
            {
                var original = match.Groups[1].Value;
                if (!ontologyUriIdReplacements.TryGetValue(original, out var replacement))
                {
                    replacement = BuildDeterministicGuidFromCounter(ontologyUriIdReplacements.Count + 1).ToString();
                    ontologyUriIdReplacements[original] = replacement;
                }

                return $"/ontologies/{replacement}";
            },
            RegexOptions.CultureInvariant);
    }

    private static Guid BuildDeterministicGuidFromCounter(int counter)
    {
        Span<byte> bytes = stackalloc byte[16];
        BitConverter.TryWriteBytes(bytes.Slice(0, 4), counter);
        bytes[6] = 0x40;
        bytes[8] = 0x80;
        return new Guid(bytes);
    }

    private static Uri ResolveProxyUri()
    {
        var raw = TestContext.Parameters.Get("TestProxyUrl", default(string));
        if (!string.IsNullOrWhiteSpace(raw) && Uri.TryCreate(raw, UriKind.Absolute, out var parsed))
        {
            return parsed;
        }

        return new Uri("https://localhost:5001");
    }

    private static HttpPipelineTransport CreateDefaultTransport(RecordedTestMode mode, Uri proxyUri)
    {
        if (mode == RecordedTestMode.Live)
        {
            return new HttpClientTransport();
        }

        if (string.Equals(proxyUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && proxyUri.IsLoopback)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                    request?.RequestUri is not null && request.RequestUri.IsLoopback
            };

            return new HttpClientTransport(new HttpClient(handler));
        }

        return new HttpClientTransport();
    }

    private static string BuildRecordingFilePath()
    {
        var className = TestContext.CurrentContext.Test.ClassName ?? "UnknownClass";
        var methodName = TestContext.CurrentContext.Test.MethodName ?? TestContext.CurrentContext.Test.Name;

        var safeClass = SanitizePathSegment(className.Split('.').Last());
        var safeMethod = SanitizePathSegment(methodName);
        var relativePath = Path.Combine("tests", "Microsoft.FabricIQ.Ontology.E2E.Tests", "SessionRecords", safeClass, safeMethod + ".json");
        var repoRoot = FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
        return Path.GetFullPath(Path.Combine(repoRoot, relativePath));
    }

    private static string SanitizePathSegment(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars);
    }

    private static string? FindRepositoryRoot()
    {
        var probe = new DirectoryInfo(AppContext.BaseDirectory);
        while (probe is not null)
        {
            if (Directory.Exists(Path.Combine(probe.FullName, "src"))
                && Directory.Exists(Path.Combine(probe.FullName, "tests"))
                && File.Exists(Path.Combine(probe.FullName, "Microsoft.FabricIQ.Ontology.sln")))
            {
                return probe.FullName;
            }

            probe = probe.Parent;
        }

        return null;
    }

    private static HttpClient CreateProxyHttpClient(Uri proxyUri)
    {
        if (string.Equals(proxyUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && proxyUri.IsLoopback)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                    request?.RequestUri is not null && request.RequestUri.IsLoopback
            };

            return new HttpClient(handler) { BaseAddress = proxyUri };
        }

        return new HttpClient { BaseAddress = proxyUri };
    }

    private static bool ReadBooleanParameter(string name, bool defaultValue)
    {
        var raw = TestContext.Parameters.Get(name, default(string));
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        return bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

}

internal static class TestProxyProcessManager
{
    private static readonly SemaphoreSlim s_lock = new(1, 1);
    private static Process? s_process;

    public static async Task EnsureStartedAsync(Uri proxyUri, string repoRoot)
    {
        if (await IsAvailableAsync(proxyUri).ConfigureAwait(false))
        {
            return;
        }

        await s_lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (await IsAvailableAsync(proxyUri).ConfigureAwait(false))
            {
                return;
            }

            var process = StartProxyProcess(proxyUri, repoRoot);

            for (var i = 0; i < 30; i++)
            {
                if (await IsAvailableAsync(proxyUri).ConfigureAwait(false))
                {
                    s_process = process;
                    return;
                }

                await Task.Delay(250).ConfigureAwait(false);
            }

            throw new InvalidOperationException("test-proxy did not become available at " + proxyUri);
        }
        finally
        {
            s_lock.Release();
        }
    }

    private static Process StartProxyProcess(Uri proxyUri, string repoRoot)
    {
        var urlsArgument = $" -- --urls \"{proxyUri.GetLeftPart(UriPartial.Authority)}\"";

        // Allow explicit path to proxy executable or DLL via NUnit runsettings.
        var explicitProxyPath = TestContext.Parameters.Get("TestProxyPath", default(string));
        if (!string.IsNullOrWhiteSpace(explicitProxyPath))
        {
            if (explicitProxyPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                return StartProcess(
                    "dotnet",
                    $"\"{explicitProxyPath}\" start -u --storage-location=\"{repoRoot}\"{urlsArgument}",
                    repoRoot);
            }

            return StartProcess(
                explicitProxyPath,
                $"start -u --storage-location=\"{repoRoot}\"{urlsArgument}",
                repoRoot);
        }

        // Preferred local-dev pattern: use local tool manifest when available.
        TryRunDotnetToolRestore(repoRoot);

        try
        {
            return StartProcess(
                "dotnet",
                    $"tool run test-proxy -- start -u --storage-location=\"{repoRoot}\"{urlsArgument}",
                repoRoot);
        }
        catch
        {
            // Fallback: use a globally installed standalone command if present.
            return StartProcess(
                "test-proxy",
                $"start -u --storage-location=\"{repoRoot}\"{urlsArgument}",
                repoRoot);
        }
    }

    private static Process StartProcess(string fileName, string arguments, string workingDirectory)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                CreateNoWindow = true
            }
        };

        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start process: {fileName} {arguments}");
        }

        return process;
    }

    private static void TryRunDotnetToolRestore(string repoRoot)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "tool restore",
                    WorkingDirectory = repoRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                    CreateNoWindow = true
                }
            };

            if (!process.Start())
            {
                return;
            }

            process.WaitForExit(6000);
        }
        catch
        {
            // Best effort restore only.
        }
    }

    public static void StopOwnedProcess()
    {
        if (s_process is null)
        {
            return;
        }

        try
        {
            if (!s_process.HasExited)
            {
                s_process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best effort cleanup.
        }
        finally
        {
            s_process.Dispose();
            s_process = null;
        }
    }

    public static async Task<bool> IsAvailableAsync(Uri proxyUri)
    {
        try
        {
            using var client = CreateProxyHttpClient(proxyUri);
            client.Timeout = TimeSpan.FromMilliseconds(500);
            using var response = await client.GetAsync("/Info/Available").ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static HttpClient CreateProxyHttpClient(Uri proxyUri)
    {
        if (string.Equals(proxyUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && proxyUri.IsLoopback)
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                    request?.RequestUri is not null && request.RequestUri.IsLoopback
            };

            return new HttpClient(handler) { BaseAddress = proxyUri };
        }

        return new HttpClient { BaseAddress = proxyUri };
    }
}

internal sealed class TestProxyTransport : HttpPipelineTransport
{
    private const string UpstreamBaseUriProperty = "TestProxyTransport.UpstreamBaseUri";

    private readonly HttpPipelineTransport _inner;
    private readonly Uri _proxyBaseUri;
    private readonly string _recordingId;
    private readonly string _mode;
    private string? _lastOperationId;
    private int _rootPollCountForOperation;

    public TestProxyTransport(HttpPipelineTransport inner, Uri proxyBaseUri, string recordingId, string mode)
    {
        _inner = inner;
        _proxyBaseUri = proxyBaseUri;
        _recordingId = recordingId;
        _mode = mode;
    }

    public override Request CreateRequest() => _inner.CreateRequest();

    public override void Process(HttpMessage message)
    {
        var request = message.Request;
        var originalBaseUri = CaptureBaseUri(request.Uri);

        RedirectToTestProxy(message);
        try
        {
            _inner.Process(message);
            CaptureOperationId(message);
        }
        finally
        {
            ApplyBaseUri(request, originalBaseUri);
        }
    }

    public override ValueTask ProcessAsync(HttpMessage message)
    {
        return ProcessAsyncCore(message);
    }

    private async ValueTask ProcessAsyncCore(HttpMessage message)
    {
        var request = message.Request;
        var originalBaseUri = CaptureBaseUri(request.Uri);

        RedirectToTestProxy(message);
        try
        {
            await _inner.ProcessAsync(message).ConfigureAwait(false);
            CaptureOperationId(message);
        }
        finally
        {
            ApplyBaseUri(request, originalBaseUri);
        }
    }

    private void RedirectToTestProxy(HttpMessage message)
    {
        var request = message.Request;
        NormalizeOperationPollRequest(request);
        var upstreamBaseUri = ResolveUpstreamBaseUri(message, request);

        request.Headers.SetValue("x-recording-id", _recordingId);
        request.Headers.SetValue("x-recording-mode", _mode);
        request.Headers.SetValue("x-recording-upstream-base-uri", upstreamBaseUri);

        request.Uri.Scheme = _proxyBaseUri.Scheme;
        request.Uri.Host = _proxyBaseUri.Host;
        request.Uri.Port = _proxyBaseUri.Port;
    }

    private void NormalizeOperationPollRequest(Request request)
    {
        if (request.Method != RequestMethod.Get)
        {
            return;
        }

        var path = request.Uri.Path;
        if (!string.Equals(path, "/", StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(_lastOperationId))
        {
            return;
        }

        if (_rootPollCountForOperation == 0)
        {
            request.Uri.Path = $"/v1/operations/{_lastOperationId}";
        }
        else
        {
            request.Uri.Path = $"/v1/operations/{_lastOperationId}/result";
        }

        _rootPollCountForOperation++;
    }

    private static string ResolveUpstreamBaseUri(HttpMessage message, Request request)
    {
        if (message.TryGetProperty(UpstreamBaseUriProperty, out var existing)
            && existing is string upstreamBaseUri
            && !string.IsNullOrWhiteSpace(upstreamBaseUri))
        {
            return upstreamBaseUri;
        }

        var captured = CaptureBaseUri(request.Uri).GetLeftPart(UriPartial.Authority);
        message.SetProperty(UpstreamBaseUriProperty, captured);
        return captured;
    }

    private static Uri CaptureBaseUri(RequestUriBuilder uri)
    {
        return new UriBuilder(uri.Scheme, uri.Host, uri.Port).Uri;
    }

    private static void ApplyBaseUri(Request request, Uri baseUri)
    {
        request.Uri.Scheme = baseUri.Scheme;
        request.Uri.Host = baseUri.Host;
        request.Uri.Port = baseUri.Port;
    }

    private void CaptureOperationId(HttpMessage message)
    {
        if (message.Response.Headers.TryGetValue("x-ms-operation-id", out var operationId)
            && !string.IsNullOrWhiteSpace(operationId))
        {
            if (!string.Equals(_lastOperationId, operationId, StringComparison.OrdinalIgnoreCase))
            {
                _rootPollCountForOperation = 0;
            }

            _lastOperationId = operationId;
        }
    }
}
