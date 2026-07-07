// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Linq;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Api.Core.Models;
using Microsoft.Fabric.Ontology.Sdk.Models;
using Moq;
using FabricOntologyDefinitionPart = Microsoft.Fabric.Api.Ontology.Models.OntologyDefinitionPart;
using OntologyModel = Microsoft.Fabric.Ontology.Sdk.Models.Ontology;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyClientTests
{
    // ─── Constructor / null-guard tests ──────────────────────────────────

    [Test]
    public void Constructor_Throws_On_Null_Endpoint()
    {
        TokenCredential credential = new Mock<TokenCredential>().Object;
        _ = Assert.Throws<ArgumentNullException>(() => new OntologyClient(null!, credential));
    }

    [Test]
    public void Constructor_Throws_On_Null_Credential()
    {
        _ = Assert.Throws<ArgumentNullException>(() => new OntologyClient(new Uri("https://api.fabric.microsoft.com"), null!));
    }

    [Test]
    public void Constructor_Accepts_Defaults()
    {
        TokenCredential credential = new Mock<TokenCredential>().Object;
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);
        Assert.That(client.Endpoint, Is.EqualTo(new Uri("https://api.fabric.microsoft.com")));
    }

    [Test]
    public void Endpoint_Property_Is_Virtual_And_Mockable()
    {
        var expectedUri = new Uri("https://mock.fabric.microsoft.com");
        var mockClient = new Mock<OntologyClient>();
        _ = mockClient.SetupGet(c => c.Endpoint).Returns(expectedUri);
        Assert.That(mockClient.Object.Endpoint, Is.EqualTo(expectedUri));
    }

    [Test]
    public void FabricApiVersion_Matches_Package_LatestVersion()
    {
        // This test is a canary for maintainers: if Microsoft.Fabric.Api introduces a new
        // LatestVersion (e.g. V2), OntologyClient.FabricApiVersion must be updated to match.
        // The test derives the expected version string from the package's ServiceVersion enum
        // by reading the internal Version property via reflection (same convention the package
        // uses internally: enum name lowercased, e.g. V1 → "v1").
        var optType = typeof(Microsoft.Fabric.Api.Ontology.OntologyClientOptions);
        var versionProp = optType.GetProperty(
            "Version",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var packageVersion = versionProp?.GetValue(new Microsoft.Fabric.Api.Ontology.OntologyClientOptions()) as string;

        Assert.That(packageVersion, Is.Not.Null.And.Not.Empty,
            "Could not read OntologyClientOptions.Version via reflection. " +
            "If the internal property was renamed, verify OntologyClient.FabricApiVersion manually.");

        Assert.That(OntologyClient.FabricApiVersion, Is.EqualTo(packageVersion),
            $"OntologyClient.FabricApiVersion ('{OntologyClient.FabricApiVersion}') does not match the " +
            $"package's current LatestVersion ('{packageVersion}'). " +
            "Update the FabricApiVersion constant in OntologyClient.cs to match the new version.");
    }

    // ─── Custom policy forwarding tests ─────────────────────────────────

    [Test]
    public void CreateFabricClientOptions_Forwards_PerCall_Policy()
    {
        var options = new OntologyClientOptions();
        var policy = new Mock<HttpPipelinePolicy>().Object;
        options.AddPolicy(policy, HttpPipelinePosition.PerCall);

        var fabricOptions = InvokeCreateFabricClientOptions(options);

        var policies = GetClientOptionsPolicies(fabricOptions);
        Assert.That(policies.Any(p => ReferenceEquals(p.policy, policy) && p.position == HttpPipelinePosition.PerCall),
            Is.True,
            "PerCall policy was not forwarded to the Fabric client options.");
    }

    [Test]
    public void CreateFabricClientOptions_Forwards_PerRetry_Policy()
    {
        var options = new OntologyClientOptions();
        var policy = new Mock<HttpPipelinePolicy>().Object;
        options.AddPolicy(policy, HttpPipelinePosition.PerRetry);

        var fabricOptions = InvokeCreateFabricClientOptions(options);

        var policies = GetClientOptionsPolicies(fabricOptions);
        Assert.That(policies.Any(p => ReferenceEquals(p.policy, policy) && p.position == HttpPipelinePosition.PerRetry),
            Is.True,
            "PerRetry policy was not forwarded to the Fabric client options.");
    }

    [Test]
    public void CreateFabricClientOptions_Forwards_Multiple_Policies()
    {
        var options = new OntologyClientOptions();
        var perCallPolicy = new Mock<HttpPipelinePolicy>().Object;
        var perRetryPolicy = new Mock<HttpPipelinePolicy>().Object;
        options.AddPolicy(perCallPolicy, HttpPipelinePosition.PerCall);
        options.AddPolicy(perRetryPolicy, HttpPipelinePosition.PerRetry);

        var fabricOptions = InvokeCreateFabricClientOptions(options);

        var policies = GetClientOptionsPolicies(fabricOptions);
        Assert.That(policies.Any(p => ReferenceEquals(p.policy, perCallPolicy) && p.position == HttpPipelinePosition.PerCall),
            Is.True, "PerCall policy was not forwarded.");
        Assert.That(policies.Any(p => ReferenceEquals(p.policy, perRetryPolicy) && p.position == HttpPipelinePosition.PerRetry),
            Is.True, "PerRetry policy was not forwarded.");
    }

    [Test]
    public void CreateFabricClientOptions_No_Policies_Does_Not_Throw()
    {
        var options = new OntologyClientOptions();

        var fabricOptions = InvokeCreateFabricClientOptions(options);

        Assert.That(fabricOptions, Is.Not.Null);
    }

    /// <summary>
    /// Invokes the private static <c>CreateFabricClientOptions</c> method via reflection.
    /// </summary>
    private static Microsoft.Fabric.Api.Ontology.OntologyClientOptions InvokeCreateFabricClientOptions(OntologyClientOptions options)
    {
        var method = typeof(OntologyClient).GetMethod(
            "CreateFabricClientOptions",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        Assert.That(method, Is.Not.Null, "CreateFabricClientOptions method not found via reflection.");

        var result = method!.Invoke(null, [options]);
        Assert.That(result, Is.Not.Null, "CreateFabricClientOptions returned null unexpectedly.");

        return (Microsoft.Fabric.Api.Ontology.OntologyClientOptions)result!;
    }

    /// <summary>
    /// Reads the internal <c>Policies</c> property from an <see cref="Azure.Core.ClientOptions"/>
    /// instance via reflection to verify policies were forwarded.
    /// </summary>
    private static List<(HttpPipelinePosition position, HttpPipelinePolicy policy)> GetClientOptionsPolicies(Azure.Core.ClientOptions clientOptions)
    {
        var policiesProp = typeof(Azure.Core.ClientOptions).GetProperty(
            "Policies",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        if (policiesProp == null)
        {
            Assert.Inconclusive(
                "Azure.Core.ClientOptions.Policies property not found via reflection. " +
                "This test may need to be updated for the current Azure.Core version.");
        }

        var rawList = policiesProp!.GetValue(clientOptions) as System.Collections.IEnumerable;
        var result = new List<(HttpPipelinePosition position, HttpPipelinePolicy policy)>();
        if (rawList != null)
        {
            foreach (var item in rawList)
            {
                var posField = item.GetType().GetField("Item1");
                var polField = item.GetType().GetField("Item2");
                if (posField != null && polField != null)
                {
                    result.Add(((HttpPipelinePosition)posField.GetValue(item)!, (HttpPipelinePolicy)polField.GetValue(item)!));
                }
            }
        }

        return result;
    }

    [Test]
    public async Task GetOntologyAsync_Is_Virtual_And_Mockable()
    {
        OntologyModel ontology = new() { Id = "ont1", DisplayName = "Test Ontology" };

        var mockResponse = new Mock<Response>();
        var mockClient = new Mock<OntologyClient>();
        _ = mockClient
            .Setup(c => c.GetOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(ontology, mockResponse.Object));

        Response<OntologyModel> result = await mockClient.Object.GetOntologyAsync("ws1", "item1");

        Assert.That(result.Value.Id, Is.EqualTo("ont1"));
        Assert.That(result.Value.DisplayName, Is.EqualTo("Test Ontology"));
    }

    [Test]
    public async Task UpdateOntologyAsync_Is_Virtual_And_Mockable()
    {
        var mockResponse = new Mock<Response>();
        _ = mockResponse.SetupGet(r => r.Status).Returns(200);

        var mockClient = new Mock<OntologyClient>();
        _ = mockClient
            .Setup(c => c.UpdateOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OntologyModel>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse.Object);

        var ontology = new OntologyModel { DisplayName = "Updated" };
        Response response = await mockClient.Object.UpdateOntologyAsync("ws1", "item1", ontology);

        Assert.That(response.Status, Is.EqualTo(200));
        mockClient.Verify(c => c.UpdateOntologyAsync("ws1", "item1", ontology, default), Times.Once);
    }

    [Test]
    public async Task UpdateOntologyAsync_With_Ontology_Infers_ItemId()
    {
        var ontology = new OntologyModel { Id = "item1", DisplayName = "Updated" };
        var mockResponse = new Mock<Response>();
        _ = mockResponse.SetupGet(r => r.Status).Returns(200);

        var mockClient = new Mock<OntologyClient> { CallBase = true };
        _ = mockClient
            .Setup(c => c.UpdateOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OntologyModel>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse.Object);

        Response response = await mockClient.Object.UpdateOntologyAsync("ws1", ontology);

        Assert.That(response.Status, Is.EqualTo(200));
        mockClient.Verify(c => c.UpdateOntologyAsync("ws1", "item1", ontology, default), Times.Once);
    }

    [Test]
    public void UpdateOntology_With_Ontology_Infers_ItemId()
    {
        var ontology = new OntologyModel { Id = "item1", DisplayName = "Updated" };
        var mockResponse = new Mock<Response>();
        _ = mockResponse.SetupGet(r => r.Status).Returns(200);

        var mockClient = new Mock<OntologyClient> { CallBase = true };
        _ = mockClient
            .Setup(c => c.UpdateOntology(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OntologyModel>(),
                It.IsAny<CancellationToken>()))
            .Returns(mockResponse.Object);

        Response response = mockClient.Object.UpdateOntology("ws1", ontology);

        Assert.That(response.Status, Is.EqualTo(200));
        mockClient.Verify(c => c.UpdateOntology("ws1", "item1", ontology, default), Times.Once);
    }

    [Test]
    public async Task CreateOntologyAsync_Is_Virtual_And_Mockable()
    {
        OntologyReference created = new() { Id = "ont1", DisplayName = "New Ontology" };
        var mockResponse = new Mock<Response>();

        var mockClient = new Mock<OntologyClient>();
        _ = mockClient
            .Setup(c => c.CreateOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CreateOntologyOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(created, mockResponse.Object));

        Response<OntologyReference> result = await mockClient.Object.CreateOntologyAsync(
            "ws1",
            "New Ontology",
            new CreateOntologyOptions());

        Assert.That(result.Value.Id, Is.EqualTo("ont1"));
        Assert.That(result.Value.DisplayName, Is.EqualTo("New Ontology"));
    }

    [Test]
    public async Task DeleteOntologyAsync_Is_Virtual_And_Mockable()
    {
        var mockResponse = new Mock<Response>();
        _ = mockResponse.SetupGet(r => r.Status).Returns(204);

        var mockClient = new Mock<OntologyClient>();
        _ = mockClient
            .Setup(c => c.DeleteOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse.Object);

        Response response = await mockClient.Object.DeleteOntologyAsync("ws1", "item1");

        Assert.That(response.Status, Is.EqualTo(204));
    }

    [Test]
    public async Task ListOntologiesAsync_Is_Virtual_And_Mockable()
    {
        IReadOnlyList<OntologyReference> listed =
        [
            new OntologyReference { Id = "ont1", DisplayName = "Ontology 1" },
            new OntologyReference { Id = "ont2", DisplayName = "Ontology 2" }
        ];

        var mockClient = new Mock<OntologyClient>();
        _ = mockClient
            .Setup(c => c.ListOntologiesAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(listed);

        IReadOnlyList<OntologyReference> result = await mockClient.Object.ListOntologiesAsync("ws1");

        Assert.That(result, Has.Count.EqualTo(2));
    }

    // ─── Argument-validation tests ──────────────────────────────────────

    [Test]
    public void GetOntologyAsync_Throws_On_Null_WorkspaceId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.GetOntologyAsync(null!, "item1"));
    }

    [Test]
    public void GetOntologyAsync_Throws_On_Null_ItemId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.GetOntologyAsync("ws1", null!));
    }

    [Test]
    public void UpdateOntologyAsync_Throws_On_Null_Ontology()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.UpdateOntologyAsync("ws1", "item1", null!));
    }

    [Test]
    public void UpdateOntologyAsync_With_Ontology_Throws_On_Null_Ontology()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.UpdateOntologyAsync("ws1", null!));
    }

    [Test]
    public void UpdateOntologyAsync_With_Ontology_Throws_On_Missing_OntologyId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentException>(async () => await client.UpdateOntologyAsync("ws1", new OntologyModel()));
    }

    [Test]
    public void UpdateOntology_With_Ontology_Throws_On_Null_Ontology()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.Throws<ArgumentNullException>(() => client.UpdateOntology("ws1", null!));
    }

    [Test]
    public void UpdateOntology_With_Ontology_Throws_On_Missing_OntologyId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.Throws<ArgumentException>(() => client.UpdateOntology("ws1", new OntologyModel()));
    }

    [Test]
    public void ListOntologiesAsync_Throws_On_Null_WorkspaceId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.ListOntologiesAsync(null!));
    }

    [Test]
    public void CreateOntologyAsync_Throws_On_Null_DisplayName()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.CreateOntologyAsync("ws1", null!));
    }

    [Test]
    public void DeleteOntologyAsync_Throws_On_Null_ItemId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.DeleteOntologyAsync("ws1", (string)null!));
    }

    [Test]
    public void BuildCreateRequest_Includes_Definition_When_Provided()
    {
        var definition = new OntologyModel { DisplayName = "Definition Name" };
        definition.Entities.Add(new OntologyEntity { Name = "Sensor", BackingTable = "Sensors" });

        var options = new CreateOntologyOptions
        {
            Description = "desc",
            Definition = definition
        };

        Fabric.Api.Ontology.Models.CreateOntologyRequest request = OntologyClient.BuildCreateRequest("Ontology_1", options);

        Assert.That(request.DisplayName, Is.EqualTo("Ontology_1"));
        Assert.That(request.Description, Is.EqualTo("desc"));
        Assert.That(request.Definition, Is.Not.Null);
        Assert.That(request.Definition!.Parts.Count, Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void BuildCreateRequest_Without_Definition_Keeps_Definition_Null()
    {
        Fabric.Api.Ontology.Models.CreateOntologyRequest request = OntologyClient.BuildCreateRequest(
            "Ontology_1",
            new CreateOntologyOptions { Description = "desc" });

        Assert.That(request.DisplayName, Is.EqualTo("Ontology_1"));
        Assert.That(request.Description, Is.EqualTo("desc"));
        Assert.That(request.Definition, Is.Null);
    }

    [Test]
    public void DeleteOntologyAsync_Throws_On_Null_Ontology_Object()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.DeleteOntologyAsync("ws1", (OntologyModel)null!));
    }

    [Test]
    public void DeleteOntologyAsync_Throws_On_Null_Ontology_Reference()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        _ = Assert.ThrowsAsync<ArgumentNullException>(async () => await client.DeleteOntologyAsync("ws1", (OntologyReference)null!));
    }

    [Test]
    public void DeleteOntologyAsync_Throws_On_Missing_OntologyId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        var ontology = new OntologyModel { Id = null };

        ArgumentException? ex = Assert.ThrowsAsync<ArgumentException>(async () => await client.DeleteOntologyAsync("ws1", ontology));

        Assert.That(ex!.ParamName, Is.EqualTo("ontology"));
    }

    [Test]
    public void DeleteOntologyAsync_Throws_On_Missing_OntologyReferenceId()
    {
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), new Mock<TokenCredential>().Object);
        var ontologyReference = new OntologyReference { Id = null };

        ArgumentException? ex = Assert.ThrowsAsync<ArgumentException>(async () => await client.DeleteOntologyAsync("ws1", ontologyReference));

        Assert.That(ex!.ParamName, Is.EqualTo("ontologyReference"));
    }


    // ─── Serialization round-trip tests (TMSL++ / model.bim) ────────────

    [Test]
    public void BuildUpdateRequest_Produces_Platform_And_ModelBim_Parts()
    {
        var definition = new OntologyModel { DisplayName = "My Ontology" };

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        IList<FabricOntologyDefinitionPart> parts = request.Definition.Parts;

        Assert.That(parts, Has.Count.EqualTo(2));

        FabricOntologyDefinitionPart platformPart = parts.First(p => p.Path == ".platform");
        Assert.That(platformPart.PayloadType, Is.EqualTo(PayloadType.InlineBase64));
        string platformPayload = Encoding.UTF8.GetString(Convert.FromBase64String(platformPart.Payload));
        Assert.That(platformPayload, Does.Contain("My Ontology"));

        Assert.That(parts.Any(p => p.Path == "model.bim"), Is.True, "Expected a single model.bim part.");
    }

    [Test]
    public void BuildUpdateRequest_Writes_Entities_And_Tables_Into_ModelBim()
    {
        var definition = new OntologyModel { DisplayName = "Ont" };
        var table = new OntologyTable { Name = "Sensors" };
        table.AddColumn(new OntologyColumn { Name = "Temperature", DataType = "double" });
        definition.AddTable(table);

        var entity = new OntologyEntity { Name = "Sensor", BackingTable = "Sensors", DisplayNameProperty = "Temperature" };
        entity.AddProperty(new OntologyEntityProperty
        {
            Name = "Temperature",
            DataType = "double",
            BackingColumn = new OntologyColumnReference { Table = "Sensors", Column = "Temperature" },
        });
        definition.AddEntity(entity);

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        FabricOntologyDefinitionPart modelBim = request.Definition.Parts.First(p => p.Path == "model.bim");
        string json = Encoding.UTF8.GetString(Convert.FromBase64String(modelBim.Payload));

        using var doc = JsonDocument.Parse(json);
        JsonElement model = doc.RootElement.GetProperty("model");
        Assert.That(model.GetProperty("tables")[0].GetProperty("name").GetString(), Is.EqualTo("Sensors"));
        JsonElement entityEl = model.GetProperty("entities")[0];
        Assert.That(entityEl.GetProperty("name").GetString(), Is.EqualTo("Sensor"));
        Assert.That(entityEl.GetProperty("backingTable").GetString(), Is.EqualTo("Sensors"));
        Assert.That(entityEl.GetProperty("displayNameProperty").GetString(), Is.EqualTo("Temperature"));
        JsonElement propEl = entityEl.GetProperty("properties")[0];
        Assert.That(propEl.GetProperty("backingColumn").GetProperty("table").GetString(), Is.EqualTo("Sensors"));
        Assert.That(propEl.GetProperty("backingColumn").GetProperty("column").GetString(), Is.EqualTo("Temperature"));
    }

    [Test]
    public void DeserializeFromFabricParts_Reads_Platform_And_ModelBim()
    {
        const string modelBim = /*lang=json,strict*/ """
        {
          "name": "MyModel",
          "compatibilityLevel": 1700,
          "model": {
            "name": "Model",
            "tables": [
              { "name": "Sensors", "columns": [ { "name": "Temperature", "dataType": "double" } ] }
            ],
            "entities": [
              {
                "name": "Sensor",
                "backingTable": "Sensors",
                "displayNameProperty": "Temperature",
                "keyProperties": [ "Temperature" ],
                "properties": [
                  { "name": "Temperature", "dataType": "double", "backingColumn": { "table": "Sensors", "column": "Temperature" } }
                ]
              }
            ]
          }
        }
        """;

        List<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            (".platform", /*lang=json,strict*/ """{"metadata":{"type":"Ontology","displayName":"Test"}}"""),
            ("model.bim", modelBim),
        ]);

        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

        Assert.That(result.DisplayName, Is.EqualTo("Test"));
        Assert.That(result.CompatibilityLevel, Is.EqualTo(1700));
        Assert.That(result.Tables, Has.Count.EqualTo(1));
        Assert.That(result.Tables[0].Columns[0].DataType, Is.EqualTo("double"));
        Assert.That(result.Entities, Has.Count.EqualTo(1));
        OntologyEntity entity = result.Entities[0];
        Assert.That(entity.BackingTable, Is.EqualTo("Sensors"));
        Assert.That(entity.DisplayNameProperty, Is.EqualTo("Temperature"));
        Assert.That(entity.KeyProperties, Does.Contain("Temperature"));
        Assert.That(entity.Properties[0].BackingColumn!.Column, Is.EqualTo("Temperature"));
    }

    [Test]
    public void DeserializeFromFabricParts_Handles_Empty_Parts()
    {
        List<FabricOntologyDefinitionPart> parts = [];
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

        Assert.That(result.Tables, Is.Empty);
        Assert.That(result.Entities, Is.Empty);
        Assert.That(result.Relationships, Is.Empty);
    }

    [Test]
    public void RoundTrip_Preserves_Entities_Tables_And_Relationships()
    {
        var definition = new OntologyModel { DisplayName = "Ont", Description = "desc" };

        var table = new OntologyTable { Name = "Sensors" };
        table.AddColumn(new OntologyColumn { Name = "SerialNumber", DataType = "string" });
        table.AddPartition(new OntologyPartition { Name = "p", SourceExpression = "let Source = 1 in Source" });
        definition.AddTable(table);

        var entity = new OntologyEntity { Name = "Sensor", BackingTable = "Sensors", DisplayNameProperty = "SerialNumber" };
        entity.KeyProperties.Add("SerialNumber");
        entity.AddProperty(new OntologyEntityProperty
        {
            Name = "SerialNumber",
            DataType = "string",
            BackingColumn = new OntologyColumnReference { Table = "Sensors", Column = "SerialNumber" },
        });
        definition.AddEntity(entity);

        definition.AddRelationship(new OntologyRelationship
        {
            Name = "SensorToPlant",
            FromTable = "Sensors",
            FromColumn = "PlantId",
            ToTable = "Plants",
            ToColumn = "Id",
        });

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(request.Definition.Parts);

        Assert.That(result.DisplayName, Is.EqualTo("Ont"));
        Assert.That(result.Description, Is.EqualTo("desc"));
        Assert.That(result.Tables, Has.Count.EqualTo(1));
        Assert.That(result.Tables[0].Columns[0].Name, Is.EqualTo("SerialNumber"));
        Assert.That(result.Tables[0].Partitions[0].SourceType, Is.EqualTo("m"));
        Assert.That(result.Entities, Has.Count.EqualTo(1));
        Assert.That(result.Entities[0].KeyProperties, Does.Contain("SerialNumber"));
        Assert.That(result.Entities[0].Properties[0].BackingColumn!.Table, Is.EqualTo("Sensors"));
        Assert.That(result.Relationships, Has.Count.EqualTo(1));
        Assert.That(result.Relationships[0].ToTable, Is.EqualTo("Plants"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_ModelBim_Members()
    {
        const string modelBim = /*lang=json,strict*/ """
        {
          "name": "MyModel",
          "model": {
            "tables": [
              {
                "name": "Sensors",
                "columns": [ { "name": "Temperature", "dataType": "double", "lineageTag": "col-lin-1" } ],
                "measures": [ { "name": "AvgTemp", "expression": "AVERAGE(Sensors[Temperature])" } ]
              }
            ],
            "entities": [
              {
                "name": "Sensor",
                "backingTable": "Sensors",
                "lineageTag": "ent-lin-1",
                "properties": [
                  { "name": "Temperature", "dataType": "double", "lineageTag": "prop-lin-1", "backingColumn": { "table": "Sensors", "column": "Temperature" } }
                ]
              }
            ]
          }
        }
        """;

        List<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            (".platform", /*lang=json,strict*/ """{"metadata":{"type":"Ontology","displayName":"Test"}}"""),
            ("model.bim", modelBim),
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);
        FabricOntologyDefinitionPart modelBimPart = request.Definition.Parts.First(p => p.Path == "model.bim");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(modelBimPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement model = doc.RootElement.GetProperty("model");
        JsonElement table = model.GetProperty("tables")[0];
        Assert.That(table.TryGetProperty("measures", out JsonElement measures), Is.True,
            "Unknown table member 'measures' should round-trip via extension data.");
        Assert.That(measures[0].GetProperty("name").GetString(), Is.EqualTo("AvgTemp"));
        Assert.That(table.GetProperty("columns")[0].GetProperty("lineageTag").GetString(), Is.EqualTo("col-lin-1"));

        JsonElement entity = model.GetProperty("entities")[0];
        Assert.That(entity.GetProperty("lineageTag").GetString(), Is.EqualTo("ent-lin-1"));
        Assert.That(entity.GetProperty("properties")[0].GetProperty("lineageTag").GetString(), Is.EqualTo("prop-lin-1"));
    }

    [Test]
    public void UpdateSurface_Preserves_LineageTags_On_Modified_Entity()
    {
        const string modelBim = /*lang=json,strict*/ """
        {
          "name": "MyModel",
          "model": {
            "tables": [ { "name": "Sensors", "columns": [ { "name": "Temperature", "dataType": "double", "lineageTag": "col-1" } ] } ],
            "entities": [
              {
                "name": "Sensor",
                "backingTable": "Sensors",
                "lineageTag": "ent-1",
                "properties": [
                  { "name": "Temperature", "dataType": "double", "lineageTag": "prop-1", "backingColumn": { "table": "Sensors", "column": "Temperature" } }
                ]
              }
            ]
          }
        }
        """;

        List<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            (".platform", /*lang=json,strict*/ """{"metadata":{"type":"Ontology","displayName":"Test"}}"""),
            ("model.bim", modelBim),
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);

        // Ergonomic edit: change the property data type by name.
        ontology.Entities[0].Properties[0].DataType = "int64";

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(request.Definition.Parts.First(p => p.Path == "model.bim").Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement prop = doc.RootElement.GetProperty("model").GetProperty("entities")[0].GetProperty("properties")[0];
        Assert.That(prop.GetProperty("dataType").GetString(), Is.EqualTo("int64"), "Ergonomic edit should be applied.");
        Assert.That(prop.GetProperty("lineageTag").GetString(), Is.EqualTo("prop-1"), "Lineage tag should be preserved through the edit.");
    }


    // ─── Helper to build Fabric SDK definition parts ────────────────────

    private static List<FabricOntologyDefinitionPart> BuildFabricParts(IEnumerable<(string path, string payload)> parts)
    {
        var fabricParts = new List<FabricOntologyDefinitionPart>();
        foreach ((string path, string payload) in parts)
        {
            string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
            fabricParts.Add(new FabricOntologyDefinitionPart(path, base64, PayloadType.InlineBase64));
        }
        return fabricParts;
    }
}
