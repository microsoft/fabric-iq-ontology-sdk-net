using Azure;
using Microsoft.FabricIQ.Ontology.Models;

namespace Microsoft.FabricIQ.Ontology.E2E.Tests;

[TestFixture]
[Category("E2E")]
public sealed class OntologyEndToEndTests
{
    private OntologyE2EFixture _fixture = null!;
    private RecordedTestSession _recording = null!;

    [SetUp]
    public async Task SetUp()
    {
        _recording = await RecordedTestSession.StartAsync();
        _fixture = new OntologyE2EFixture(_recording);
    }

    [TearDown]
    public async Task TearDown()
    {
        _fixture?.Dispose();
        if (_recording is not null)
        {
            await _recording.DisposeAsync();
        }
    }

    [Test]
    public async Task ListOntologies_ReturnsWorkspaceItems()
    {
        var listed = await _fixture.Client.ListOntologiesAsync(_fixture.Configuration.WorkspaceId);
        Assert.That(listed, Is.Not.Null);
    }

    [Test]
    public async Task CreateAndDeleteOntology_WorksEndToEnd()
    {
        var itemId = await _fixture.CreateTemporaryOntologyAsync("E2E_CreateDelete");

        var loaded = await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, itemId);
        Assert.That(loaded.Value.DisplayName, Is.Not.Null.And.Not.Empty);

        await _fixture.Client.DeleteOntologyAsync(_fixture.Configuration.WorkspaceId, itemId);
    }

    [Test]
    public async Task CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd()
    {
        var displayName = _fixture.GenerateDisplayName("E2E_NoDef");

        var created = await _fixture.Client.CreateOntologyAsync(
            _fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "E2E create without public definition payload"
            });

        var itemId = created.Value.Id;
        Assert.That(itemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");

        try
        {
            var loaded = await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, itemId!);
            Assert.That(loaded.Value.DisplayName, Is.Not.Null.And.Not.Empty);
        }
        finally
        {
            await _fixture.Client.DeleteOntologyAsync(_fixture.Configuration.WorkspaceId, itemId!);
        }
    }

    [Test]
    public async Task GranularUpdates_WorkAcrossMultipleUpdateCalls()
    {
        var target = await _fixture.AcquireUpdateTargetAsync("E2E_Granular");

        var createdEntityName = "E2EGranularEntity";
        var renamedEntityName = "E2EGranularEntityRenamed";
        var primaryPropertyName = "Sku";
        var secondaryPropertyName = "Region";

        try
        {
            var step1 = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var newEntity = new EntityType { Name = createdEntityName };
            var primaryProperty = new EntityTypeProperty
            {
                Name = primaryPropertyName,
                ValueType = PropertyValueType.String
            };

            newEntity.AddProperty(primaryProperty);
            newEntity.SetEntityKey(primaryProperty.Id);
            newEntity.DisplayNamePropertyId = primaryProperty.Id;
            step1.AddEntityType(newEntity);
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, step1);

            var step2 = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityToMutate = step2.EntityTypes.First(e => string.Equals(e.Name, createdEntityName, StringComparison.Ordinal));
            entityToMutate.Name = renamedEntityName;
            entityToMutate.AddProperty(new EntityTypeProperty
            {
                Name = secondaryPropertyName,
                ValueType = PropertyValueType.String
            });
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, step2);

            var step3 = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityWithSecondary = step3.EntityTypes.First(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));
            var secondary = entityWithSecondary.Properties.First(p => string.Equals(p.Name, secondaryPropertyName, StringComparison.Ordinal));
            entityWithSecondary.Properties.Remove(secondary);
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, step3);

            var step4 = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityToRemove = step4.EntityTypes.First(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));
            step4.EntityTypes.Remove(entityToRemove);
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, step4);

            var finalState = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            Assert.That(
                finalState.EntityTypes.Any(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal)),
                Is.False,
                "Expected granular test entity to be removed in final state.");
        }
        finally
        {
            await _fixture.DeleteIfOwnedAsync(target);
        }
    }

    [Test]
    public async Task CreateFailure_ShowsBackendImportEvidence_WhenReproduced()
    {
        var displayName = _fixture.GenerateDisplayName("E2E_Diag");

        try
        {
            var created = await _fixture.Client.CreateOntologyAsync(
                _fixture.Configuration.WorkspaceId,
                displayName,
                new CreateOntologyOptions
                {
                    Description = "Backend failure diagnostic",
                    Definition = BuildMinimalOntology(displayName)
                });

            var createdId = created.Value.Id;
            if (!string.IsNullOrWhiteSpace(createdId))
            {
                await _fixture.Client.DeleteOntologyAsync(_fixture.Configuration.WorkspaceId, createdId);
            }

            Assert.Inconclusive(
                "Create succeeded in this workspace run, so backend import failure was not reproduced for evidence capture.");
        }
        catch (RequestFailedException ex)
        {
            var importFragment = "Import of the";
            var backendTemplateFragment = "threw an exception with this message";

            var messageContainsImportTemplate =
                ex.Message.Contains(importFragment, StringComparison.OrdinalIgnoreCase)
                && ex.Message.Contains("artifact", StringComparison.OrdinalIgnoreCase)
                && ex.Message.Contains(backendTemplateFragment, StringComparison.OrdinalIgnoreCase);

            var hasUnexpandedTemplateTokens =
                ex.Message.Contains("{0}", StringComparison.Ordinal)
                && ex.Message.Contains("{1}", StringComparison.Ordinal)
                && ex.Message.Contains("{2}", StringComparison.Ordinal);

            var foundTemplateInLocalSource = SourceSearch.ContainsInLocalSdkOrTests(importFragment)
                || SourceSearch.ContainsInLocalSdkOrTests(backendTemplateFragment);

            TestContext.Progress.WriteLine("Diagnostic evidence for create/import failure:");
            TestContext.Progress.WriteLine($"- Endpoint: {_fixture.Configuration.Endpoint}");
            TestContext.Progress.WriteLine($"- WorkspaceId: {_fixture.Configuration.WorkspaceId}");
            TestContext.Progress.WriteLine($"- AuthMode: {_fixture.Configuration.DescribeAuthMode()}");
            TestContext.Progress.WriteLine($"- RequestFailedException.Status: {ex.Status}");
            TestContext.Progress.WriteLine($"- RequestFailedException.ErrorCode: {ex.ErrorCode ?? "<null>"}");
            TestContext.Progress.WriteLine($"- Has import failure phrase: {messageContainsImportTemplate}");
            TestContext.Progress.WriteLine($"- Has unexpanded template tokens {{0}}/{{1}}/{{2}}: {hasUnexpandedTemplateTokens}");
            TestContext.Progress.WriteLine($"- Import template found in local SDK/tests source: {foundTemplateInLocalSource}");
            TestContext.Progress.WriteLine($"- Raw message: {ex.Message}");

            Assert.Multiple(() =>
            {
                Assert.That(
                    messageContainsImportTemplate,
                    Is.True,
                    "Expected backend import failure message pattern in RequestFailedException text.");

                Assert.That(
                    hasUnexpandedTemplateTokens,
                    Is.True,
                    "Expected backend template markers {0}/{1}/{2} to be present in the returned message.");

                Assert.That(
                    foundTemplateInLocalSource,
                    Is.False,
                    "The import error template should not be present in local SDK/tests source, indicating remote origin.");
            });
        }
    }

    private static Microsoft.FabricIQ.Ontology.Models.Ontology BuildMinimalOntology(string displayName)
    {
        var ontology = new Microsoft.FabricIQ.Ontology.Models.Ontology
        {
            DisplayName = displayName,
            Description = "Minimal ontology used by E2E diagnostics"
        };

        var entity = new EntityType
        {
            Name = "DiagPump"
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

    private static class SourceSearch
    {
        public static bool ContainsInLocalSdkOrTests(string needle)
        {
            if (string.IsNullOrWhiteSpace(needle))
            {
                return false;
            }

            var root = FindRepositoryRoot();
            if (root is null)
            {
                return false;
            }

            var targets = new[]
            {
                Path.Combine(root, "src"),
                Path.Combine(root, "tests")
            };

            foreach (var target in targets)
            {
                if (!Directory.Exists(target))
                {
                    continue;
                }

                foreach (var file in Directory.EnumerateFiles(target, "*.cs", SearchOption.AllDirectories))
                {
                    var text = File.ReadAllText(file);
                    if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static string? FindRepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "src"))
                    && Directory.Exists(Path.Combine(directory.FullName, "tests"))
                    && File.Exists(Path.Combine(directory.FullName, "Microsoft.FabricIQ.Ontology.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return null;
        }
    }
}
