using Azure;
using Azure.Core;
using Azure.Core.Diagnostics;
using Microsoft.FabricIQ.Ontology.Models;
using System.Diagnostics.Tracing;
using System.Text;

namespace Microsoft.FabricIQ.Ontology.E2E.Tests;

[SetUpFixture]
internal sealed class OntologyE2ESetup
{
    private AzureEventSourceListener? _azureListener;
    private HttpEventFileListener? _httpListener;
    private StreamWriter? _logWriter;

    [OneTimeSetUp]
    public void EnsureConfiguration()
    {
        var mode = RecordedTestModeResolver.Resolve();
        var workspaceId = TestContext.Parameters.Get("WorkspaceId", default(string));

        if (mode != RecordedTestMode.Playback && string.IsNullOrWhiteSpace(workspaceId))
        {
            Assert.Ignore(
            "E2E configuration missing. Provide WorkspaceId in runsettings TestRunParameters.");
        }

        InitializeRestLogging();
    }

    [OneTimeTearDown]
    public void Cleanup()
    {
        _httpListener?.Dispose();
        _azureListener?.Dispose();
        _logWriter?.Dispose();
        TestProxyProcessManager.StopOwnedProcess();
    }

    private void InitializeRestLogging()
    {
        var enabled = ReadBoolParameter("EnableRestApiLogging", true);
        if (!enabled)
        {
            return;
        }

        var logPath = ResolveLogPath();
        var logDirectory = Path.GetDirectoryName(logPath);
        if (!string.IsNullOrWhiteSpace(logDirectory))
        {
            Directory.CreateDirectory(logDirectory);
        }

        _logWriter = new StreamWriter(logPath, append: false, encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true
        };

        WriteLog("REST logging enabled");
        WriteLog($"LogPath={logPath}");

        _azureListener = new AzureEventSourceListener((eventArgs, message) =>
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            WriteLog($"[Azure:{eventArgs.EventSource.Name}:{eventArgs.Level}] {message}");
        }, EventLevel.Verbose);

        _httpListener = new HttpEventFileListener(WriteLog);
        TestContext.Progress.WriteLine($"REST API log file: {logPath}");
    }

    private string ResolveLogPath()
    {
        var explicitPath = TestContext.Parameters.Get("RestApiLogPath", default(string));
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            if (Path.IsPathRooted(explicitPath))
            {
                return explicitPath;
            }

            var root = FindRepositoryRoot();
            return root is null ? Path.GetFullPath(explicitPath) : Path.Combine(root, explicitPath);
        }

        var directory = TestContext.Parameters.Get("RestApiLogDirectory", "artifacts/e2e-logs")!;
        var fileName = $"rest-{DateTimeOffset.UtcNow:yyyyMMdd_HHmmss}.log";
        if (Path.IsPathRooted(directory))
        {
            return Path.Combine(directory, fileName);
        }

        var repositoryRoot = FindRepositoryRoot();
        var resolvedDirectory = repositoryRoot is null
            ? Path.GetFullPath(directory)
            : Path.Combine(repositoryRoot, directory);
        return Path.Combine(resolvedDirectory, fileName);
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

    private static bool ReadBoolParameter(string name, bool defaultValue)
    {
        var raw = TestContext.Parameters.Get(name, default(string));
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        return bool.TryParse(raw, out var parsed) ? parsed : defaultValue;
    }

    private void WriteLog(string message)
    {
        var line = $"{DateTimeOffset.UtcNow:O} {message}";
        _logWriter?.WriteLine(line);
    }

    private sealed class HttpEventFileListener : EventListener
    {
        private readonly Action<string> _write;

        public HttpEventFileListener(Action<string> write)
        {
            _write = write;
        }

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (string.Equals(eventSource.Name, "System.Net.Http", StringComparison.Ordinal))
            {
                EnableEvents(eventSource, EventLevel.Informational);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            var eventName = eventData.EventName ?? "<unknown>";
            var sourceName = eventData.EventSource?.Name ?? "System.Net.Http";

            if (eventData.PayloadNames is null || eventData.Payload is null || eventData.Payload.Count == 0)
            {
                _write($"[Http:{sourceName}:{eventName}] <no-payload>");
                return;
            }

            var parts = new List<string>();
            for (var i = 0; i < Math.Min(eventData.PayloadNames.Count, eventData.Payload.Count); i++)
            {
                var key = eventData.PayloadNames[i] ?? $"arg{i}";
                var value = eventData.Payload[i]?.ToString() ?? "<null>";
                parts.Add($"{key}={value}");
            }

            _write($"[Http:{sourceName}:{eventName}] {string.Join(", ", parts)}");
        }
    }
}

internal sealed class OntologyE2EFixture : IDisposable
{
    private const int CreateMaxAttempts = 3;
    private readonly List<string> _ownedItemIds = new();
    private readonly RecordedTestSession _recording;

    public OntologyE2EFixture(RecordedTestSession recording)
    {
        _recording = recording;
        Configuration = E2EConfiguration.Load(recording.Mode, recording.PlaybackVariables);
        Credential = Configuration.BuildCredential(recording.Mode);

        if (recording.Mode == RecordedTestMode.Record)
        {
            recording.SetVariable("WorkspaceId", Configuration.WorkspaceId);
        }

        var options = new Microsoft.FabricIQ.Ontology.OntologyClientOptions
        {
            Transport = recording.CreateTransport()
        };

        Client = Configuration.CreateClient(Credential, options);
    }

    public E2EConfiguration Configuration { get; }
    public TokenCredential Credential { get; }
    public Microsoft.FabricIQ.Ontology.OntologyClient Client { get; }

    public string GenerateDisplayName(string prefix)
    {
        var suffix = _recording.GenerateId(prefix);
        return $"{prefix}_{suffix}";
    }

    public async Task<string> CreateTemporaryOntologyAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var displayName = GenerateDisplayName(prefix);
        Exception? lastFailure = null;

        for (var attempt = 1; attempt <= CreateMaxAttempts; attempt++)
        {
            try
            {
                var created = await Client.CreateOntologyAsync(
                    Configuration.WorkspaceId,
                    displayName,
                    new CreateOntologyOptions
                    {
                        Description = "E2E temporary ontology",
                        Definition = Configuration.IncludeDefinitionOnCreate
                            ? BuildMinimalOntology(displayName)
                            : null
                    },
                    cancellationToken);

                var itemId = created.Value.Id;
                if (string.IsNullOrWhiteSpace(itemId))
                {
                    throw new InvalidOperationException("CreateOntologyAsync returned empty item id.");
                }

                _ownedItemIds.Add(itemId);
                return itemId;
            }
            catch (RequestFailedException ex) when (attempt < CreateMaxAttempts && IsTransientCreateFailure(ex))
            {
                lastFailure = ex;
                var delay = TimeSpan.FromSeconds(attempt * 5);
                TestContext.Progress.WriteLine(
                    $"Create temporary ontology attempt {attempt}/{CreateMaxAttempts} failed. " +
                    $"Retrying in {delay.TotalSeconds:0}s. IncludeDefinitionOnCreate={Configuration.IncludeDefinitionOnCreate}; " +
                    $"Status={ex.Status}; Message={ShortMessage(ex.Message)}");
                await Task.Delay(delay, cancellationToken);
            }
        }

        throw new InvalidOperationException(
            "E2E setup failed to create temporary ontology after retries. " +
            $"WorkspaceId={Configuration.WorkspaceId}; Endpoint={Configuration.Endpoint}; " +
            $"AuthMode={Configuration.DescribeAuthMode()}; " +
            "This usually indicates a Fabric create/import backend failure or insufficient create permissions for the active identity.",
            lastFailure);
    }

    public async Task<OntologyTarget> AcquireUpdateTargetAsync(string prefix, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(Configuration.ExistingOntologyId))
        {
            return new OntologyTarget(Configuration.ExistingOntologyId, false);
        }

        var itemId = await CreateTemporaryOntologyAsync(prefix, cancellationToken);
        return new OntologyTarget(itemId, true);
    }

    public async Task DeleteIfOwnedAsync(OntologyTarget target, CancellationToken cancellationToken = default)
    {
        if (!target.OwnedByFixture)
        {
            return;
        }

        await SafeDeleteAsync(target.ItemId, cancellationToken);
    }

    public void Dispose()
    {
        foreach (var id in _ownedItemIds.ToArray())
        {
            SafeDeleteAsync(id).GetAwaiter().GetResult();
        }
    }

    private async Task SafeDeleteAsync(string itemId, CancellationToken cancellationToken = default)
    {
        try
        {
            await Client.DeleteOntologyAsync(Configuration.WorkspaceId, itemId, cancellationToken);
        }
        catch
        {
            // Keep cleanup best-effort for E2E runs.
        }
        finally
        {
            _ownedItemIds.Remove(itemId);
        }
    }

    private static Microsoft.FabricIQ.Ontology.Models.Ontology BuildMinimalOntology(string displayName)
    {
        var ontology = new Microsoft.FabricIQ.Ontology.Models.Ontology
        {
            DisplayName = displayName,
            Description = "Minimal E2E ontology"
        };

        var entity = new EntityType
        {
            Name = "E2EPump"
        };

        var key = new EntityTypeProperty
        {
            Name = "SerialNumber",
            ValueType = PropertyValueType.String
        };

        entity.AddProperty(key);
        entity.SetEntityKey(key.Id);
        entity.DisplayNamePropertyId = key.Id;
        ontology.AddEntityType(entity);

        return ontology;
    }

    private static bool IsTransientCreateFailure(RequestFailedException ex)
    {
        if (ex.Status is 408 or 429 or 500 or 502 or 503 or 504)
        {
            return true;
        }

        return ex.Message.Contains("Import of the", StringComparison.OrdinalIgnoreCase)
            && ex.Message.Contains("artifact", StringComparison.OrdinalIgnoreCase)
            && ex.Message.Contains("threw an exception", StringComparison.OrdinalIgnoreCase);
    }

    private static string ShortMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "<empty>";
        }

        var collapsed = message.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return collapsed.Length <= 220 ? collapsed : collapsed[..220] + "...";
    }
}

internal readonly record struct OntologyTarget(string ItemId, bool OwnedByFixture);
