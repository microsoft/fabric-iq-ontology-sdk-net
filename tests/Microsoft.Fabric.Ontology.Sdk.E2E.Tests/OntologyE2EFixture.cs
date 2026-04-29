using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[SetUpFixture]
internal sealed class OntologyE2ESetup
{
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
    }

    [OneTimeTearDown]
    public void Cleanup()
    {
        TestProxyProcessManager.StopOwnedProcess();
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
        Credential = E2EConfiguration.BuildCredential(recording.Mode, Configuration.Scope);

        if (recording.Mode == RecordedTestMode.Record)
        {
            recording.SetVariable("WorkspaceId", Configuration.WorkspaceId);
        }

        var options = new Microsoft.Fabric.Ontology.Sdk.OntologyClientOptions
        {
            Transport = recording.CreateTransport()
        };

        var enableRestApiLogging = string.Equals(
            TestContext.Parameters.Get("EnableRestApiLogging", default(string)),
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (enableRestApiLogging)
        {
            options.Diagnostics.IsLoggingEnabled = true;
            options.Diagnostics.IsLoggingContentEnabled = true;
            options.Diagnostics.LoggedHeaderNames.Add("RequestId");
            options.Diagnostics.LoggedHeaderNames.Add("x-ms-request-id");
            options.Diagnostics.LoggedHeaderNames.Add("x-ms-public-api-error-code");
            options.Diagnostics.LoggedHeaderNames.Add("x-ms-operation-id");
        }

        Client = Configuration.CreateClient(Credential, options);
    }

    public E2EConfiguration Configuration { get; }
    public TokenCredential Credential { get; }
    public Microsoft.Fabric.Ontology.Sdk.OntologyClient Client { get; }

    public string GenerateDisplayName(string prefix)
    {
        return _recording.GenerateId(prefix);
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
            $"AuthMode={E2EConfiguration.DescribeAuthMode()}; " +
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

    private static Microsoft.Fabric.Ontology.Sdk.Models.Ontology BuildMinimalOntology(string displayName)
    {
        var ontology = new Microsoft.Fabric.Ontology.Sdk.Models.Ontology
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
