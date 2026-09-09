// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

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
          "compatibilityLevel": 1700,
          "futureRoot": { "keep": true },
          "model": {
            "futureModel": 7,
            "tables": [
              "unknown-table-entry",
              { "name": { "unexpected": true }, "lineageTag": "unknown-object" },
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
                  { "name": "Temperature", "dataType": "double", "backingColumn": { "table": "Sensors", "column": "Temperature", "futureReference": 1 }, "lineageTag": "property-lineage" },
                  { "name": 9, "futurePropertyVariant": true }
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
                  "backingType": "relationship",
                  "backingSource": "SensorSite",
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
    public void Reading_Unexpected_Model_And_Collection_Shapes_Does_Not_Replace_Them()
    {
        const string original = """{"model":{"tables":{"unexpected":true},"entities":null}}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        Assert.Multiple(() =>
        {
            Assert.That(model.Tables, Is.Empty);
            Assert.That(model.Entities, Is.Empty);
            Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
        });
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
            Assert.That(editedProperty["backingColumn"]!["column"]!.GetValue<string>(), Is.EqualTo("Value"));
            Assert.That(editedProperty["backingColumn"]!["futureReference"]!.GetValue<int>(), Is.EqualTo(1));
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
            Assert.That(tables[1]!["name"], Is.InstanceOf<JsonObject>());
            Assert.That(tables[2]!["name"]!.GetValue<string>(), Is.EqualTo("Sites"));
            Assert.That(properties, Has.Count.EqualTo(1));
            Assert.That(properties[0]!["futurePropertyVariant"]!.GetValue<bool>(), Is.True);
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
                  { "name": { "future": true }, "unknown": 1 },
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
            Assert.That(tables[3]!["unknown"]!.GetValue<int>(), Is.EqualTo(1));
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
        relationship.BackingConfiguration!.BackingSource = "ReadingSite";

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
        });
    }

    [Test]
    public void Object_Without_String_Name_Remains_Opaque()
    {
        const string json = """{"model":{"tables":[{"futureVariant":true}]}}""";
        OntologyModel model = OntologyModelSerializer.Deserialize(json);

        Assert.That(model.Tables, Is.Empty);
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

    private static JsonObject Parse(string json) => (JsonObject)JsonNode.Parse(json)!;

    private static void AssertJsonEquivalent(string expected, string actual)
    {
        Assert.That(
            JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)),
            Is.True,
            actual);
    }
}
