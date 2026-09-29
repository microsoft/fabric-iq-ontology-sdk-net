// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyModelSerializerTests
{
    private const string FullModel = """
        {
          "name": "root",
          "compatibilityLevel": 1000000,
          "futureRoot": { "keep": true },
          "model": {
            "futureModel": 7,
            "tables": [
              "unknown-table-entry",
              [{ "name": { "unexpected": true }, "lineageTag": "unknown-object" }],
              {
                "name": "Sensors",
                "lineageTag": "table-lineage",
                "futureTable": "keep",
                "columns": [
                  42,
                  { "name": "Temperature", "dataType": "double", "lineageTag": "column-lineage", "futureColumn": true }
                ],
                "partitions": [
                  { "name": "P", "source": { "type": "m", "expression": "let x = 1 in x", "futureSource": 1 } }
                ]
              }
            ],
            "relationships": [
              { "name": "SensorSite", "fromTable": "Sensors", "fromColumn": "SiteId", "toTable": "Sites", "toColumn": "Id", "futureRelationship": 1 }
            ],
            "entities": [
              {
                "name": "Sensor",
                "backingTable": "Sensors",
                "displayNameProperty": { "unexpected": true },
                "keyProperties": [ "Id", { "unknown": true } ],
                "lineageTag": "entity-lineage",
                "properties": [
                  { "name": "Temperature", "dataType": "double", "backingConfiguration": { "type": "default", "valueColumn": { "table": "Sensors", "column": "Temperature", "futureReference": 1 }, "futurePropertyBacking": true }, "lineageTag": "property-lineage" },
                  [{ "name": 9, "futurePropertyVariant": true }]
                ]
              }
            ],
            "entityRelationships": [
              {
                "name": "SensorAtSite",
                "fromEntity": "Sensor",
                "toEntity": "Site",
                "lineageTag": "entity-relationship-lineage",
                "backingConfiguration": {
                  "type": "relationship",
                  "relationship": "SensorSite",
                  "futureBacking": true
                },
                "futureEntityRelationship": true
              }
            ]
          }
        }
        """;

    [Test]
    public void RoundTrip_Preserves_Unknowns_And_Unexpected_Known_Shapes()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FullModel);

        string actual = OntologyModelSerializer.Serialize(model);

        AssertJsonEquivalent(FullModel, actual);
        Assert.That(model.Tables, Has.Count.EqualTo(1));
        Assert.That(model.Entities, Has.Count.EqualTo(1));
        Assert.That(model.EntityRelationships, Has.Count.EqualTo(1));
        Assert.That(model.Entities[0].DisplayNameProperty, Is.Null);
    }

    [Test]
    public void General_Serializer_Preserves_Explicit_Split_Qualified_Name_Fields()
    {
        const string json = """
            {"model":{"entities":[{"name":"default#Pump","namespace":"default","displayName":"Pump"}],
            "metrics":[{"type":"explicit","name":"default#Flow","namespace":"default","displayName":"Flow"}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);

        Assert.That(
            OntologyModelSerializer.Serialize(model),
            Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
    }

    [Test]
    public void Unexpected_Collection_Shapes_Remain_Lossless_When_Read()
    {
        const string original = """{"model":{"tables":{"unexpected":true},"entities":null}}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(original);
        Assert.That(model.Tables, Is.Empty);
        Assert.That(model.Entities, Is.Empty);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    [Test]
    public void Known_Edits_Mutate_Original_Objects_And_Keep_Lineage()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FullModel);
        OntologyTable table = model.Tables[0];
        OntologyColumn column = table.Columns[0];
        OntologyEntity entity = model.Entities[0];
        OntologyEntityProperty property = entity.Properties[0];

        table.Name = "Readings";
        column.DataType = "decimal";
        entity.Name = "Reading";
        property.BackingColumn!.Column = "Value";

        JsonObject root = Parse(OntologyModelSerializer.Serialize(model));
        JsonObject editedTable = (JsonObject)((JsonArray)root["model"]!["tables"]!)[2]!;
        JsonObject editedEntity = (JsonObject)((JsonArray)root["model"]!["entities"]!)[0]!;
        JsonObject editedProperty = (JsonObject)((JsonArray)editedEntity["properties"]!)[0]!;
        Assert.Multiple(() =>
        {
            Assert.That(editedTable["name"]!.GetValue<string>(), Is.EqualTo("Readings"));
            Assert.That(editedTable["lineageTag"]!.GetValue<string>(), Is.EqualTo("table-lineage"));
            Assert.That(editedTable["futureTable"]!.GetValue<string>(), Is.EqualTo("keep"));
            Assert.That(editedEntity["name"]!.GetValue<string>(), Is.EqualTo("Reading"));
            Assert.That(editedEntity["lineageTag"]!.GetValue<string>(), Is.EqualTo("entity-lineage"));
            Assert.That(editedProperty["lineageTag"]!.GetValue<string>(), Is.EqualTo("property-lineage"));
            Assert.That(
                editedProperty["backingConfiguration"]!["valueColumn"]!["column"]!.GetValue<string>(),
                Is.EqualTo("Value"));
            Assert.That(
                editedProperty["backingConfiguration"]!["valueColumn"]!["futureReference"]!.GetValue<int>(),
                Is.EqualTo(1));
            Assert.That(
                editedProperty["backingConfiguration"]!["futurePropertyBacking"]!.GetValue<bool>(),
                Is.True);
        });
    }

    [Test]
    public void Collection_Operations_Preserve_NonProjectable_Entries()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FullModel);
        OntologyTable existing = model.Tables[0];
        var added = new OntologyTable { Name = "Sites" };

        model.Tables.Insert(0, added);
        model.Tables.Remove(existing);
        model.Entities[0].Properties.Clear();

        JsonObject root = Parse(OntologyModelSerializer.Serialize(model));
        JsonArray tables = (JsonArray)root["model"]!["tables"]!;
        JsonArray properties = (JsonArray)root["model"]!["entities"]![0]!["properties"]!;
        Assert.Multiple(() =>
        {
            Assert.That(tables, Has.Count.EqualTo(3));
            Assert.That(tables[0]!.GetValue<string>(), Is.EqualTo("unknown-table-entry"));
            Assert.That(tables[1]![0]!["name"], Is.InstanceOf<JsonObject>());
            Assert.That(tables[2]!["name"]!.GetValue<string>(), Is.EqualTo("Sites"));
            Assert.That(properties, Has.Count.EqualTo(1));
            Assert.That(properties[0]![0]!["futurePropertyVariant"]!.GetValue<bool>(), Is.True);
        });
    }

    [Test]
    public void Inserting_Existing_Entry_Clones_It_And_Preserves_Opaque_Entries()
    {
        const string json = """
            {
              "model": {
                "tables": [
                  "before",
                  { "name": "A" },
                  [{ "name": { "future": true }, "unknown": 1 }],
                  { "name": "B" },
                  42
                ]
              }
            }
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        OntologyTable second = model.Tables[1];

        model.Tables.Insert(0, second);

        JsonArray tables = (JsonArray)Parse(OntologyModelSerializer.Serialize(model))["model"]!["tables"]!;
        Assert.Multiple(() =>
        {
            Assert.That(tables, Has.Count.EqualTo(6));
            Assert.That(tables[0]!.GetValue<string>(), Is.EqualTo("before"));
            Assert.That(tables[1]!["name"]!.GetValue<string>(), Is.EqualTo("B"));
            Assert.That(tables[2]!["name"]!.GetValue<string>(), Is.EqualTo("A"));
            Assert.That(tables[3]![0]!["unknown"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(tables[4]!["name"]!.GetValue<string>(), Is.EqualTo("B"));
            Assert.That(tables[5]!.GetValue<int>(), Is.EqualTo(42));
        });
    }

    [Test]
    public void Explicit_Null_And_Clear_Replace_Only_Targeted_Properties()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FullModel);
        OntologyEntity entity = model.Entities[0];

        entity.DisplayNameProperty = null;
        entity.KeyProperties.Clear();

        JsonObject root = Parse(OntologyModelSerializer.Serialize(model));
        JsonObject serializedEntity = (JsonObject)root["model"]!["entities"]![0]!;
        Assert.Multiple(() =>
        {
            Assert.That(serializedEntity.ContainsKey("displayNameProperty"), Is.True);
            Assert.That(serializedEntity["displayNameProperty"], Is.Null);
            Assert.That((JsonArray)serializedEntity["keyProperties"]!, Has.Count.EqualTo(1));
            Assert.That(serializedEntity["keyProperties"]![0], Is.InstanceOf<JsonObject>());
        });
    }

    [Test]
    public void Entity_Relationship_Edit_Preserves_Unknown_Content()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FullModel);
        OntologyEntityRelationship relationship = model.EntityRelationships[0];

        relationship.Name = "ReadingAtSite";
        relationship.BackingConfiguration!.Relationship = "ReadingSite";

        JsonObject root = Parse(OntologyModelSerializer.Serialize(model));
        JsonObject serialized = (JsonObject)root["model"]!["entityRelationships"]![0]!;
        Assert.Multiple(() =>
        {
            Assert.That(serialized["name"]!.GetValue<string>(), Is.EqualTo("ReadingAtSite"));
            Assert.That(
                serialized["lineageTag"]!.GetValue<string>(),
                Is.EqualTo("entity-relationship-lineage"));
            Assert.That(serialized["futureEntityRelationship"]!.GetValue<bool>(), Is.True);
            Assert.That(
                serialized["backingConfiguration"]!["futureBacking"]!.GetValue<bool>(),
                Is.True);
            Assert.That(
                serialized["backingConfiguration"]!["type"]!.GetValue<string>(),
                Is.EqualTo("relationship"));
            Assert.That(
                serialized["backingConfiguration"]!["relationship"]!.GetValue<string>(),
                Is.EqualTo("ReadingSite"));
        });
    }

    [Test]
    public void Typed_Authoring_Emits_Current_Definition_Wire_Shapes()
    {
        var entity = new OntologyEntity
        {
            QualifiedName = new OntologyQualifiedName("sales", "Order"),
            BackingTable = "Orders"
        };
        entity.AddProperty(new OntologyEntityProperty
        {
            QualifiedName = new OntologyQualifiedName("default", "Id"),
            DataType = "int64",
            BackingColumn = new OntologyColumnReference
            {
                Table = "Orders",
                Column = "Id"
            }
        });
        var relationship = new OntologyEntityRelationship
        {
            QualifiedName = new OntologyQualifiedName("sales", "PlacedBy"),
            FromEntityQualifiedName = new OntologyQualifiedName("sales", "Order"),
            ToEntityQualifiedName = new OntologyQualifiedName("default", "Customer"),
            BackingConfiguration = new OntologyEntityRelationshipBackingConfiguration
            {
                Type = "relationship",
                Relationship = "OrderCustomer"
            }
        };
        var model = new OntologyModel();
        model.AddEntity(entity);
        model.AddEntityRelationship(relationship);

        JsonObject root = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject serializedEntity = (JsonObject)root["model"]!["entities"]![0]!;
        JsonObject serializedProperty = (JsonObject)serializedEntity["properties"]![0]!;
        JsonObject propertyBacking = (JsonObject)serializedProperty["backingConfiguration"]!;
        JsonObject serializedRelationship =
            (JsonObject)root["model"]!["entityRelationships"]![0]!;
        JsonObject relationshipBacking =
            (JsonObject)serializedRelationship["backingConfiguration"]!;

        Assert.Multiple(() =>
        {
            Assert.That(serializedEntity["name"]!.GetValue<string>(), Is.EqualTo("sales#Order"));
            Assert.That(serializedEntity.ContainsKey("namespace"), Is.False);
            Assert.That(serializedEntity.ContainsKey("displayName"), Is.False);
            Assert.That(serializedProperty["name"]!.GetValue<string>(), Is.EqualTo("Id"));
            Assert.That(serializedProperty.ContainsKey("namespace"), Is.False);
            Assert.That(serializedProperty.ContainsKey("displayName"), Is.False);
            Assert.That(serializedProperty.ContainsKey("backingColumn"), Is.False);
            Assert.That(propertyBacking["type"]!.GetValue<string>(), Is.EqualTo("default"));
            Assert.That(
                propertyBacking["valueColumn"]!["table"]!.GetValue<string>(),
                Is.EqualTo("Orders"));
            Assert.That(
                propertyBacking["valueColumn"]!["column"]!.GetValue<string>(),
                Is.EqualTo("Id"));
            Assert.That(serializedRelationship.ContainsKey("namespace"), Is.False);
            Assert.That(serializedRelationship.ContainsKey("displayName"), Is.False);
            Assert.That(relationshipBacking["type"]!.GetValue<string>(), Is.EqualTo("relationship"));
            Assert.That(
                relationshipBacking["relationship"]!.GetValue<string>(),
                Is.EqualTo("OrderCustomer"));
            Assert.That(relationshipBacking.ContainsKey("backingType"), Is.False);
            Assert.That(relationshipBacking.ContainsKey("backingSource"), Is.False);
        });
    }

    [Test]
    public void Unknown_Backing_Fields_RoundTrip_Untouched_Without_Typed_Interpretation()
    {
        const string legacy = """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [
                  {
                    "name": "Legacy",
                    "properties": [
                      {
                        "name": "Value",
                        "backingColumn": { "table": "T", "column": "C" }
                      }
                    ]
                  }
                ],
                "entityRelationships": [
                  {
                    "name": "LegacyRelationship",
                    "backingConfiguration": {
                      "backingType": "relationship",
                      "backingSource": "R",
                      "futureBacking": { "keep": true }
                    }
                  }
                ]
              }
            }
            """;

        OntologyModel model = OntologyModelSerializer.Deserialize(legacy);
        OntologyEntityRelationshipBackingConfiguration backing =
            model.EntityRelationships[0].BackingConfiguration!;

        Assert.Multiple(() =>
        {
            Assert.That(backing, Is.TypeOf<OntologyUnknownEntityRelationshipBackingConfiguration>());
            Assert.That(backing.Type, Is.Null);
            Assert.That(backing.Relationship, Is.Null);
            AssertJsonEquivalent(legacy, OntologyModelSerializer.Serialize(model));
        });

        backing.Type = "table";
        backing.Relationship = "CanonicalRelationship";

        Assert.Multiple(() =>
        {
            Assert.That(backing.Node["type"]!.GetValue<string>(), Is.EqualTo("table"));
            Assert.That(backing.Node["relationship"]!.GetValue<string>(), Is.EqualTo("CanonicalRelationship"));
            Assert.That(backing.Node["backingType"]!.GetValue<string>(), Is.EqualTo("relationship"));
            Assert.That(backing.Node["backingSource"]!.GetValue<string>(), Is.EqualTo("R"));
        });
    }

    [Test]
    public void Object_Without_String_Name_Remains_Visible_And_Lossless()
    {
        const string json = """{"model":{"tables":[{"futureVariant":true}]}}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Tables, Has.Count.EqualTo(1));
        Assert.That(model.Tables[0].Name, Is.Null);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Stream_Overloads_Are_Semantically_Stable()
    {
        using var input = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(FullModel));
        OntologyModel model = OntologyModelSerializer.Deserialize(input);
        using var output = new MemoryStream();

        OntologyModelSerializer.Serialize(output, model);

        string serialized = System.Text.Encoding.UTF8.GetString(output.ToArray());
        AssertJsonEquivalent(FullModel, serialized);
    }

    [Test]
    public void Assembly_Has_No_AnalysisServices_Tom_Or_Tmdl_Runtime_Reference()
    {
        string[] names = typeof(OntologyModel).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToArray();

        Assert.That(names, Has.None.Contains("AnalysisServices").IgnoreCase);
        Assert.That(names, Has.None.Contains("TOM").IgnoreCase);
        Assert.That(names, Has.None.Contains("TMDL").IgnoreCase);
    }

    [Test]
    public void QualifiedName_Encodes_And_Decodes_Canonical_Wire_Names()
    {
        var name = new OntologyQualifiedName("ops#west%", "Rate# Plan%/Δ");

        string wireName = name.ToString();
        OntologyQualifiedName parsed = OntologyQualifiedName.Parse(wireName);

        Assert.Multiple(() =>
        {
            Assert.That(wireName, Is.EqualTo("ops%23west%25#Rate%23 Plan%25/Δ"));
            Assert.That(parsed, Is.EqualTo(name));
            Assert.That(parsed.GetHashCode(), Is.EqualTo(name.GetHashCode()));
            Assert.That(
                new OntologyQualifiedName("default", "Rate#Plan%").ToString(),
                Is.EqualTo("Rate%23Plan%25"));
            Assert.That(OntologyQualifiedName.Parse("%2523").DisplayName, Is.EqualTo("%23"));
        });
    }

    [TestCase("")]
    [TestCase("a#b#c")]
    [TestCase("50% off")]
    [TestCase("%2")]
    [TestCase("name%")]
    [TestCase("name%2f")]
    [TestCase("#name")]
    [TestCase("namespace#")]
    public void QualifiedName_Rejects_Noncanonical_Wire_Names(string value)
    {
        Assert.Multiple(() =>
        {
            Assert.That(OntologyQualifiedName.TryParse(value, out _), Is.False);
            Assert.Throws<FormatException>(() => OntologyQualifiedName.Parse(value));
        });
    }

    [Test]
    public void Empty_QualifiedName_Has_A_NonThrowing_Empty_Representation()
    {
        OntologyQualifiedName value = default;

        Assert.Multiple(() =>
        {
            Assert.That(value.IsEmpty, Is.True);
            Assert.That(value.ToString(), Is.Empty);
            Assert.Throws<ArgumentException>(() => new OntologyQualifiedName("", "Name"));
            Assert.Throws<ArgumentException>(() => new OntologyQualifiedName("default", ""));
        });
    }

    [Test]
    public void QualifiedName_Derivation_Prefers_Explicit_Fields_And_Synchronizes_On_Set()
    {
        const string json = """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [
                  {
                    "name": "wire#Entity",
                    "namespace": "explicit",
                    "displayName": "Entity Display",
                    "properties": [{ "name": "wire%23Property" }]
                  }
                ],
                "entityRelationships": [
                  {
                    "name": "wire#Relationship",
                    "namespace": "explicit",
                    "displayName": "Relationship Display"
                  }
                ]
              }
            }
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        OntologyEntity entity = model.Entities[0];
        OntologyEntityProperty property = entity.Properties[0];
        OntologyEntityRelationship relationship = model.EntityRelationships[0];

        Assert.Multiple(() =>
        {
            Assert.That(
                entity.QualifiedName,
                Is.EqualTo(new OntologyQualifiedName("explicit", "Entity Display")));
            Assert.That(
                property.QualifiedName,
                Is.EqualTo(new OntologyQualifiedName("default", "wire#Property")));
            Assert.That(
                relationship.QualifiedName,
                Is.EqualTo(new OntologyQualifiedName("explicit", "Relationship Display")));
        });

        property.QualifiedName = new OntologyQualifiedName("ops#west%", "Rate#Plan%");
        relationship.QualifiedName = new OntologyQualifiedName("default", "Contains");
        relationship.FromEntityQualifiedName =
            new OntologyQualifiedName("ops#west%", "Source#Entity");
        relationship.ToEntityQualifiedName =
            new OntologyQualifiedName("default", "Target Entity");
        entity.DisplayNamePropertyQualifiedName =
            new OntologyQualifiedName("default", "Display Property");
        entity.Name = "legacy-name";

        JsonObject root = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject serializedEntity = (JsonObject)root["model"]!["entities"]![0]!;
        JsonObject serializedProperty = (JsonObject)serializedEntity["properties"]![0]!;
        JsonObject serializedRelationship =
            (JsonObject)root["model"]!["entityRelationships"]![0]!;
        Assert.Multiple(() =>
        {
            Assert.That(serializedEntity["name"]!.GetValue<string>(), Is.EqualTo("legacy-name"));
            Assert.That(serializedEntity.ContainsKey("namespace"), Is.False);
            Assert.That(serializedEntity.ContainsKey("displayName"), Is.False);
            Assert.That(
                serializedProperty["name"]!.GetValue<string>(),
                Is.EqualTo("ops%23west%25#Rate%23Plan%25"));
            Assert.That(serializedProperty.ContainsKey("namespace"), Is.False);
            Assert.That(serializedProperty.ContainsKey("displayName"), Is.False);
            Assert.That(
                serializedRelationship["name"]!.GetValue<string>(),
                Is.EqualTo("Contains"));
            Assert.That(serializedRelationship.ContainsKey("namespace"), Is.False);
            Assert.That(serializedRelationship.ContainsKey("displayName"), Is.False);
            Assert.That(
                serializedRelationship["fromEntity"]!.GetValue<string>(),
                Is.EqualTo("ops%23west%25#Source%23Entity"));
            Assert.That(
                serializedRelationship["toEntity"]!.GetValue<string>(),
                Is.EqualTo("Target Entity"));
            Assert.That(
                serializedEntity["displayNameProperty"]!.GetValue<string>(),
                Is.EqualTo("Display Property"));
        });
    }

    [Test]
    public void Clearing_QualifiedName_Removes_All_Name_Fields()
    {
        var entity = new OntologyEntity
        {
            QualifiedName = new OntologyQualifiedName("default", "Pump")
        };

        entity.QualifiedName = null;

        var model = new OntologyModel();
        Assert.Multiple(() =>
        {
            Assert.That(entity.Name, Is.Null);
            Assert.That(entity.Namespace, Is.Null);
            Assert.That(entity.DisplayName, Is.Null);
            Assert.DoesNotThrow(() => model.AddEntity(entity));
            Assert.That(model.Entities[0].Name, Is.Null);
        });
    }

    [Test]
    public void Authoring_Constructors_Mint_Entity_And_Property_Lineage_Once()
    {
        var entity = new OntologyEntity
        {
            QualifiedName = new OntologyQualifiedName("default", "Pump")
        };
        var property = new OntologyEntityProperty
        {
            QualifiedName = new OntologyQualifiedName("default", "Serial Number")
        };
        var relationship = new OntologyEntityRelationship
        {
            QualifiedName = new OntologyQualifiedName("default", "Contains")
        };
        entity.AddProperty(property);
        var model = new OntologyModel();
        model.AddEntity(entity);
        model.AddEntityRelationship(relationship);
        string entityLineage = entity.LineageTag!;
        string propertyLineage = property.LineageTag!;

        string first = OntologyModelSerializer.Serialize(model);
        string second = OntologyModelSerializer.Serialize(model);

        Assert.Multiple(() =>
        {
            Assert.That(Guid.TryParseExact(entityLineage, "D", out _), Is.True);
            Assert.That(Guid.TryParseExact(propertyLineage, "D", out _), Is.True);
            Assert.That(propertyLineage, Is.Not.EqualTo(entityLineage));
            Assert.That(entity.LineageTag, Is.EqualTo(entityLineage));
            Assert.That(property.LineageTag, Is.EqualTo(propertyLineage));
            Assert.That(relationship.LineageTag, Is.Null);
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Does.Contain($"\"lineageTag\":\"{entityLineage}\""));
            Assert.That(first, Does.Contain($"\"lineageTag\":\"{propertyLineage}\""));
        });
    }

    [Test]
    public void Deserialization_Does_Not_Mint_Missing_Lineage()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {
              "compatibilityLevel": 1000000,
              "model": {
                "entities": [
                  { "name": "Pump", "properties": [{ "name": "Serial Number" }] }
                ],
                "entityRelationships": [{ "name": "Contains" }]
              }
            }
            """);

        Assert.Multiple(() =>
        {
            Assert.That(model.Entities[0].LineageTag, Is.Null);
            Assert.That(model.Entities[0].Properties[0].LineageTag, Is.Null);
            Assert.That(model.EntityRelationships[0].LineageTag, Is.Null);
            Assert.That(OntologyModelSerializer.Serialize(model), Does.Not.Contain("lineageTag"));
        });
    }

    [Test]
    public void DeepClone_Preserves_The_Document_And_Isolates_Mutations()
    {
        OntologyModel source = OntologyModelSerializer.Deserialize(
            """
            {
              "compatibilityLevel": 1000000,
              "futureRoot": { "values": [1, "two", true, null] },
              "model": {
                "entities": [
                  {
                    "name": "Pump",
                    "lineageTag": "entity-lineage",
                    "futureEntity": { "keep": true },
                    "properties": [
                      {
                        "name": "Serial Number",
                        "lineageTag": "property-lineage",
                        "futureProperty": 7
                      }
                    ]
                  }
                ]
              }
            }
            """);
        OntologyModel clone = source.DeepClone();

        source.Entities[0].Name = "Source Pump";
        clone.Entities[0].Name = "Clone Pump";
        clone.Entities[0].Properties[0].QualifiedName =
            new OntologyQualifiedName("default", "Clone Serial");

        JsonObject sourceJson = OntologyModelSerializer.SerializeToJsonObject(source);
        JsonObject cloneJson = OntologyModelSerializer.SerializeToJsonObject(clone);
        Assert.Multiple(() =>
        {
            Assert.That(source.Entities[0].Name, Is.EqualTo("Source Pump"));
            Assert.That(clone.Entities[0].Name, Is.EqualTo("Clone Pump"));
            Assert.That(
                source.Entities[0].Properties[0].DisplayName,
                Is.EqualTo("Serial Number"));
            Assert.That(
                clone.Entities[0].Properties[0].DisplayName,
                Is.EqualTo("Clone Serial"));
            Assert.That(
                sourceJson["model"]!["entities"]![0]!["futureEntity"]!["keep"]!.GetValue<bool>(),
                Is.True);
            Assert.That(
                cloneJson["model"]!["entities"]![0]!["properties"]![0]!["lineageTag"]!
                    .GetValue<string>(),
                Is.EqualTo("property-lineage"));
            Assert.That(
                cloneJson["futureRoot"]!["values"]![1]!.GetValue<string>(),
                Is.EqualTo("two"));
        });
    }

    [Test]
    public void Normalized_Serialization_Sorts_Objects_And_Preserves_Array_Order_And_Values()
    {
        OntologyModel first = OntologyModelSerializer.Deserialize(
            """{"z":1,"model":{"b":2,"a":[{"y":"text","x":true},1.0]}}""");
        OntologyModel second = OntologyModelSerializer.Deserialize(
            """{"model":{"a":[{"x":true,"y":"text"},1.0],"b":2},"z":1}""");
        OntologyModel reorderedArray = OntologyModelSerializer.Deserialize(
            """{"model":{"a":[1.0,{"x":true,"y":"text"}],"b":2},"z":1}""");
        OntologyModel changedNumber = OntologyModelSerializer.Deserialize(
            """{"model":{"a":[{"x":true,"y":"text"},1],"b":2},"z":1}""");

        const string expected =
            """{"model":{"a":[{"x":true,"y":"text"},1.0],"b":2},"z":1}""";
        Assert.Multiple(() =>
        {
            Assert.That(OntologyModelSerializer.SerializeNormalized(first), Is.EqualTo(expected));
            Assert.That(OntologyModelSerializer.SerializeNormalized(second), Is.EqualTo(expected));
            Assert.That(first.JsonStructurallyEquals(second), Is.True);
            Assert.That(first.JsonStructurallyEquals(reorderedArray), Is.False);
            Assert.That(first.JsonStructurallyEquals(changedNumber), Is.False);
            Assert.That(first.JsonStructurallyEquals(null), Is.False);
        });
    }

    [Test]
    public void Serializer_Codecs_Own_Json_Inputs_And_Outputs()
    {
        const string json =
            """{"compatibilityLevel":1000000,"future":{"value":"keep"},"model":{"entities":[{"name":"Pump"}]}}""";
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var jsonObject = (JsonObject)JsonNode.Parse(json)!;
        OntologyModel fromBytes = OntologyModelSerializer.Deserialize(bytes);
        OntologyModel fromObject = OntologyModelSerializer.Deserialize(jsonObject);
        OntologyModel fromDocument;
        OntologyModel fromElement;
        using (JsonDocument document = JsonDocument.Parse(json))
        {
            fromDocument = OntologyModelSerializer.Deserialize(document);
            fromElement = OntologyModelSerializer.Deserialize(document.RootElement);
        }

        bytes[0] = (byte)'[';
        jsonObject["future"]!["value"] = "caller mutation";
        fromObject.Entities[0].Name = "Model mutation";
        JsonObject output = OntologyModelSerializer.SerializeToJsonObject(fromDocument);
        output["future"]!["value"] = "output mutation";

        string expected = OntologyModelSerializer.Serialize(fromBytes);
        Assert.Multiple(() =>
        {
            Assert.That(OntologyModelSerializer.Serialize(fromDocument), Is.EqualTo(expected));
            Assert.That(OntologyModelSerializer.Serialize(fromElement), Is.EqualTo(expected));
            Assert.That(
                OntologyModelSerializer.Serialize(fromObject),
                Does.Contain("\"name\":\"Model mutation\""));
            Assert.That(
                OntologyModelSerializer.Serialize(fromObject),
                Does.Contain("\"value\":\"keep\""));
            Assert.That(
                jsonObject["model"]!["entities"]![0]!["name"]!.GetValue<string>(),
                Is.EqualTo("Pump"));
            Assert.That(
                OntologyModelSerializer.Serialize(fromDocument),
                Does.Contain("\"value\":\"keep\""));
            Assert.That(
                Encoding.UTF8.GetString(OntologyModelSerializer.SerializeToUtf8Bytes(fromDocument)),
                Is.EqualTo(expected));
        });
    }

    [TestCase("""{"compatibilityLevel":null}""")]
    [TestCase("""{"compatibilityLevel":"1700"}""")]
    [TestCase("""{"compatibilityLevel":1700.0}""")]
    [TestCase("""{"compatibilityLevel":1700.5}""")]
    [TestCase("""{"compatibilityLevel":true}""")]
    public void General_Codecs_Preserve_NonInteger_Compatibility_Values(string json)
    {
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(json)), Is.EqualTo(json));
    }

    [Test]
    public void General_Codecs_Preserve_Absent_Older_And_Future_Compatibility()
    {
        OntologyModel absent = OntologyModelSerializer.Deserialize("""{"model":{}}""");
        OntologyModel supported = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1700,"model":{}}""");
        const string futureJson =
            """{"compatibilityLevel":1701,"futureRoot":{"keep":true},"model":{}}""";
        OntologyModel future = OntologyModelSerializer.Deserialize(futureJson);
        var objectInput = new JsonObject
        {
            ["compatibilityLevel"] = 1700L
        };

        Assert.Multiple(() =>
        {
            Assert.That(absent.CompatibilityLevel, Is.Null);
            Assert.That(supported.CompatibilityLevel, Is.EqualTo(
                OntologyModelSerializer.MinimumSupportedCompatibilityLevel));
            Assert.That(
                OntologyModelSerializer.Deserialize(objectInput).CompatibilityLevel,
                Is.EqualTo(OntologyModelSerializer.MinimumSupportedCompatibilityLevel));
            Assert.That(future.CompatibilityLevel, Is.EqualTo(1701));
            Assert.That(OntologyModelSerializer.Serialize(future), Is.EqualTo(futureJson));
            Assert.That(OntologyModelSerializer.Deserialize("""{"compatibilityLevel":1699}""").CompatibilityLevel, Is.EqualTo(1699));
            Assert.That(OntologyModelSerializer.Deserialize("""{"compatibilityLevel":-1700}""").CompatibilityLevel, Is.EqualTo(-1700));
        });
    }

    [Test]
    public void Compatibility_Property_Stores_Editing_Values_And_Null_Removes_The_Field()
    {
        var model = new OntologyModel
        {
            CompatibilityLevel = OntologyModelSerializer.MinimumSupportedCompatibilityLevel
        };

        model.CompatibilityLevel = 1699;
        Assert.That(model.CompatibilityLevel, Is.EqualTo(1699));
        model.CompatibilityLevel = 1701;
        Assert.That(model.CompatibilityLevel, Is.EqualTo(1701));

        model.CompatibilityLevel = null;

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo("{}"));
    }

    [Test]
    public void Parse_Boundaries_Reject_NonObject_Roots()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("[]");
        using var stream = new MemoryStream(bytes);
        using JsonDocument document = JsonDocument.Parse(bytes);

        Assert.Multiple(() =>
        {
            Assert.Throws<JsonException>(() => OntologyModelSerializer.Deserialize("[]"));
            Assert.Throws<JsonException>(() => OntologyModelSerializer.Deserialize(bytes));
            Assert.Throws<JsonException>(() => OntologyModelSerializer.Deserialize(stream));
            Assert.Throws<JsonException>(() => OntologyModelSerializer.Deserialize(document));
            Assert.Throws<JsonException>(() =>
                OntologyModelSerializer.Deserialize(document.RootElement));
        });
    }

    private static JsonObject Parse(string json) => (JsonObject)JsonNode.Parse(json)!;

    private static void AssertJsonEquivalent(string expected, string actual)
    {
        Assert.That(
            JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            Is.True,
            actual);
    }
}
