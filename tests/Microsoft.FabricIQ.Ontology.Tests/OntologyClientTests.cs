// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core;
using Microsoft.FabricIQ.Ontology.Models;
using Moq;

namespace Microsoft.FabricIQ.Ontology.Tests;

[TestFixture]
public class OntologyClientTests
{
    // ─── Constructor / null-guard tests ──────────────────────────────────

    [Test]
    public void Constructor_Throws_On_Null_Endpoint()
    {
        var credential = new Mock<TokenCredential>().Object;
        Assert.Throws<ArgumentNullException>(() => new OntologyClient(null!, credential));
    }

    [Test]
    public void Constructor_Throws_On_Null_Credential()
    {
        Assert.Throws<ArgumentNullException>(() => new OntologyClient(new Uri("https://api.fabric.microsoft.com"), null!));
    }

    [Test]
    public void Constructor_Accepts_Defaults()
    {
        var credential = new Mock<TokenCredential>().Object;
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);
        Assert.That(client.Endpoint, Is.EqualTo(new Uri("https://api.fabric.microsoft.com")));
    }

    [Test]
    public void Endpoint_Property_Is_Virtual_And_Mockable()
    {
        var expectedUri = new Uri("https://mock.fabric.microsoft.com");
        var mockClient = new Mock<OntologyClient>();
        mockClient.SetupGet(c => c.Endpoint).Returns(expectedUri);
        Assert.That(mockClient.Object.Endpoint, Is.EqualTo(expectedUri));
    }

    // ─── Async mocking tests ────────────────────────────────────────────

    [Test]
    public async Task GetOntologyAsync_Is_Virtual_And_Mockable()
    {
        var definition = OntologyModelFactory.OntologyDefinition(
            id: "ont1",
            displayName: "Test Ontology");

        var mockResponse = new Mock<Response>();
        var mockClient = new Mock<OntologyClient>();
        mockClient
            .Setup(c => c.GetOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(definition, mockResponse.Object));

        Response<OntologyDefinition> result = await mockClient.Object.GetOntologyAsync("ws1", "item1");

        Assert.That(result.Value.Id, Is.EqualTo("ont1"));
        Assert.That(result.Value.DisplayName, Is.EqualTo("Test Ontology"));
    }

    [Test]
    public async Task UpdateOntologyAsync_Is_Virtual_And_Mockable()
    {
        var mockResponse = new Mock<Response>();
        mockResponse.SetupGet(r => r.Status).Returns(200);

        var mockClient = new Mock<OntologyClient>();
        mockClient
            .Setup(c => c.UpdateOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OntologyDefinition>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse.Object);

        var definition = new OntologyDefinition { DisplayName = "Updated" };
        Response response = await mockClient.Object.UpdateOntologyAsync("ws1", "item1", definition);

        Assert.That(response.Status, Is.EqualTo(200));
        mockClient.Verify(c => c.UpdateOntologyAsync("ws1", "item1", definition, default), Times.Once);
    }

    // ─── Argument-validation tests ──────────────────────────────────────

    [Test]
    public void GetOntologyAsync_Throws_On_Null_WorkspaceId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        Assert.ThrowsAsync<ArgumentNullException>(async () => await client.GetOntologyAsync(null!, "item1"));
    }

    [Test]
    public void GetOntologyAsync_Throws_On_Null_ItemId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        Assert.ThrowsAsync<ArgumentNullException>(async () => await client.GetOntologyAsync("ws1", null!));
    }

    [Test]
    public void UpdateOntologyAsync_Throws_On_Null_Definition()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        Assert.ThrowsAsync<ArgumentNullException>(async () => await client.UpdateOntologyAsync("ws1", "item1", null!));
    }

    // ─── Serialization round-trip tests ─────────────────────────────────

    [Test]
    public void SerializeDefinitionParts_Produces_Valid_JSON_With_Platform()
    {
        var definition = new OntologyDefinition { DisplayName = "My Ontology" };

        string json = OntologyClient.SerializeDefinitionParts(definition);

        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        Assert.That(root.TryGetProperty("definition", out JsonElement defEl), Is.True);
        Assert.That(defEl.TryGetProperty("parts", out JsonElement partsEl), Is.True);

        // Should have .platform and definition.json
        int count = 0;
        foreach (JsonElement _ in partsEl.EnumerateArray()) count++;
        Assert.That(count, Is.GreaterThanOrEqualTo(2));

        // Decode .platform part
        JsonElement platformPart = partsEl[0];
        Assert.That(platformPart.GetProperty("path").GetString(), Is.EqualTo(".platform"));
        string platformPayload = Encoding.UTF8.GetString(Convert.FromBase64String(platformPart.GetProperty("payload").GetString()!));
        using var platformDoc = JsonDocument.Parse(platformPayload);
        Assert.That(platformDoc.RootElement.GetProperty("metadata").GetProperty("displayName").GetString(), Is.EqualTo("My Ontology"));
    }

    [Test]
    public void SerializeDefinitionParts_Includes_EntityType_And_DataBinding()
    {
        var definition = new OntologyDefinition();
        var et = new EntityType { Id = 100, Name = "Sensor" };
        et.Properties.Add(new EntityTypeProperty { Id = 1001, Name = "Temperature", ValueType = PropertyValueType.Double });
        et.DataBindings.Add(new DataBinding
        {
            Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            DataBindingType = DataBindingType.TimeSeries,
            TimestampColumnName = "ts",
            SourceTableProperties = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "sensordata"
            }
        });
        definition.EntityTypes.Add(et);

        string json = OntologyClient.SerializeDefinitionParts(definition);

        using var doc = JsonDocument.Parse(json);
        JsonElement parts = doc.RootElement.GetProperty("definition").GetProperty("parts");

        // Find entity type definition part
        bool foundEtDef = false, foundDbDef = false;
        foreach (JsonElement part in parts.EnumerateArray())
        {
            string path = part.GetProperty("path").GetString()!;
            if (path == "EntityTypes/100/definition.json")
                foundEtDef = true;
            if (path == "EntityTypes/100/DataBindings/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa.json")
                foundDbDef = true;
        }

        Assert.That(foundEtDef, Is.True, "Expected EntityTypes/100/definition.json part");
        Assert.That(foundDbDef, Is.True, "Expected DataBindings part");
    }

    [Test]
    public void SerializeDefinitionParts_Includes_RelationshipType_And_Contextualization()
    {
        var definition = new OntologyDefinition();
        var rt = new RelationshipType { Id = 200, Name = "ConnectedTo", SourceEntityTypeId = 100, TargetEntityTypeId = 101 };
        rt.DataBindings.Add(new RelationshipDataBinding
        {
            Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DataSource = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "relationships"
            }
        });
        definition.RelationshipTypes.Add(rt);

        string json = OntologyClient.SerializeDefinitionParts(definition);

        using var doc = JsonDocument.Parse(json);
        JsonElement parts = doc.RootElement.GetProperty("definition").GetProperty("parts");

        bool foundRtDef = false, foundCtx = false;
        foreach (JsonElement part in parts.EnumerateArray())
        {
            string path = part.GetProperty("path").GetString()!;
            if (path == "RelationshipTypes/200/definition.json")
                foundRtDef = true;
            if (path == "RelationshipTypes/200/Contextualizations/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb.json")
                foundCtx = true;
        }

        Assert.That(foundRtDef, Is.True, "Expected RelationshipTypes/200/definition.json part");
        Assert.That(foundCtx, Is.True, "Expected Contextualizations part");
    }

    [Test]
    public void DeserializeDefinitionParts_Parses_EntityType_With_Properties()
    {
        var json = BuildDefinitionPartsJson(new[]
        {
            (".platform", """{"metadata":{"type":"Ontology","displayName":"Test"}}"""),
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor","namespace":"usertypes","namespaceType":"Custom","entityIdParts":["1001"],"displayNamePropertyId":"1001","properties":[{"id":"1001","name":"Temperature","valueType":"Double"}],"timeseriesProperties":[{"id":"2001","name":"Pressure","valueType":"Double"}]}""")
        });

        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.DisplayName, Is.EqualTo("Test"));
        Assert.That(result.EntityTypes, Has.Count.EqualTo(1));

        EntityType et = result.EntityTypes[0];
        Assert.That(et.Id, Is.EqualTo(100));
        Assert.That(et.Name, Is.EqualTo("Sensor"));
        Assert.That(et.EntityIdParts, Has.Count.EqualTo(1));
        Assert.That(et.EntityIdParts[0], Is.EqualTo(1001));
        Assert.That(et.DisplayNamePropertyId, Is.EqualTo(1001));
        Assert.That(et.Properties, Has.Count.EqualTo(1));
        Assert.That(et.Properties[0].ValueType, Is.EqualTo(PropertyValueType.Double));
        Assert.That(et.TimeSeriesProperties, Has.Count.EqualTo(1));
        Assert.That(et.TimeSeriesProperties[0].Name, Is.EqualTo("Pressure"));
    }

    [Test]
    public void DeserializeDefinitionParts_Parses_DataBinding_With_Lakehouse()
    {
        var wsId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var dbId = Guid.NewGuid();

        string dbPayload = "{\"id\":\"" + dbId.ToString("D") + "\",\"dataBindingConfiguration\":{\"dataBindingType\":\"TimeSeries\",\"timestampColumnName\":\"ts\",\"propertyBindings\":[{\"sourceColumnName\":\"temp_c\",\"targetPropertyId\":\"1001\"}],\"sourceTableProperties\":{\"sourceType\":\"LakehouseTable\",\"workspaceId\":\"" + wsId.ToString("D") + "\",\"itemId\":\"" + itemId.ToString("D") + "\",\"sourceTableName\":\"sensordata\"}}}";

        var json = BuildDefinitionPartsJson(new[]
        {
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor"}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbPayload)
        });

        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.EntityTypes[0].DataBindings, Has.Count.EqualTo(1));
        DataBinding db = result.EntityTypes[0].DataBindings[0];
        Assert.That(db.Id, Is.EqualTo(dbId));
        Assert.That(db.DataBindingType, Is.EqualTo(DataBindingType.TimeSeries));
        Assert.That(db.TimestampColumnName, Is.EqualTo("ts"));
        Assert.That(db.PropertyBindings, Has.Count.EqualTo(1));
        Assert.That(db.PropertyBindings[0].SourceColumnName, Is.EqualTo("temp_c"));
        Assert.That(db.SourceTableProperties, Is.InstanceOf<LakehouseTableProperties>());
        Assert.That(db.SourceTableProperties!.SourceTableName, Is.EqualTo("sensordata"));
    }

    [Test]
    public void DeserializeDefinitionParts_Parses_DataBinding_With_Eventhouse()
    {
        var dbId = Guid.NewGuid();
        var ehWsId = Guid.NewGuid();
        var ehItemId = Guid.NewGuid();

        string dbPayload = "{\"id\":\"" + dbId.ToString("D") + "\",\"dataBindingConfiguration\":{\"dataBindingType\":\"NonTimeSeries\",\"propertyBindings\":[],\"sourceTableProperties\":{\"sourceType\":\"KustoTable\",\"workspaceId\":\"" + ehWsId.ToString("D") + "\",\"itemId\":\"" + ehItemId.ToString("D") + "\",\"sourceTableName\":\"events\",\"clusterUri\":\"https://cluster.kusto.windows.net\",\"databaseName\":\"sensordb\"}}}";

        var json = BuildDefinitionPartsJson(new[]
        {
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor"}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbPayload)
        });

        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        DataBinding db = result.EntityTypes[0].DataBindings[0];
        Assert.That(db.DataBindingType, Is.EqualTo(DataBindingType.NonTimeSeries));
        Assert.That(db.SourceTableProperties, Is.InstanceOf<EventhouseTableProperties>());
        var eh = (EventhouseTableProperties)db.SourceTableProperties!;
        Assert.That(eh.ClusterUri, Is.EqualTo("https://cluster.kusto.windows.net"));
        Assert.That(eh.DatabaseName, Is.EqualTo("sensordb"));
    }

    [Test]
    public void DeserializeDefinitionParts_Parses_RelationshipType_With_Contextualization()
    {
        var ctxId = Guid.NewGuid();
        var ctxWsId = Guid.NewGuid();
        var ctxItemId = Guid.NewGuid();

        string ctxPayload = "{\"id\":\"" + ctxId.ToString("D") + "\",\"dataBindingTable\":{\"workspaceId\":\"" + ctxWsId.ToString("D") + "\",\"itemId\":\"" + ctxItemId.ToString("D") + "\",\"sourceTableName\":\"rels\"},\"sourceKeyRefBindings\":[{\"sourceColumnName\":\"ParentId\",\"targetPropertyId\":\"1001\"}],\"targetKeyRefBindings\":[{\"sourceColumnName\":\"ChildId\",\"targetPropertyId\":\"2001\"}]}";

        var json = BuildDefinitionPartsJson(new[]
        {
            ("RelationshipTypes/200/definition.json", """{"id":"200","name":"ConnectedTo","namespace":"usertypes","namespaceType":"Custom","source":{"entityTypeId":"100"},"target":{"entityTypeId":"101"}}"""),
            ($"RelationshipTypes/200/Contextualizations/{ctxId:D}.json", ctxPayload)
        });

        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.RelationshipTypes, Has.Count.EqualTo(1));
        RelationshipType rt = result.RelationshipTypes[0];
        Assert.That(rt.Id, Is.EqualTo(200));
        Assert.That(rt.SourceEntityTypeId, Is.EqualTo(100));
        Assert.That(rt.TargetEntityTypeId, Is.EqualTo(101));
        Assert.That(rt.DataBindings, Has.Count.EqualTo(1));

        RelationshipDataBinding rdb = rt.DataBindings[0];
        Assert.That(rdb.Id, Is.EqualTo(ctxId));
        Assert.That(rdb.DataSource, Is.Not.Null);
        Assert.That(rdb.SourceKeyBindings, Has.Count.EqualTo(1));
        Assert.That(rdb.TargetKeyBindings, Has.Count.EqualTo(1));
    }

    [Test]
    public void DeserializeDefinitionParts_Handles_Empty_Parts()
    {
        string json = """{"definition":{"parts":[]}}""";
        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.EntityTypes, Is.Empty);
        Assert.That(result.RelationshipTypes, Is.Empty);
    }

    [Test]
    public void DeserializeDefinitionParts_Handles_Missing_Parts()
    {
        string json = """{"definition":{}}""";
        using var doc = JsonDocument.Parse(json);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.EntityTypes, Is.Empty);
    }

    [Test]
    public void RoundTrip_EntityType_With_DataBinding_Preserves_Data()
    {
        var definition = new OntologyDefinition { DisplayName = "RoundTrip" };
        var et = new EntityType
        {
            Id = 500,
            Name = "Equipment",
            Namespace = "usertypes",
            NamespaceType = "Custom",
            DisplayNamePropertyId = 5001,
            BaseEntityTypeId = 10
        };
        et.EntityIdParts.Add(5001);
        et.Properties.Add(new EntityTypeProperty { Id = 5001, Name = "SerialNumber", ValueType = PropertyValueType.String });
        et.TimeSeriesProperties.Add(new EntityTypeProperty { Id = 5002, Name = "Vibration", ValueType = PropertyValueType.Double });
        et.DataBindings.Add(new DataBinding
        {
            Id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            DataBindingType = DataBindingType.NonTimeSeries,
            SourceTableProperties = new LakehouseTableProperties
            {
                WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                ItemId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                SourceTableName = "equipment"
            }
        });
        et.DataBindings[0].PropertyBindings.Add(new PropertyBinding { SourceColumnName = "serial", TargetPropertyId = "5001" });
        definition.EntityTypes.Add(et);

        // Serialize then deserialize
        string serialized = OntologyClient.SerializeDefinitionParts(definition);
        using var doc = JsonDocument.Parse(serialized);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.DisplayName, Is.EqualTo("RoundTrip"));
        Assert.That(result.EntityTypes, Has.Count.EqualTo(1));

        EntityType resultEt = result.EntityTypes[0];
        Assert.That(resultEt.Id, Is.EqualTo(500));
        Assert.That(resultEt.Name, Is.EqualTo("Equipment"));
        Assert.That(resultEt.DisplayNamePropertyId, Is.EqualTo(5001));
        Assert.That(resultEt.BaseEntityTypeId, Is.EqualTo(10));
        Assert.That(resultEt.EntityIdParts, Has.Count.EqualTo(1));
        Assert.That(resultEt.Properties, Has.Count.EqualTo(1));
        Assert.That(resultEt.Properties[0].ValueType, Is.EqualTo(PropertyValueType.String));
        Assert.That(resultEt.TimeSeriesProperties, Has.Count.EqualTo(1));
        Assert.That(resultEt.DataBindings, Has.Count.EqualTo(1));
        Assert.That(resultEt.DataBindings[0].PropertyBindings, Has.Count.EqualTo(1));
        Assert.That(resultEt.DataBindings[0].PropertyBindings[0].SourceColumnName, Is.EqualTo("serial"));
    }

    [Test]
    public void RoundTrip_RelationshipType_With_DataBinding_Preserves_Data()
    {
        var definition = new OntologyDefinition { DisplayName = "RelRT" };
        var rt = new RelationshipType
        {
            Id = 300,
            Name = "LocatedIn",
            SourceEntityTypeId = 100,
            TargetEntityTypeId = 101
        };
        rt.DataBindings.Add(new RelationshipDataBinding
        {
            Id = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            DataSource = new LakehouseTableProperties
            {
                WorkspaceId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                ItemId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                SourceTableName = "location_rels"
            }
        });
        rt.DataBindings[0].SourceKeyBindings.Add(new PropertyBinding { SourceColumnName = "src_id", TargetPropertyId = "1001" });
        rt.DataBindings[0].TargetKeyBindings.Add(new PropertyBinding { SourceColumnName = "tgt_id", TargetPropertyId = "2001" });
        definition.RelationshipTypes.Add(rt);

        string serialized = OntologyClient.SerializeDefinitionParts(definition);
        using var doc = JsonDocument.Parse(serialized);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        Assert.That(result.RelationshipTypes, Has.Count.EqualTo(1));
        RelationshipType resultRt = result.RelationshipTypes[0];
        Assert.That(resultRt.Id, Is.EqualTo(300));
        Assert.That(resultRt.SourceEntityTypeId, Is.EqualTo(100));
        Assert.That(resultRt.TargetEntityTypeId, Is.EqualTo(101));
        Assert.That(resultRt.DataBindings, Has.Count.EqualTo(1));
        Assert.That(resultRt.DataBindings[0].SourceKeyBindings, Has.Count.EqualTo(1));
        Assert.That(resultRt.DataBindings[0].TargetKeyBindings, Has.Count.EqualTo(1));
    }

    [Test]
    public void RoundTrip_Eventhouse_DataSource_Preserved()
    {
        var definition = new OntologyDefinition();
        var et = new EntityType { Id = 100, Name = "Sensor" };
        et.DataBindings.Add(new DataBinding
        {
            Id = Guid.NewGuid(),
            DataBindingType = DataBindingType.TimeSeries,
            SourceTableProperties = new EventhouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "events",
                ClusterUri = "https://cluster.kusto.windows.net",
                DatabaseName = "sensordb"
            }
        });
        definition.EntityTypes.Add(et);

        string serialized = OntologyClient.SerializeDefinitionParts(definition);
        using var doc = JsonDocument.Parse(serialized);
        OntologyDefinition result = OntologyClient.DeserializeDefinitionParts(doc.RootElement);

        var stp = result.EntityTypes[0].DataBindings[0].SourceTableProperties;
        Assert.That(stp, Is.InstanceOf<EventhouseTableProperties>());
        var eh = (EventhouseTableProperties)stp!;
        Assert.That(eh.ClusterUri, Is.EqualTo("https://cluster.kusto.windows.net"));
        Assert.That(eh.DatabaseName, Is.EqualTo("sensordb"));
    }

    // ─── Helper to build definition-parts JSON ──────────────────────────

    private static string BuildDefinitionPartsJson(IEnumerable<(string path, string payload)> parts)
    {
        var partsArray = new List<object>();
        foreach (var (path, payload) in parts)
        {
            string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
            partsArray.Add(new { path, payload = base64, payloadType = "InlineBase64" });
        }

        var envelope = new { definition = new { parts = partsArray } };
        return JsonSerializer.Serialize(envelope);
    }
}
