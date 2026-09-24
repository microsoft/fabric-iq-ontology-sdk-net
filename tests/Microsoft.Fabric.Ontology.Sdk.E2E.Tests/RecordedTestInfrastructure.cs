using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

internal enum RecordedTestMode
{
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
            "record" => RecordedTestMode.Record,
            _ => RecordedTestMode.Playback
        };
    }
}

internal sealed partial class RecordedTestSession : IAsyncDisposable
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
        var repoRoot = FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
        var proxyUri = await TestProxyProcessManager.EnsureStartedAsync(repoRoot).ConfigureAwait(false);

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

        await ConfigureRepositorySanitizersAsync(client, recordingId).ConfigureAwait(false);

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
        }

        return session;
    }

    private static async Task ConfigureRepositorySanitizersAsync(HttpClient client, string recordingId)
    {
        var configuredReplacements = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string key, string replacement) in E2ERecordingVariables.SanitizedValues)
        {
            string configured = TestContext.Parameters.Get(key, string.Empty);
            if (!string.IsNullOrWhiteSpace(configured)
                && !string.Equals(configured, replacement, StringComparison.Ordinal))
            {
                configuredReplacements.TryAdd(configured, replacement);
            }
        }

        string endpoint = TestContext.Parameters.Get("Endpoint", string.Empty).TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(endpoint)
            && !string.Equals(endpoint, "https://api.fabric.microsoft.com", StringComparison.OrdinalIgnoreCase))
        {
            configuredReplacements.TryAdd(endpoint, "https://api.fabric.microsoft.com");
        }

        foreach ((string target, string value) in configuredReplacements)
        {
            await AddSanitizerAsync(
                client,
                recordingId,
                "GeneralStringSanitizer",
                new Dictionary<string, string>
                {
                    ["target"] = target,
                    ["value"] = value
                }).ConfigureAwait(false);
        }

        const string guid = "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}";
        await AddSanitizerAsync(
            client,
            recordingId,
            "GeneralRegexSanitizer",
            new Dictionary<string, string>
            {
                ["regex"] = $"(?<prefix>/(?:ontologies|items|operations)/)(?<id>{guid})",
                ["value"] = "00000001-0000-0040-8000-000000000000",
                ["groupForReplace"] = "id"
            }).ConfigureAwait(false);

        var bodyKeyReplacements = new (string jsonPath, string value)[]
        {
            ("$..id", "00000001-0000-0040-8000-000000000000"),
            ("$..workspaceId", "10000000-0000-0040-8000-000000000000"),
            ("$..folderId", "00000000-0000-0000-0000-000000000000"),
            ("$..sensitivityLabelId", "00000000-0000-0000-0000-000000000000"),
            ("$..requestId", "00000000-0000-0000-0000-000000000000"),
            ("$..createdTimeUtc", "2001-01-01T00:00:00Z"),
            ("$..lastUpdatedTimeUtc", "2001-01-01T00:00:00Z")
        };
        foreach ((string jsonPath, string value) in bodyKeyReplacements)
        {
            await AddSanitizerAsync(
                client,
                recordingId,
                "BodyKeySanitizer",
                new Dictionary<string, string>
                {
                    ["jsonPath"] = jsonPath,
                    ["value"] = value
                }).ConfigureAwait(false);
        }

        var headerReplacements = new (string key, string value)[]
        {
            ("Authorization", "Sanitized"),
            ("Date", "Mon, 01 Jan 2001 00:00:00 GMT"),
            ("RequestId", "00000000-0000-0000-0000-000000000000"),
            ("x-ms-client-request-id", "00000000-0000-0000-0000-000000000000"),
            ("x-ms-operation-id", "00000001-0000-0040-8000-000000000000")
        };
        foreach ((string key, string value) in headerReplacements)
        {
            await AddSanitizerAsync(
                client,
                recordingId,
                "HeaderRegexSanitizer",
                new Dictionary<string, string>
                {
                    ["key"] = key,
                    ["value"] = value
                }).ConfigureAwait(false);
        }

        await AddSanitizerAsync(
            client,
            recordingId,
            "RemoveHeaderSanitizer",
            new Dictionary<string, string>
            {
                ["headersForRemoval"] = string.Join(
                    ",",
                    "home-cluster-uri",
                    "x-ms-current-utc-date",
                    "x-ms-root-activity-id",
                    "x-ms-routing-hint",
                    "x-ms-workload-resource-moniker")
            }).ConfigureAwait(false);
    }

    private static async Task AddSanitizerAsync(
        HttpClient client,
        string recordingId,
        string sanitizer,
        IReadOnlyDictionary<string, string> arguments)
    {
        string body = JsonSerializer.Serialize(arguments, s_jsonOptions);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/Admin/AddSanitizer")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        request.Headers.Add("x-recording-id", recordingId);
        request.Headers.Add("x-abstraction-identifier", sanitizer);

        using var response = await client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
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
        var defaultTransport = fallbackTransport ?? CreateDefaultTransport(_proxyBaseUri);

        return new TestProxyTransport(
            defaultTransport,
            _proxyBaseUri,
            RecordingId,
            Mode == RecordedTestMode.Record ? "record" : "playback");
    }

    public string GenerateId(string prefix)
    {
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
        return number.ToString(CultureInfo.InvariantCulture);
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

        TestContext.Progress.WriteLine($"Recording saved path exists: {File.Exists(RecordingFile)} ({RecordingFile})");
    }

    private static HttpClientTransport CreateDefaultTransport(Uri proxyUri)
    {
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
        var relativePath = Path.Combine("tests", "Microsoft.Fabric.Ontology.Sdk.E2E.Tests", "SessionRecords", safeClass, safeMethod + ".json");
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
                && File.Exists(Path.Combine(probe.FullName, "Microsoft.Fabric.Ontology.Sdk.sln")))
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

}

internal static class TestProxyProcessManager
{
    private static readonly SemaphoreSlim s_lock = new(1, 1);
    private static Process? s_process;
    private static Uri? s_proxyUri;

    public static async Task<Uri> EnsureStartedAsync(string repoRoot)
    {
        if (s_process is not null
            && s_proxyUri is not null
            && !s_process.HasExited
            && await IsAvailableAsync(s_proxyUri).ConfigureAwait(false))
        {
            return s_proxyUri;
        }

        await s_lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (s_process is not null
                && s_proxyUri is not null
                && !s_process.HasExited
                && await IsAvailableAsync(s_proxyUri).ConfigureAwait(false))
            {
                return s_proxyUri;
            }

            var proxyUri = BuildDedicatedProxyUri();
            var process = StartProxyProcess(proxyUri, repoRoot);

            for (var i = 0; i < 30; i++)
            {
                if (await IsAvailableAsync(proxyUri).ConfigureAwait(false))
                {
                    s_process = process;
                    s_proxyUri = proxyUri;
                    return proxyUri;
                }

                await Task.Delay(250).ConfigureAwait(false);
            }

            process.Kill(entireProcessTree: true);
            process.Dispose();
            throw new InvalidOperationException("test-proxy did not become available at " + proxyUri);
        }
        finally
        {
            s_lock.Release();
        }
    }

    private static Uri BuildDedicatedProxyUri()
    {
        var port = GetAvailableLoopbackPort();
        return new Uri($"https://localhost:{port}");
    }

    private static int GetAvailableLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        try
        {
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    private static Process StartProxyProcess(Uri proxyUri, string repoRoot)
    {
        var urlsArgument = $" -- --urls \"{proxyUri.GetLeftPart(UriPartial.Authority)}\"";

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
            s_proxyUri = null;
        }
    }

    private static async Task<bool> IsAvailableAsync(Uri proxyUri)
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
