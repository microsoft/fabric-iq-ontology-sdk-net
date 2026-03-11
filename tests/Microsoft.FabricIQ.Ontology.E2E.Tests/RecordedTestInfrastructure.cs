using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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
                    $"dotnet tool run test-proxy start -u --storage-location=\"{repoRoot.Replace("\\", "/")}\" -- --urls \"{proxyUri.GetLeftPart(UriPartial.Authority)}\"";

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

        var generated = $"{prefix}_{Math.Abs(prefix.GetHashCode(StringComparison.Ordinal)).ToString()}";
        _variables[$"id:{prefix}"] = generated;
        return generated;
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
            request.Content = JsonContent.Create(_variables, options: s_jsonOptions);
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
                $"tool run test-proxy start -u --storage-location=\"{repoRoot}\"{urlsArgument}",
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
                RedirectStandardOutput = true,
                RedirectStandardError = true,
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
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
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
        }
        finally
        {
            ApplyBaseUri(request, originalBaseUri);
        }
    }

    private void RedirectToTestProxy(HttpMessage message)
    {
        var request = message.Request;
        var upstreamBaseUri = ResolveUpstreamBaseUri(message, request);

        request.Headers.SetValue("x-recording-id", _recordingId);
        request.Headers.SetValue("x-recording-mode", _mode);
        request.Headers.SetValue("x-recording-upstream-base-uri", upstreamBaseUri);

        request.Uri.Scheme = _proxyBaseUri.Scheme;
        request.Uri.Host = _proxyBaseUri.Host;
        request.Uri.Port = _proxyBaseUri.Port;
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
}
