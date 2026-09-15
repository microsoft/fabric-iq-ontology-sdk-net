// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class BugBashRegressionTests
{
    [Test]
    public void Fresh_Model_Uses_The_Ontology_Compatibility_Level()
    {
        var model = new OntologyModel();
        model.AddEntity(new OntologyEntity { Name = "MyNewEntity" });

        Assert.That(
            OntologyModelSerializer.SerializeToJsonObject(model)["compatibilityLevel"]!.GetValue<int>(),
            Is.EqualTo(OntologyModelSerializer.OntologyPreviewCompatibilityLevel));
    }

    [TestCase("""{"model":{"tables":[]}}""")]
    [TestCase("""{"compatibilityLevel":1700,"model":{"tables":[]}}""")]
    public void Deserialized_Model_Gains_Preview_Compatibility_When_Ontology_Content_Is_Added(
        string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);

        model.Entities.Add(new OntologyEntity { Name = "Order" });

        JsonObject serialized = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(
            serialized["compatibilityLevel"]!.GetValue<int>(),
            Is.EqualTo(OntologyModelSerializer.OntologyPreviewCompatibilityLevel));
    }

    [Test]
    public void First_Entity_Relationship_Write_Uses_Preview_Compatibility()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1700,"model":{"tables":[]}}""");

        model.EntityRelationships.Add(new OntologyEntityRelationship { Name = "PlacedBy" });

        Assert.That(
            OntologyModelSerializer.SerializeToJsonObject(model)["compatibilityLevel"]!.GetValue<int>(),
            Is.EqualTo(OntologyModelSerializer.OntologyPreviewCompatibilityLevel));
    }

    [TestCase(1700)]
    [TestCase(1800)]
    public void Deserializing_Numbered_Compatibility_With_Entities_Is_Rejected(int compatibilityLevel)
    {
        string json =
            $"{{\"compatibilityLevel\":{compatibilityLevel},\"model\":{{\"entities\":[{{\"name\":\"Order\"}}]}}}}";

        NotSupportedException? error = Assert.Throws<NotSupportedException>(() =>
            OntologyModelSerializer.Deserialize(json));

        Assert.That(error!.Message, Does.Contain("1000000"));
    }

    [Test]
    public void Deserializing_Internal_Compatibility_With_Entities_Is_Allowed()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":2147483647,"model":{"entities":[{"name":"Order"}]}}""");

        Assert.That(model.CompatibilityLevel, Is.EqualTo(int.MaxValue));
    }

    [Test]
    public void Public_Model_Exposes_Semantic_Enrichment()
    {
        Type annotation = RequirePublicType("OntologyAnnotation");

        Assert.Multiple(() =>
        {
            Assert.That(annotation.GetProperty("Name"), Is.Not.Null);
            Assert.That(annotation.GetProperty("Value"), Is.Not.Null);
            AssertSemanticEnrichment(typeof(OntologyEntity));
            AssertSemanticEnrichment(typeof(OntologyEntityProperty));
            AssertSemanticEnrichment(typeof(OntologyEntityRelationship));
        });
    }

    [Test]
    public void Entity_Exposes_Additional_Backing_Tables()
    {
        Type additionalBackingTable = RequirePublicType("OntologyAdditionalBackingTable");

        Assert.Multiple(() =>
        {
            Assert.That(additionalBackingTable.GetProperty("Table"), Is.Not.Null);
            Assert.That(additionalBackingTable.GetProperty("Relationship"), Is.Not.Null);
            Assert.That(typeof(OntologyEntity).GetProperty("AdditionalBackingTables"), Is.Not.Null);
        });
    }

    [Test]
    public void Semantic_Enrichment_RoundTrips_With_Unknown_And_Opaque_Entries()
    {
        const string json = """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [{
                  "name": "Order",
                  "description": "An order",
                  "annotations": [
                    {"name":"source","value":"crm","future":true},
                    42
                  ],
                  "synonyms": ["Purchase", {"future":true}],
                  "properties": [{
                    "name": "Id",
                    "description": "Identifier",
                    "annotations": [{"name":"classification","value":"public"}],
                    "synonyms": ["Order ID"]
                  }]
                }],
                "entityRelationships": [{
                  "name": "PlacedBy",
                  "description": "Customer placement",
                  "annotations": [{"name":"owner","value":"sales"}],
                  "synonyms": ["Purchased by"]
                }]
              }
            }
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        OntologyEntity entity = model.Entities[0];
        OntologyEntityProperty property = entity.Properties[0];
        OntologyEntityRelationship relationship = model.EntityRelationships[0];

        entity.Annotations[0].Value = "erp";
        property.Synonyms.Add("Identifier");
        relationship.Description = "Placed by customer";

        JsonObject serialized = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject serializedEntity = (JsonObject)serialized["model"]!["entities"]![0]!;
        Assert.Multiple(() =>
        {
            Assert.That(entity.Description, Is.EqualTo("An order"));
            Assert.That(entity.Synonyms, Has.Count.EqualTo(1));
            Assert.That(entity.Synonyms[0], Is.EqualTo("Purchase"));
            Assert.That(property.Description, Is.EqualTo("Identifier"));
            Assert.That(relationship.Synonyms, Has.Count.EqualTo(1));
            Assert.That(relationship.Synonyms[0], Is.EqualTo("Purchased by"));
            Assert.That(serializedEntity["annotations"]![0]!["value"]!.GetValue<string>(), Is.EqualTo("erp"));
            Assert.That(serializedEntity["annotations"]![0]!["future"]!.GetValue<bool>(), Is.True);
            Assert.That(serializedEntity["annotations"]![1]!.GetValue<int>(), Is.EqualTo(42));
            Assert.That(serializedEntity["synonyms"]![1], Is.InstanceOf<JsonObject>());
            Assert.That(
                serialized["model"]!["entities"]![0]!["properties"]![0]!["synonyms"]![1]!
                    .GetValue<string>(),
                Is.EqualTo("Identifier"));
            Assert.That(
                serialized["model"]!["entityRelationships"]![0]!["description"]!.GetValue<string>(),
                Is.EqualTo("Placed by customer"));
        });
    }

    [Test]
    public void Additional_Backing_Tables_Use_The_Wire_Key_And_Preserve_Unknowns()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [{
                  "name": "Order",
                  "additionalBackingTables": [
                    {"table":"OrderHistory","relationship":"OrderHistoryLink","future":true},
                    "opaque"
                  ]
                }]
              }
            }
            """);

        model.Entities[0].AdditionalBackingTables.Add(new OntologyAdditionalBackingTable
        {
            Table = "OrderArchive",
            Relationship = "OrderArchiveLink"
        });

        JsonArray tables = (JsonArray)OntologyModelSerializer.SerializeToJsonObject(model)
            ["model"]!["entities"]![0]!["additionalBackingTables"]!;
        Assert.Multiple(() =>
        {
            Assert.That(model.Entities[0].AdditionalBackingTables, Has.Count.EqualTo(2));
            Assert.That(tables[0]!["future"]!.GetValue<bool>(), Is.True);
            Assert.That(tables[1]!.GetValue<string>(), Is.EqualTo("opaque"));
            Assert.That(tables[2]!["table"]!.GetValue<string>(), Is.EqualTo("OrderArchive"));
            Assert.That(
                tables[2]!["relationship"]!.GetValue<string>(),
                Is.EqualTo("OrderArchiveLink"));
        });
    }

    [Test]
    public void Adding_A_Duplicate_Entity_Name_Fails_At_The_Collection_Boundary()
    {
        var model = new OntologyModel();
        model.Entities.Add(new OntologyEntity { Name = "Order" });

        ArgumentException? error = Assert.Throws<ArgumentException>(() =>
            model.Entities.Add(new OntologyEntity { Name = "Order" }));

        Assert.That(error!.Message, Does.Contain("Order"));
    }

    [Test]
    public void Entity_Collection_Rejects_Missing_And_Canonical_Duplicates_On_All_Writes()
    {
        var model = new OntologyModel();
        var order = new OntologyEntity { Name = "Order" };
        var customer = new OntologyEntity { Name = "Customer" };
        model.Entities.Add(order);
        model.Entities.Add(customer);

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => model.Entities.Add(new OntologyEntity()));
            Assert.Throws<ArgumentException>(() =>
                model.Entities.Insert(0, new OntologyEntity { Name = "default#Order" }));
            Assert.Throws<ArgumentException>(() =>
                model.Entities[1] = new OntologyEntity { Name = "Order" });
            Assert.That(model.Entities[0].Name, Is.EqualTo("Order"));
            Assert.That(model.Entities[1].Name, Is.EqualTo("Customer"));
        });
    }

    [Test]
    public void Serialization_Rejects_PostAttach_Duplicate_And_Missing_Entity_Names()
    {
        var duplicateModel = new OntologyModel();
        duplicateModel.Entities.Add(new OntologyEntity { Name = "Order" });
        OntologyEntity renamed = new OntologyEntity { Name = "Customer" };
        duplicateModel.Entities.Add(renamed);
        renamed.Name = "default#Order";

        var missingNameModel = new OntologyModel();
        OntologyEntity cleared = new OntologyEntity { Name = "Order" };
        missingNameModel.Entities.Add(cleared);
        cleared.Name = null;

        InvalidOperationException? duplicate = Assert.Throws<InvalidOperationException>(() =>
            OntologyModelSerializer.Serialize(duplicateModel));
        InvalidOperationException? missing = Assert.Throws<InvalidOperationException>(() =>
            OntologyModelSerializer.SerializeToJsonObject(missingNameModel));

        Assert.Multiple(() =>
        {
            Assert.That(duplicate!.Message, Does.Contain("default#Order"));
            Assert.That(missing!.Message, Does.Contain("name").IgnoreCase);
        });
    }

    [Test]
    public void Serialization_Rejects_Downgraded_Compatibility_With_Ontology_Content()
    {
        var model = new OntologyModel();
        model.Entities.Add(new OntologyEntity { Name = "Order" });
        model.CompatibilityLevel = 1700;

        NotSupportedException? error = Assert.Throws<NotSupportedException>(() =>
            OntologyModelSerializer.Serialize(model));

        Assert.That(error!.Message, Does.Contain("1000000"));
    }

    [Test]
    public void Failed_Or_NoOp_Entity_Mutations_Do_Not_Create_TmslPlusPlus_Content()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1700,"model":{"tables":[]}}""");

        model.Entities.Clear();
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => model.Entities.RemoveAt(0));

        Assert.That(
            OntologyModelSerializer.Serialize(model),
            Is.EqualTo("""{"compatibilityLevel":1700,"model":{"tables":[]}}"""));
    }

    [Test]
    public void Clearing_Typed_Entities_Preserves_Opaque_Array_Entries()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"Order"},7]}}""");

        model.Entities.Clear();

        Assert.That(
            OntologyModelSerializer.Serialize(model),
            Is.EqualTo("""{"compatibilityLevel":1000000,"model":{"entities":[7]}}"""));
    }

    [Test]
    public void Entity_Collections_Reject_Malformed_Qualified_Names()
    {
        var model = new OntologyModel();

        ArgumentException? error = Assert.Throws<ArgumentException>(() =>
            model.Entities.Add(new OntologyEntity { Name = "bad%name" }));

        Assert.That(error!.Message, Does.Contain("canonical ontology qualified name"));
    }

    [Test]
    public void Deserialization_Rejects_Compatibility_Levels_Outside_Int32()
    {
        JsonException? error = Assert.Throws<JsonException>(() =>
            OntologyModelSerializer.Deserialize("""{"compatibilityLevel":2147483648}"""));

        Assert.That(error!.Message, Does.Contain("integer"));
    }

    [Test]
    public void Deserializing_Duplicate_Entity_Names_Fails_At_The_Parse_Boundary()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"Order"},{"name":"Order"}]}}""";

        JsonException? error = Assert.Throws<JsonException>(() =>
            OntologyModelSerializer.Deserialize(json));

        Assert.That(error!.Message, Does.Contain("Order"));
    }

    [Test]
    public void Deserializing_Canonical_Duplicate_Entity_Names_Fails_At_The_Parse_Boundary()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"Order"},{"name":"default#Order"}]}}""";

        JsonException? error = Assert.Throws<JsonException>(() =>
            OntologyModelSerializer.Deserialize(json));

        Assert.That(error!.Message, Does.Contain("default#Order"));
    }

    [Test]
    public void Deserializing_An_Entity_Without_A_Name_Fails_At_The_Parse_Boundary()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"backingTable":"X","displayName":"Ghost"}]}}""";

        JsonException? error = Assert.Throws<JsonException>(() =>
            OntologyModelSerializer.Deserialize(json));

        Assert.That(error!.Message, Does.Contain("name").IgnoreCase);
    }

    [Test]
    public void Public_Client_Does_Not_Expose_Internal_Item_Operations()
    {
        string[] forbiddenMethods =
        {
            "ListOntologies",
            "ListOntologiesAsync",
            "GetOntologyItem",
            "GetOntologyItemAsync",
            "CreateOntology",
            "CreateOntologyAsync",
            "DeleteOntology",
            "DeleteOntologyAsync"
        };

        string[] publicMethods = typeof(OntologyClient)
            .GetMethods()
            .Select(method => method.Name)
            .ToArray();
        string[] referencedAssemblies = typeof(OntologyClient).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(publicMethods, Has.None.Matches<string>(forbiddenMethods.Contains));
            Assert.That(referencedAssemblies, Has.None.EqualTo("Microsoft.Fabric.Api"));
        });
    }

    [Test]
    public void Value_Backed_Lists_Use_Value_Equality_Without_Changing_Object_Identity()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [{
                  "name": "Order",
                  "keyProperties": ["Id", {"future":true}, "TenantId"],
                  "properties": [{"name":"Id"}]
                }]
              }
            }
            """);
        OntologyEntity entity = model.Entities[0];
        OntologyEntityProperty attachedProperty = entity.Properties[0];

        Assert.Multiple(() =>
        {
            Assert.That(entity.KeyProperties.Contains("Id"), Is.True);
            Assert.That(entity.KeyProperties.IndexOf("TenantId"), Is.EqualTo(1));
            Assert.That(entity.KeyProperties.Remove("Id"), Is.True);
            Assert.That(entity.Properties.Contains(attachedProperty), Is.True);
            Assert.That(
                entity.Properties.Contains(new OntologyEntityProperty { Name = "Id" }),
                Is.False);
        });

        JsonArray keys = (JsonArray)OntologyModelSerializer.SerializeToJsonObject(model)
            ["model"]!["entities"]![0]!["keyProperties"]!;
        Assert.Multiple(() =>
        {
            Assert.That(keys[0], Is.InstanceOf<JsonObject>());
            Assert.That(keys[1]!.GetValue<string>(), Is.EqualTo("TenantId"));
        });
    }

    private static Type RequirePublicType(string name)
    {
        Type? type = typeof(OntologyModel).Assembly.GetType(
            $"Microsoft.Fabric.Ontology.Sdk.Models.{name}");
        Assert.That(type, Is.Not.Null, $"Expected public model type {name}.");
        return type!;
    }

    private static void AssertSemanticEnrichment(Type type)
    {
        Assert.That(type.GetProperty("Description"), Is.Not.Null, $"{type.Name}.Description");
        Assert.That(type.GetProperty("Annotations"), Is.Not.Null, $"{type.Name}.Annotations");
        Assert.That(type.GetProperty("Synonyms"), Is.Not.Null, $"{type.Name}.Synonyms");
    }
}
