using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[TestFixture]
[Category("E2E")]
public sealed class OntologyEndToEndTests
    : IDisposable
{
    private OntologyE2EFixture? _fixture;
    private RecordedTestSession _recording = null!;

    private OntologyE2EFixture Fixture => _fixture
        ?? throw new InvalidOperationException("E2E fixture is not initialized. Ensure SetUp completed successfully.");

    [SetUp]
    public async Task SetUp()
    {
        _recording = await RecordedTestSession.StartAsync();
        _fixture = new OntologyE2EFixture(_recording);
    }

    [TearDown]
    public async Task TearDown()
    {
        Dispose();
        if (_recording is not null)
        {
            await _recording.DisposeAsync();
        }
    }

    public void Dispose()
    {
        _fixture?.Dispose();
        _fixture = null;
    }

    [Test]
    public async Task ListOntologies_ReturnsWorkspaceItems()
    {
        var listed = await Fixture.Client.ListOntologiesAsync(Fixture.Configuration.WorkspaceId);
        Assert.That(listed, Is.Not.Null);
    }

    [Test]
    public async Task CreateAndDeleteOntology_WorksEndToEnd()
    {
        var itemId = await Fixture.CreateTemporaryOntologyAsync("E2E_CreateDelete");

        var loaded = await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId);
        Assert.That(loaded.Value.DisplayName, Is.Not.Null.And.Not.Empty);

        await Fixture.Client.DeleteOntologyAsync(Fixture.Configuration.WorkspaceId, itemId);

        await AssertOntologyEventuallyNotFoundAsync(itemId);
    }

    [Test]
    public async Task CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd()
    {
        var displayName = Fixture.GenerateDisplayName("E2E_NoDef");

        var created = await Fixture.Client.CreateOntologyAsync(
            Fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "E2E create without public definition payload"
            });

        var itemId = created.Value.Id;
        Assert.That(itemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");

        try
        {
            var loaded = await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId!);
            Assert.That(loaded.Value.DisplayName, Is.Not.Null.And.Not.Empty);
        }
        finally
        {
            await Fixture.Client.DeleteOntologyAsync(Fixture.Configuration.WorkspaceId, itemId!);
        }
    }


    [Test]
    public async Task GranularUpdates_WorkAcrossMultipleUpdateCalls()
    {
        var target = await Fixture.AcquireUpdateTargetAsync("E2E_Granular");

        var tableName = "E2EGranularTable";
        var createdEntityName = "E2EGranularEntity";
        var renamedEntityName = "E2EGranularEntityRenamed";
        var primaryPropertyName = "Sku";
        var secondaryPropertyName = "Region";

        try
        {
            var step1 = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;

            var table = new OntologyTable { Name = tableName };
            table.AddColumn(new OntologyColumn { Name = primaryPropertyName, DataType = "string" });
            table.AddColumn(new OntologyColumn { Name = secondaryPropertyName, DataType = "string" });
            step1.AddTable(table);

            var newEntity = new OntologyEntity
            {
                Name = createdEntityName,
                BackingTable = tableName,
                DisplayNameProperty = primaryPropertyName,
            };
            newEntity.KeyProperties.Add(primaryPropertyName);
            newEntity.AddProperty(new OntologyEntityProperty
            {
                Name = primaryPropertyName,
                DataType = "string",
                BackingColumn = new OntologyColumnReference { Table = tableName, Column = primaryPropertyName },
            });
            step1.AddEntity(newEntity);
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, step1);

            var step2 = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityToMutate = step2.Entities.First(e => string.Equals(e.Name, createdEntityName, StringComparison.Ordinal));
            entityToMutate.Name = renamedEntityName;
            entityToMutate.AddProperty(new OntologyEntityProperty
            {
                Name = secondaryPropertyName,
                DataType = "string",
                BackingColumn = new OntologyColumnReference { Table = tableName, Column = secondaryPropertyName },
            });
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, step2);

            var step3 = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityWithSecondary = step3.Entities.First(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));
            var secondary = entityWithSecondary.Properties.First(p => string.Equals(p.Name, secondaryPropertyName, StringComparison.Ordinal));
            entityWithSecondary.Properties.Remove(secondary);
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, step3);

            var step4 = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var entityToRemove = step4.Entities.First(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));
            step4.Entities.Remove(entityToRemove);
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, step4);

            var finalState = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            Assert.That(
                finalState.Entities.Any(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal)),
                Is.False,
                "Expected granular test entity to be removed in final state.");
        }
        finally
        {
            await Fixture.DeleteIfOwnedAsync(target);
        }
    }

    [Test]
    public async Task MultipleUpdates_BetweenGetCalls_WorksEndToEnd()
    {
        var target = await Fixture.AcquireUpdateTargetAsync("E2E_MultiUpdateNoGet");

        var tableName = "E2EBackToBackTable";
        var initialEntityName = "E2EBackToBackEntity";
        var renamedEntityName = "E2EBackToBackEntityRenamed";
        var keyPropertyName = "Code";
        var extraPropertyName = "Category";

        try
        {
            var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;

            var table = new OntologyTable { Name = tableName };
            table.AddColumn(new OntologyColumn { Name = keyPropertyName, DataType = "string" });
            table.AddColumn(new OntologyColumn { Name = extraPropertyName, DataType = "string" });
            ontology.AddTable(table);

            var entity = new OntologyEntity
            {
                Name = initialEntityName,
                BackingTable = tableName,
                DisplayNameProperty = keyPropertyName,
            };
            entity.KeyProperties.Add(keyPropertyName);
            entity.AddProperty(new OntologyEntityProperty
            {
                Name = keyPropertyName,
                DataType = "string",
                BackingColumn = new OntologyColumnReference { Table = tableName, Column = keyPropertyName },
            });
            ontology.AddEntity(entity);
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, ontology);

            var entityToMutate = ontology.Entities.First(e => string.Equals(e.Name, initialEntityName, StringComparison.Ordinal));
            entityToMutate.Name = renamedEntityName;
            entityToMutate.AddProperty(new OntologyEntityProperty
            {
                Name = extraPropertyName,
                DataType = "string",
                BackingColumn = new OntologyColumnReference { Table = tableName, Column = extraPropertyName },
            });
            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, ontology);

            var finalState = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;
            var updatedEntity = finalState.Entities.FirstOrDefault(e => string.Equals(e.Name, renamedEntityName, StringComparison.Ordinal));

            Assert.That(updatedEntity, Is.Not.Null, "Expected renamed entity after consecutive updates without intermediate get.");
            Assert.That(
                updatedEntity!.Properties.Any(p => string.Equals(p.Name, extraPropertyName, StringComparison.Ordinal)),
                Is.True,
                "Expected extra property to be present after second update.");
        }
        finally
        {
            await Fixture.DeleteIfOwnedAsync(target);
        }
    }

    [Test]
    public async Task CreateOntologyWithEntitiesTablesAndRelationship_WorksEndToEnd()
    {
        var target = await Fixture.AcquireUpdateTargetAsync("E2E_Bindings");

        try
        {
            var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;

            // --- Backing table: Holidays ---
            var table = new OntologyTable { Name = "Holidays" };
            table.AddColumn(new OntologyColumn { Name = "CountryOrRegion", DataType = "string" });
            table.AddColumn(new OntologyColumn { Name = "RelatedCountryOrRegion", DataType = "string" });
            table.AddPartition(new OntologyPartition
            {
                Name = "Holidays",
                SourceExpression = "let Source = #table({\"CountryOrRegion\"}, {}) in Source",
            });
            ontology.AddTable(table);

            // --- Entity: Holiday ---
            var entity = new OntologyEntity
            {
                Name = "Holiday",
                BackingTable = "Holidays",
                DisplayNameProperty = "CountryOrRegion",
            };
            entity.KeyProperties.Add("CountryOrRegion");
            entity.AddProperty(new OntologyEntityProperty
            {
                Name = "CountryOrRegion",
                DataType = "string",
                BackingColumn = new OntologyColumnReference { Table = "Holidays", Column = "CountryOrRegion" },
            });
            ontology.AddEntity(entity);

            // --- Relationship: self-referential on the backing table ---
            ontology.AddRelationship(new OntologyRelationship
            {
                Name = "RelatedHoliday",
                FromTable = "Holidays",
                FromColumn = "RelatedCountryOrRegion",
                ToTable = "Holidays",
                ToColumn = "CountryOrRegion",
            });

            await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId, ontology);

            var result = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, target.ItemId)).Value;

            var resultEntity = result.Entities.FirstOrDefault(e => string.Equals(e.Name, "Holiday", StringComparison.Ordinal));
            Assert.That(resultEntity, Is.Not.Null, "Expected Holiday entity after update.");
            Assert.That(resultEntity!.BackingTable, Is.EqualTo("Holidays"));
            Assert.That(
                resultEntity.Properties.Any(p => string.Equals(p.Name, "CountryOrRegion", StringComparison.Ordinal)),
                Is.True,
                "Expected CountryOrRegion property on Holiday entity.");

            var resultTable = result.Tables.FirstOrDefault(t => string.Equals(t.Name, "Holidays", StringComparison.Ordinal));
            Assert.That(resultTable, Is.Not.Null, "Expected Holidays backing table after update.");

            var resultRelationship = result.Relationships.FirstOrDefault(r => string.Equals(r.Name, "RelatedHoliday", StringComparison.Ordinal));
            Assert.That(resultRelationship, Is.Not.Null, "Expected RelatedHoliday relationship after update.");
            Assert.That(resultRelationship!.ToColumn, Is.EqualTo("CountryOrRegion"));
        }
        finally
        {
            await Fixture.DeleteIfOwnedAsync(target);
        }
    }

    private async Task AssertOntologyEventuallyNotFoundAsync(string itemId)
    {
        const int maxAttempts = 6;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId);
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
