using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[TestFixture]
[Category("E2E_Scale")]
[Explicit("Scale tests are opt-in only. Run explicitly to execute scale scenarios.")]
public sealed class OntologyScaleEndToEndTests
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
    public async Task Create100EntitiesAnd100Relationships_RecordMode_LeavesOntology()
    {
        // Use a non-deterministic name so repeated record runs do not conflict with prior undeleted ontologies.
        var displayName = $"E2E_Bulk100_NoCleanup_{Guid.NewGuid():N}";
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Creating ontology: {displayName}");

        var created = await Fixture.Client.CreateOntologyAsync(
            Fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "E2E bulk graph test: 100 entities + 100 relationships; intentionally not deleted"
            });

        var createdItemId = created.Value.Id;
        Assert.That(createdItemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");
        var itemId = createdItemId!;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology created: {itemId}");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching initial ontology state...");
        var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Initial ontology fetched");
        var entityNames = new List<string>(capacity: 100);
        var relationshipNames = new List<string>(capacity: 100);
        var entityIds = new List<long>(capacity: 100);

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 100 entities in-memory...");
        for (var i = 0; i < 100; i++)
        {
            var entityName = $"E2EBulkEntity{i:D3}";
            var keyProperty = new EntityTypeProperty
            {
                Name = $"Key_{i:D3}",
                ValueType = PropertyValueType.String
            };

            var entity = new EntityType
            {
                Name = entityName
            };

            entity.AddProperty(keyProperty);
            entity.SetEntityKey(keyProperty.Id);
            entity.DisplayNamePropertyId = keyProperty.Id;

            ontology.AddEntityType(entity);
            entityNames.Add(entityName);
            entityIds.Add(entity.Id);
            
            if ((i + 1) % 25 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/100 entities");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 100 entities added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 100 relationships in-memory...");
        for (var i = 0; i < 100; i++)
        {
            var relationshipName = $"E2EBulkRel{i:D3}";
            var relationship = new RelationshipType
            {
                Name = relationshipName,
                SourceEntityTypeId = entityIds[i],
                TargetEntityTypeId = entityIds[(i + 1) % entityIds.Count]
            };

            ontology.AddRelationshipType(relationship);
            relationshipNames.Add(relationshipName);
            
            if ((i + 1) % 25 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/100 relationships");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 100 relationships added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] *** CALLING UpdateOntologyAsync with 100 entities + 100 relationships ***");
        var updateStart = DateTime.UtcNow;
        await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, itemId, ontology);
        var updateElapsed = DateTime.UtcNow - updateStart;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] UpdateOntologyAsync COMPLETED in {updateElapsed.TotalSeconds:F2}s");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching updated ontology to verify persisted state...");
        var updated = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updated ontology fetched. Checking entity/relationship counts...");
        
        var entitiesInResponse = updated.EntityTypes.Count;
        var relationshipsInResponse = updated.RelationshipTypes.Count;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology contains {entitiesInResponse} entities and {relationshipsInResponse} relationships");
        
        Assert.That(
            entityNames.All(name => updated.EntityTypes.Any(e => string.Equals(e.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 100 generated entities to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 100 entities verified");
        
        Assert.That(
            relationshipNames.All(name => updated.RelationshipTypes.Any(r => string.Equals(r.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 100 generated relationships to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 100 relationships verified");

        // Intentionally do not delete the created ontology so it remains for post-run inspection.
        TestContext.Progress.WriteLine($"Leaving ontology undeleted by design. ItemId={itemId}; DisplayName={displayName}");

        // Disable fixture disposal for this test instance so owned resources are not auto-deleted.
        _fixture = null;
    }

    [Test]
    public async Task Create300EntitiesAnd300Relationships_RecordMode_LeavesOntology()
    {
        // Use a non-deterministic name so repeated record runs do not conflict with prior undeleted ontologies.
        var displayName = $"E2E_Bulk300_NoCleanup_{Guid.NewGuid():N}";
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Creating ontology: {displayName}");

        var created = await Fixture.Client.CreateOntologyAsync(
            Fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "E2E bulk graph test: 300 entities + 300 relationships; intentionally not deleted"
            });

        var createdItemId = created.Value.Id;
        Assert.That(createdItemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");
        var itemId = createdItemId!;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology created: {itemId}");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching initial ontology state...");
        var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Initial ontology fetched");
        var entityNames = new List<string>(capacity: 300);
        var relationshipNames = new List<string>(capacity: 300);
        var entityIds = new List<long>(capacity: 300);

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 300 entities in-memory...");
        for (var i = 0; i < 300; i++)
        {
            var entityName = $"E2EBulkEntity{i:D3}";
            var keyProperty = new EntityTypeProperty
            {
                Name = $"Key_{i:D3}",
                ValueType = PropertyValueType.String
            };

            var entity = new EntityType
            {
                Name = entityName
            };

            entity.AddProperty(keyProperty);
            entity.SetEntityKey(keyProperty.Id);
            entity.DisplayNamePropertyId = keyProperty.Id;

            ontology.AddEntityType(entity);
            entityNames.Add(entityName);
            entityIds.Add(entity.Id);
            
            if ((i + 1) % 75 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/300 entities");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 300 entities added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 300 relationships in-memory...");
        for (var i = 0; i < 300; i++)
        {
            var relationshipName = $"E2EBulkRel{i:D3}";
            var relationship = new RelationshipType
            {
                Name = relationshipName,
                SourceEntityTypeId = entityIds[i],
                TargetEntityTypeId = entityIds[(i + 1) % entityIds.Count]
            };

            ontology.AddRelationshipType(relationship);
            relationshipNames.Add(relationshipName);
            
            if ((i + 1) % 75 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/300 relationships");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 300 relationships added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] *** CALLING UpdateOntologyAsync with 300 entities + 300 relationships ***");
        var updateStart = DateTime.UtcNow;
        await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, itemId, ontology);
        var updateElapsed = DateTime.UtcNow - updateStart;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] UpdateOntologyAsync COMPLETED in {updateElapsed.TotalSeconds:F2}s");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching updated ontology to verify persisted state...");
        var updated = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updated ontology fetched. Checking entity/relationship counts...");
        
        var entitiesInResponse = updated.EntityTypes.Count;
        var relationshipsInResponse = updated.RelationshipTypes.Count;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology contains {entitiesInResponse} entities and {relationshipsInResponse} relationships");
        
        Assert.That(
            entityNames.All(name => updated.EntityTypes.Any(e => string.Equals(e.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 300 generated entities to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 300 entities verified");
        
        Assert.That(
            relationshipNames.All(name => updated.RelationshipTypes.Any(r => string.Equals(r.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 300 generated relationships to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 300 relationships verified");

        // Intentionally do not delete the created ontology so it remains for post-run inspection.
        TestContext.Progress.WriteLine($"Leaving ontology undeleted by design. ItemId={itemId}; DisplayName={displayName}");

        // Disable fixture disposal for this test instance so owned resources are not auto-deleted.
        _fixture = null;
    }

    [Test]
    public async Task Create500EntitiesAnd500Relationships_RecordMode_LeavesOntology()
    {
        // Use a non-deterministic name so repeated record runs do not conflict with prior undeleted ontologies.
        var displayName = $"E2E_Bulk500_NoCleanup_{Guid.NewGuid():N}";
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Creating ontology: {displayName}");

        var created = await Fixture.Client.CreateOntologyAsync(
            Fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "E2E bulk graph test: 500 entities + 500 relationships; intentionally not deleted"
            });

        var createdItemId = created.Value.Id;
        Assert.That(createdItemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");
        var itemId = createdItemId!;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology created: {itemId}");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching initial ontology state...");
        Microsoft.Fabric.Ontology.Sdk.Models.Ontology ontology;
        try
        {
            ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
            TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Initial ontology fetched");
        }
        catch (RequestFailedException ex) when (ex.Status == 400 && ex.Message.Contains("OperationNotSupportedForItem", StringComparison.OrdinalIgnoreCase))
        {
            TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] GetDefinition not supported for empty ontology (no definition on create). Building from scratch.");
            ontology = new Microsoft.Fabric.Ontology.Sdk.Models.Ontology
            {
                DisplayName = displayName,
                Description = "E2E bulk graph test: 500 entities + 500 relationships; intentionally not deleted"
            };
        }

        var entityNames = new List<string>(capacity: 500);
        var relationshipNames = new List<string>(capacity: 500);
        var entityIds = new List<long>(capacity: 500);

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 500 entities in-memory...");
        for (var i = 0; i < 500; i++)
        {
            var entityName = $"E2EBulkEntity{i:D3}";
            var keyProperty = new EntityTypeProperty
            {
                Name = $"Key_{i:D3}",
                ValueType = PropertyValueType.String
            };

            var entity = new EntityType
            {
                Name = entityName
            };

            entity.AddProperty(keyProperty);
            entity.SetEntityKey(keyProperty.Id);
            entity.DisplayNamePropertyId = keyProperty.Id;

            ontology.AddEntityType(entity);
            entityNames.Add(entityName);
            entityIds.Add(entity.Id);
            
            if ((i + 1) % 125 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/500 entities");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 500 entities added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 500 relationships in-memory...");
        for (var i = 0; i < 500; i++)
        {
            var relationshipName = $"E2EBulkRel{i:D3}";
            var relationship = new RelationshipType
            {
                Name = relationshipName,
                SourceEntityTypeId = entityIds[i],
                TargetEntityTypeId = entityIds[(i + 1) % entityIds.Count]
            };

            ontology.AddRelationshipType(relationship);
            relationshipNames.Add(relationshipName);
            
            if ((i + 1) % 125 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/500 relationships");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 500 relationships added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] *** CALLING UpdateOntologyAsync with 500 entities + 500 relationships ***");
        var updateStart = DateTime.UtcNow;
        await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, itemId, ontology);
        var updateElapsed = DateTime.UtcNow - updateStart;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] UpdateOntologyAsync COMPLETED in {updateElapsed.TotalSeconds:F2}s");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching updated ontology to verify persisted state...");
        var updated = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updated ontology fetched. Checking entity/relationship counts...");
        
        var entitiesInResponse = updated.EntityTypes.Count;
        var relationshipsInResponse = updated.RelationshipTypes.Count;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology contains {entitiesInResponse} entities and {relationshipsInResponse} relationships");
        
        Assert.That(
            entityNames.All(name => updated.EntityTypes.Any(e => string.Equals(e.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 500 generated entities to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 500 entities verified");
        
        Assert.That(
            relationshipNames.All(name => updated.RelationshipTypes.Any(r => string.Equals(r.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 500 generated relationships to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 500 relationships verified");

        // Intentionally do not delete the created ontology so it remains for post-run inspection.
        TestContext.Progress.WriteLine($"Leaving ontology undeleted by design. ItemId={itemId}; DisplayName={displayName}");

        // Disable fixture disposal for this test instance so owned resources are not auto-deleted.
        _fixture = null;
    }

    [Test]
    public async Task Create500EntitiesAnd500Relationships_WithDefinition_RecordMode_LeavesOntology()
    {
        var displayName = $"E2E_Bulk500Def_NoCleanup_{Guid.NewGuid():N}";
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Creating ontology with definition: {displayName}");

        // Build a minimal seed definition so the item is fully provisioned on create.
        var seedOntology = new Microsoft.Fabric.Ontology.Sdk.Models.Ontology
        {
            DisplayName = displayName,
            Description = "E2E bulk graph test: 500 entities + 500 relationships; created with definition"
        };

        var seedEntity = new EntityType { Name = "Seed" };
        var seedKey = new EntityTypeProperty { Name = "SeedKey", ValueType = PropertyValueType.String };
        seedEntity.AddProperty(seedKey);
        seedEntity.SetEntityKey(seedKey.Id);
        seedEntity.DisplayNamePropertyId = seedKey.Id;
        seedOntology.AddEntityType(seedEntity);

        var created = await Fixture.Client.CreateOntologyAsync(
            Fixture.Configuration.WorkspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = seedOntology.Description,
                Definition = seedOntology
            });

        var createdItemId = created.Value.Id;
        Assert.That(createdItemId, Is.Not.Null.And.Not.Empty, "CreateOntologyAsync returned empty item id.");
        var itemId = createdItemId!;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology created: {itemId}");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching initial ontology state...");
        var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Initial ontology fetched");

        var entityNames = new List<string>(capacity: 500);
        var relationshipNames = new List<string>(capacity: 500);
        var entityIds = new List<long>(capacity: 500);

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 500 entities in-memory...");
        for (var i = 0; i < 500; i++)
        {
            var entityName = $"E2EBulkEntity{i:D3}";
            var keyProperty = new EntityTypeProperty
            {
                Name = $"Key_{i:D3}",
                ValueType = PropertyValueType.String
            };

            var entity = new EntityType
            {
                Name = entityName
            };

            entity.AddProperty(keyProperty);
            entity.SetEntityKey(keyProperty.Id);
            entity.DisplayNamePropertyId = keyProperty.Id;

            ontology.AddEntityType(entity);
            entityNames.Add(entityName);
            entityIds.Add(entity.Id);

            if ((i + 1) % 125 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/500 entities");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 500 entities added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Building 500 relationships in-memory...");
        for (var i = 0; i < 500; i++)
        {
            var relationshipName = $"E2EBulkRel{i:D3}";
            var relationship = new RelationshipType
            {
                Name = relationshipName,
                SourceEntityTypeId = entityIds[i],
                TargetEntityTypeId = entityIds[(i + 1) % entityIds.Count]
            };

            ontology.AddRelationshipType(relationship);
            relationshipNames.Add(relationshipName);

            if ((i + 1) % 125 == 0)
            {
                TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}]   Created {i + 1}/500 relationships");
            }
        }
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] All 500 relationships added to ontology object");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] *** CALLING UpdateOntologyAsync with 500 entities + 500 relationships ***");
        var updateStart = DateTime.UtcNow;
        await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, itemId, ontology);
        var updateElapsed = DateTime.UtcNow - updateStart;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] UpdateOntologyAsync COMPLETED in {updateElapsed.TotalSeconds:F2}s");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching updated ontology to verify persisted state...");
        var updated = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, itemId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updated ontology fetched. Checking entity/relationship counts...");

        var entitiesInResponse = updated.EntityTypes.Count;
        var relationshipsInResponse = updated.RelationshipTypes.Count;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology contains {entitiesInResponse} entities and {relationshipsInResponse} relationships");

        // +1 for the seed entity
        Assert.That(
            entityNames.All(name => updated.EntityTypes.Any(e => string.Equals(e.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 500 generated entities to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 500 entities verified");

        Assert.That(
            relationshipNames.All(name => updated.RelationshipTypes.Any(r => string.Equals(r.Name, name, StringComparison.Ordinal))),
            Is.True,
            "Expected all 500 generated relationships to exist after update.");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ All 500 relationships verified");

        TestContext.Progress.WriteLine($"Leaving ontology undeleted by design. ItemId={itemId}; DisplayName={displayName}");

        _fixture = null;
    }

    [Test]
    public async Task UpdateExisting500EntityOntology_5PercentOfEntities_VerifiesChanges()
    {
        // Target the existing 500-entity ontology created by the prior test.
        // You can override via runsettings ExistingOntologyId parameter or hardcode below.
        var existingOntologyId = Fixture.Configuration.ExistingOntologyId
            ?? "af8eb06e-f030-48a4-9327-73e45529e0ae";  // From previous test run

        if (string.IsNullOrWhiteSpace(existingOntologyId) || existingOntologyId == "00000000-0000-0000-0000-000000000000")
        {
            Assert.Inconclusive("ExistingOntologyId not configured. Set in runsettings or hardcode the ontology ID.");
        }

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Loading existing ontology: {existingOntologyId}");
        
        var ontology = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, existingOntologyId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Loaded ontology. Entity count: {ontology.EntityTypes.Count}, Relationship count: {ontology.RelationshipTypes.Count}");

        Assert.That(ontology.EntityTypes.Count, Is.EqualTo(500), "Expected to load ontology with 500 entities.");
        Assert.That(ontology.RelationshipTypes.Count, Is.EqualTo(500), "Expected to load ontology with 500 relationships.");

        // Update 5% of entities (25 out of 500)
        var updateCount = (int)(ontology.EntityTypes.Count * 0.05);  // 25 entities
        var entitiesToUpdate = ontology.EntityTypes.Take(updateCount).ToList();

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updating {updateCount} entities (5% of {ontology.EntityTypes.Count})...");
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] *** CALLING UpdateOntologyAsync with {updateCount} entity modifications ***");

        var updateStart = DateTime.UtcNow;
        
        // Add a new property to each of the target entities
        foreach (var entity in entitiesToUpdate)
        {
            var newProperty = new EntityTypeProperty
            {
                Name = $"UpdatedMarker_{DateTime.UtcNow:yyyyMMddHHmmss}",
                ValueType = PropertyValueType.String
            };
            entity.AddProperty(newProperty);
        }

        await Fixture.Client.UpdateOntologyAsync(Fixture.Configuration.WorkspaceId, existingOntologyId, ontology);
        var updateElapsed = DateTime.UtcNow - updateStart;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] UpdateOntologyAsync COMPLETED in {updateElapsed.TotalSeconds:F2}s");

        // Fetch updated ontology to verify
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Fetching ontology to verify updates...");
        var updated = (await Fixture.Client.GetOntologyAsync(Fixture.Configuration.WorkspaceId, existingOntologyId)).Value;
        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Updated ontology fetched. Entity count: {updated.EntityTypes.Count}");

        // Verify that the updated entities have the new property
        var entitiesWithNewProperty = updated.EntityTypes
            .Where(e => e.Properties.Any(p => p.Name != null && p.Name.StartsWith("UpdatedMarker_", StringComparison.Ordinal)))
            .Count();

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] ✓ Found {entitiesWithNewProperty} entities with UpdatedMarker property (expected {updateCount})");

        Assert.That(entitiesWithNewProperty, Is.EqualTo(updateCount), 
            $"Expected {updateCount} entities to have the UpdatedMarker property after update.");

        TestContext.Progress.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Ontology ID: {existingOntologyId}");
    }
}
