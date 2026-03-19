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

        await AssertOntologyEventuallyNotFoundAsync(itemId);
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
    public async Task MultipleUpdates_BetweenGetCalls_WorksEndToEnd()
    {
        var target = await _fixture.AcquireUpdateTargetAsync("E2E_MultiUpdateNoGet");

        var initialEntityName = "E2EBackToBackEntity";
        var renamedEntityName = "E2EBackToBackEntityRenamed";
        var keyPropertyName = "Code";
        var extraPropertyName = "Category";

        try
        {
            var ontology = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;

            var entity = new EntityType { Name = initialEntityName };
            var keyProperty = new EntityTypeProperty
            {
                Name = keyPropertyName,
                ValueType = PropertyValueType.String
            };

            entity.AddProperty(keyProperty);
            entity.SetEntityKey(keyProperty.Id);
            entity.DisplayNamePropertyId = keyProperty.Id;
            ontology.AddEntityType(entity);
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, ontology);

            var entityToMutate = ontology.EntityTypes.First(e => string.Equals(e.Name, initialEntityName, StringComparison.Ordinal));
            entityToMutate.Name = renamedEntityName;
            entityToMutate.AddProperty(new EntityTypeProperty
            {
                Name = extraPropertyName,
                ValueType = PropertyValueType.String
            });
            await _fixture.Client.UpdateOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId, ontology);

            var finalState = (await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var updatedEntity = finalState.EntityTypes.FirstOrDefault(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));

            Assert.That(updatedEntity, Is.Not.Null, "Expected renamed entity after consecutive updates without intermediate get.");
            Assert.That(
                updatedEntity!.Properties.Any(p => string.Equals(p.Name, extraPropertyName, StringComparison.Ordinal)),
                Is.True,
                "Expected extra property to be present after second update.");
        }
        finally
        {
            await _fixture.DeleteIfOwnedAsync(target);
        }
    }

    private async Task AssertOntologyEventuallyNotFoundAsync(string itemId)
    {
        const int maxAttempts = 6;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await _fixture.Client.GetOntologyAsync(_fixture.Configuration.WorkspaceId, itemId);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                return;
            }

            if (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }

        Assert.Fail("Expected GetOntologyAsync to return 404 Not Found after delete.");
    }
}
