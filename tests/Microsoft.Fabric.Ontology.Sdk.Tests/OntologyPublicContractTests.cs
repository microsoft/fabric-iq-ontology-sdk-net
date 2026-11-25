// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyPublicContractTests
{
    [Test]
    public void Fresh_Model_Has_A_Required_Empty_Model_Body()
    {
        var model = new OntologyModel();

        Assert.That(OntologyModelSerializer.Serialize(model),
            Is.EqualTo("""{"model":{}}"""));
    }

    [Test]
    public void Clearing_Absent_Collections_Preserves_The_Fresh_Model_Envelope()
    {
        var model = new OntologyModel();

        model.Entities.Clear();
        model.Tables.Clear();
        model.Relationships.Clear();
        model.EntityRelationships.Clear();
        model.Namespaces.Clear();
        model.ReusableProperties.Clear();
        model.Rules.Clear();
        model.Metrics.Clear();
        model.Expressions.Clear();
        model.Annotations.Clear();

        Assert.That(OntologyModelSerializer.Serialize(model),
            Is.EqualTo("""{"model":{}}"""));
    }

    [TestCase("{}")]
    [TestCase("""{"compatibilityLevel":1000000}""")]
    [TestCase("""{"compatibilityLevel":"future","model":null}""")]
    [TestCase("""{"model":42}""")]
    [TestCase("""{"model":[]}""")]
    public void Deserialization_Does_Not_Repair_Missing_Or_Malformed_Envelope_Fields(string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities, Is.Empty);
        model.Entities.Clear();

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
        Assert.That(OntologyModelSerializer.Serialize(model.DeepClone()), Is.EqualTo(json));
    }

    [TestCase("""{"name":"Server name","model":{}}""", "Server name")]
    [TestCase("""{"name":null,"model":{}}""", null)]
    [TestCase("""{"name":{"future":true},"model":{}}""", null)]
    public void Server_Owned_Document_Name_Remains_Lossless(string json, string? expectedName)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);

        Assert.That(model.Name, Is.EqualTo(expectedName));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Adding_An_Entity_Does_Not_Add_Compatibility_Metadata()
    {
        var model = new OntologyModel();
        model.AddEntity(new OntologyEntity { Name = "MyNewEntity" });

        JsonObject document = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(document.ContainsKey("compatibilityLevel"), Is.False);
        Assert.That(document["model"]!["entities"]![0]!["name"]!.GetValue<string>(), Is.EqualTo("MyNewEntity"));
    }

    [TestCase("1700")]
    [TestCase("1000000")]
    [TestCase("2147483648")]
    [TestCase("null")]
    [TestCase("\"future\"")]
    [TestCase("""{"future":[null,1.00]}""")]
    public void Adding_Ontology_Content_Preserves_Opaque_Compatibility_Metadata(string metadata)
    {
        string json = $$$"""{"compatibilityLevel":{{{metadata}}},"model":{}}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(json);

        model.Entities.Add(new OntologyEntity { Name = "Order", LineageTag = "entity-order" });
        model.EntityRelationships.Add(new OntologyEntityRelationship { Name = "PlacedBy" });

        string expected = $$$"""{"compatibilityLevel":{{{metadata}}},"model":{"entities":[{"name":"Order","lineageTag":"entity-order"}],"entityRelationships":[{"name":"PlacedBy"}]}}""";
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(expected));
        Assert.That(OntologyModelSerializer.Serialize(model.DeepClone()), Is.EqualTo(expected));
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(expected)), Is.EqualTo(expected));
    }

    [TestCase(1700)]
    [TestCase(1800)]
    public void Incoming_Numbered_Compatibility_With_Entities_Is_Preserved(int compatibilityLevel)
    {
        string json =
            $"{{\"compatibilityLevel\":{compatibilityLevel},\"model\":{{\"entities\":[{{\"name\":\"Order\"}}]}}}}";

        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Maximum_Int32_Compatibility_With_Entities_Is_Preserved()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":2147483647,"model":{"entities":[{"name":"Order"}]}}""");

        Assert.That(OntologyModelSerializer.SerializeToJsonObject(model)["compatibilityLevel"]!.GetValue<int>(),
            Is.EqualTo(int.MaxValue));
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
    public void Duplicate_Entity_Names_Remain_Lossless_When_Serialized()
    {
        var model = new OntologyModel();
        model.Entities.Add(new OntologyEntity { Name = "Order" });

        model.Entities.Add(new OntologyEntity { Name = "Order" });
        Assert.That(model.Entities, Has.Count.EqualTo(2));
        string json = OntologyModelSerializer.Serialize(model);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Entity_Collection_Exposes_Incomplete_And_Duplicate_Editing_States()
    {
        var model = new OntologyModel();
        var order = new OntologyEntity { Name = "Order" };
        var customer = new OntologyEntity { Name = "Customer" };
        model.Entities.Add(order);
        model.Entities.Add(customer);

        model.Entities.Add(new OntologyEntity());
        model.Entities.Insert(0, new OntologyEntity { Name = "default#Order" });
        model.Entities[1] = new OntologyEntity { Name = "Order" };
        Assert.That(model.Entities, Has.Count.EqualTo(4));
        Assert.That(model.Entities[3].Name, Is.Null);
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(model));
    }

    [Test]
    public void Serialization_Preserves_PostAttach_Duplicate_And_Missing_Entity_Names()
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

        string duplicateJson = OntologyModelSerializer.Serialize(duplicateModel);
        string missingJson = OntologyModelSerializer.Serialize(missingNameModel);

        Assert.Multiple(() =>
        {
            Assert.That(OntologyModelSerializer.Serialize(duplicateModel), Is.EqualTo(duplicateJson));
            Assert.That(OntologyModelSerializer.Serialize(missingNameModel), Is.EqualTo(missingJson));
        });
    }

    [Test]
    public void Failed_Or_Empty_Entity_Mutations_Do_Not_Create_TmslPlusPlus_Content()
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
    public void Literal_Percent_Characters_Remain_Visible_Through_Serialization()
    {
        var model = new OntologyModel();

        model.Entities.Add(new OntologyEntity { Name = "bad%name" });
        Assert.That(model.Entities[0].Name, Is.EqualTo("bad%name"));
        Assert.That(model.Entities[0].QualifiedName!.Value.DisplayName, Is.EqualTo("bad%name"));
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(model));
    }

    [Test]
    public void Incoming_Compatibility_Outside_Int32_Is_Preserved()
    {
        const string json = """{"compatibilityLevel":2147483648}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Incoming_Duplicate_Entity_Names_Are_Visible_And_Lossless()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"Order"},{"name":"Order"}]}}""";

        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities, Has.Count.EqualTo(2));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Incoming_Canonical_Duplicate_Names_Are_Not_Rewritten()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"Order"},{"name":"default#Order"}]}}""";

        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities[1].Name, Is.EqualTo("default#Order"));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Entity_Without_A_Name_Remains_Visible_And_Lossless()
    {
        const string json =
            """{"compatibilityLevel":1000000,"model":{"entities":[{"backingTable":"X","displayName":"Ghost"}]}}""";

        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities, Has.Count.EqualTo(1));
        Assert.That(model.Entities[0].Name, Is.Null);
        Assert.That(model.Entities[0].DisplayName, Is.Null);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Public_Client_Exposes_Sdk_Owned_Lifecycle_Operations()
    {
        string[] lifecycleMethods =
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
        System.Reflection.MethodInfo[] lifecycleMethodInfos = typeof(OntologyClient)
            .GetMethods()
            .Where(method => lifecycleMethods.Contains(method.Name))
            .ToArray();
        string[] referencedAssemblies = typeof(OntologyClient).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();
        Type[] publicSignatureTypes = lifecycleMethodInfos
            .SelectMany(method => method.GetParameters()
                .Select(parameter => parameter.ParameterType)
                .Append(method.ReturnType))
            .ToArray();
        System.Reflection.PropertyInfo[] createProperties =
            typeof(CreateOntologyOptions).GetProperties();
        System.Reflection.MethodInfo listMethod = lifecycleMethodInfos
            .Single(method => method.Name == "ListOntologies");
        System.Reflection.MethodInfo listAsyncMethod = lifecycleMethodInfos
            .Single(method => method.Name == "ListOntologiesAsync");

        Assert.Multiple(() =>
        {
            Assert.That(publicMethods, Is.SupersetOf(lifecycleMethods));
            Assert.That(publicMethods, Does.Contain("ReplaceOntologyModel"));
            Assert.That(publicMethods, Does.Contain("ReplaceOntologyModelAsync"));
            Assert.That(publicMethods, Does.Not.Contain("CreateOrReplaceOntologyModel"));
            Assert.That(publicMethods, Does.Not.Contain("CreateOrReplaceOntologyModelAsync"));
            Assert.That(publicMethods, Does.Not.Contain("UpdateOntologyModel"));
            Assert.That(publicMethods, Does.Not.Contain("UpdateOntologyModelAsync"));
            Assert.That(lifecycleMethodInfos, Has.Length.EqualTo(lifecycleMethods.Length));
            Assert.That(lifecycleMethodInfos, Has.All.Property("IsVirtual").True);
            Assert.That(referencedAssemblies, Does.Contain("Microsoft.Fabric.Api"));
            Assert.That(
                publicSignatureTypes.Select(type => type.ToString()),
                Has.None.Contains("Microsoft.Fabric.Api"));
            Assert.That(listMethod.ReturnType, Is.EqualTo(typeof(IEnumerable<OntologyItem>)));
            Assert.That(listAsyncMethod.ReturnType, Is.EqualTo(typeof(IAsyncEnumerable<OntologyItem>)));
            Assert.That(createProperties, Has.Length.EqualTo(2));
            Assert.That(
                createProperties.Select(property => property.Name),
                Does.Contain("Description").And.Contain("SensitivityLabelSettings"));
            Assert.That(
                createProperties.Single(property => property.Name == "SensitivityLabelSettings").PropertyType,
                Is.EqualTo(typeof(OntologySensitivityLabelSettings)));
            Assert.That(
                typeof(OntologySensitivityLabelSettings).Assembly,
                Is.EqualTo(typeof(OntologyClient).Assembly));
            Assert.That(
                typeof(OntologySensitivityLabelApplyStrategy).Assembly,
                Is.EqualTo(typeof(OntologyClient).Assembly));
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
