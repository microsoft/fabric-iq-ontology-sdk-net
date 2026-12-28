// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyEntityBindingTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ItemId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly string[] PhysicalColumns = { "room_code", "display_name", "Capacity" };

    private static OntologyEntity Room() => new()
    {
        Name = "Room",
        KeyProperties = { "RoomCode" },
        Properties =
        {
            new OntologyEntityProperty { Name = "RoomCode", DataType = "string" },
            new OntologyEntityProperty { Name = "DisplayName", DataType = "string" },
            new OntologyEntityProperty { Name = "Capacity", DataType = "int64" }
        }
    };

    private static OntologyTableSourceBinding Lakehouse() =>
        OntologyTableSourceBinding.CreateLakehouseTable(
            "RoomsPartition", "Campus", "https://onelake.dfs.fabric.microsoft.com",
            WorkspaceId, ItemId, "dbo", "rooms", new OntologyFabricItemDirectReference(WorkspaceId, ItemId));

    [Test]
    public void BindTo_maps_physical_names_without_changing_the_entity_or_column_names()
    {
        OntologyEntity room = Room();
        var model = new OntologyModel { Entities = { room } };
        var declared = room.Properties.Select(p => (p.Name, p.DataType)).ToArray();
        room.BindTo(Lakehouse(), new() { ["RoomCode"] = "room_code", ["DisplayName"] = "display_name" });

        OntologyModel result = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        OntologyEntity entity = result.Entities.Single();
        OntologyTable table = result.Tables.Single();
        var partition = (OntologyEntityPartitionSource)table.Partitions.Single().Source!;
        Assert.Multiple(() =>
        {
            Assert.That(entity.KeyProperties.Single(), Is.EqualTo("RoomCode"));
            Assert.That(entity.BackingTable, Is.EqualTo("Room"));
            Assert.That(table.Name, Is.EqualTo(entity.BackingTable));
            Assert.That(entity.Properties.Select(p => (p.Name, p.DataType)), Is.EqualTo(declared));
            Assert.That(table.Columns.Select(c => (c.Name, c.DataType)), Is.EqualTo(declared));
            Assert.That(table.Columns.Select(c => c.SourceColumn), Is.EqualTo(PhysicalColumns));
            Assert.That(entity.Properties.Select(p => p.BackingColumn!.Column), Is.EqualTo(table.Columns.Select(c => c.Name)));
            Assert.That(entity.Properties.Select(p => p.BackingColumn!.Table), Is.All.EqualTo(table.Name));
            Assert.That(partition.EntityName, Is.EqualTo("rooms"));
            Assert.That(partition.ExpressionSource, Is.EqualTo(result.Expressions.Single().Name));
            Assert.That(entity.ResourceLinks.Single(), Is.TypeOf<OntologyFabricItemResourceLink>());
        });
    }

    private static IEnumerable<TestCaseData> Sources()
    {
        yield return new TestCaseData(Lakehouse()).SetArgDisplayNames("Lakehouse");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateFabricWarehouseTable(
            "P", "Warehouse", "server", "Campus", "dbo", "rooms")).SetArgDisplayNames("Warehouse");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateSemanticModelTable(
            "P", "Semantic", "server", "Campus", "Model", "rooms")).SetArgDisplayNames("SemanticModel");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateSqlTable(
            "P", "server", "Campus", "dbo", "rooms")).SetArgDisplayNames("SqlTable");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateSqlQuery(
            "P", "server", "Campus", "SELECT Capacity FROM dbo.rooms")).SetArgDisplayNames("SqlQuery");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateEventhouseTable(
            "P", "cluster", "Campus", "rooms")).SetArgDisplayNames("EventhouseTable");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateEventhouseQuery(
            "P", "cluster", "Campus", "rooms | project Capacity")).SetArgDisplayNames("EventhouseQuery");
        yield return new TestCaseData(OntologyTableSourceBinding.CreateKqlDatabaseTable(
            "P", "cluster", "Campus", "rooms")).SetArgDisplayNames("KqlDatabase");
    }

    [TestCaseSource(nameof(Sources))]
    public void BindTo_preserves_source_and_model_content_with_same_name_columns(OntologyTableSourceBinding source)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"model":{"entities":[{"name":"Room","properties":[{"name":"Capacity","dataType":"int64","future":null}]}],
                      "tables":[42],"future":{"keep":true}}}
            """);
        JsonObject partition = source.Partition.ToJsonObject();
        JsonObject? expression = source.NamedExpression?.ToJsonObject();

        model.Entities.Single().BindTo(source);

        OntologyModel result = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        OntologyTable table = result.Tables.Single();
        var body = OntologyModelSerializer.SerializeToJsonObject(result)["model"]!.AsObject();
        Assert.Multiple(() =>
        {
            Assert.That(table.Columns.Single().SourceColumn, Is.EqualTo("Capacity"));
            Assert.That(JsonNode.DeepEquals(table.Partitions.Single().ToJsonObject(), partition), Is.True);
            Assert.That(result.Entities.Single().Properties.Single().BackingColumn!.Column, Is.EqualTo("Capacity"));
            Assert.That(body.ContainsKey("expressions"), Is.EqualTo(expression is not null));
            Assert.That(JsonNode.DeepEquals(result.Expressions.SingleOrDefault()?.ToJsonObject(), expression), Is.True);
            Assert.That(result.Entities.Single().Properties.Single().ToJsonObject().ContainsKey("future"), Is.True);
            Assert.That(body["tables"]![0]!.GetValue<int>(), Is.EqualTo(42));
            Assert.That(body["future"]!["keep"]!.GetValue<bool>(), Is.True);
        });
    }

    [Test]
    public void BindTo_reuses_the_shared_expression_without_overwriting_its_metadata()
    {
        var model = new OntologyModel { Entities = { Room(), Room() } };
        model.Entities[1].Name = "Office";
        model.Entities[0].BindTo(Lakehouse());
        model.Expressions.Single().Description = "Keep this";
        model.Entities[1].BindTo(OntologyTableSourceBinding.CreateLakehouseTable(
            "OfficesPartition", "Campus", "https://onelake.dfs.fabric.microsoft.com", WorkspaceId, ItemId, "dbo", "offices"));

        Assert.That(model.Expressions.Single().Description, Is.EqualTo("Keep this"));
        Assert.That(model.Tables.Select(t => t.Partitions.Single().SourceExpression), Is.All.EqualTo("Campus"));
    }

    [Test]
    public void BindTo_requires_an_attached_entity_and_only_edits_its_own_model()
    {
        OntologyEntity room = Room();
        Assert.Throws<InvalidOperationException>(() => room.BindTo(Lakehouse()));
        var first = new OntologyModel { Entities = { room } };
        var second = new OntologyModel { Entities = { room } };
        second.Entities.Single().BindTo(Lakehouse());
        Assert.That(first.Tables, Is.Empty);
        Assert.That(room.BackingTable, Is.Null);
        Assert.That(second.Tables.Single().Name, Is.EqualTo("Room"));
    }

    [TestCase("Missing", "room_code")]
    [TestCase("RoomCode", " ")]
    public void BindTo_rejects_invalid_mappings_before_editing_the_model(string property, string column)
    {
        var model = new OntologyModel { Entities = { Room() } };
        string before = OntologyModelSerializer.Serialize(model);
        Assert.Throws<ArgumentException>(() => model.Entities.Single().BindTo(Lakehouse(), new() { [property] = column }));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(before));
    }

    [Test]
    public void BindTo_rejects_conflicting_shared_expressions_before_editing_the_model()
    {
        var model = new OntologyModel
        {
            Entities = { Room() },
            Expressions = { new OntologyNamedExpression { Name = "Campus", Kind = "m", Expression = "other" } }
        };
        string before = OntologyModelSerializer.Serialize(model);
        Assert.Throws<InvalidOperationException>(() => model.Entities.Single().BindTo(Lakehouse()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(before));
    }

    [TestCase("""{"tables":[{"name":"room"}]}""")]
    [TestCase("""{"expressions":{}}""")]
    [TestCase("""{"entities":[{"name":"Room","baseEntityType":"Space","properties":[{"name":"P","dataType":"string"}]}]}""")]
    [TestCase("""{"entities":[{"name":"Room","resourceLinks":{},"properties":[{"name":"P","dataType":"string"}]}]}""")]
    [TestCase("""{"entities":[{"name":"Room","backingTable":"Existing","properties":[{"name":"P","dataType":"string"}]}]}""")]
    [TestCase("""{"entities":[{"name":"Room","properties":[{"name":"P","dataType":"string"},{"name":"Q","dataType":"complex"}]}]}""")]
    [TestCase("""{"entities":[{"name":"Room","properties":[{"name":"P","dataType":"string"},{"name":"Q","dataType":"string","backingConfiguration":{"type":"future"}}]}]}""")]
    public void BindTo_does_not_partially_bind_or_replace_existing_content(string body)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize($$"""{"model":{{body}}}""");
        if (model.Entities.Count == 0)
        {
            model.Entities.Add(Room());
        }
        string before = OntologyModelSerializer.Serialize(model);
        Assert.Throws<InvalidOperationException>(() => model.Entities.Single().BindTo(Lakehouse()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(before));
    }
}
