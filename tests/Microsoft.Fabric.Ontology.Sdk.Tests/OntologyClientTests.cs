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
        OntologyModel ontology = OntologyModelFactory.Ontology(
            id: "ont1",
            displayName: "Test Ontology");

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
        OntologyReference created = OntologyModelFactory.OntologyReference(id: "ont1", displayName: "New Ontology");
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
            OntologyModelFactory.OntologyReference(id: "ont1", displayName: "Ontology 1"),
            OntologyModelFactory.OntologyReference(id: "ont2", displayName: "Ontology 2")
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
        definition.EntityTypes.Add(new EntityType { Id = 100, Name = "Sensor" });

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

    // ─── Serialization round-trip tests ─────────────────────────────────

    [Test]
    public void BuildUpdateRequest_Produces_Platform_Part()
    {
        var definition = new OntologyModel { DisplayName = "My Ontology" };

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        IList<FabricOntologyDefinitionPart> parts = request.Definition.Parts;

        // Should have .platform and definition.json
        Assert.That(parts.Count, Is.GreaterThanOrEqualTo(2));

        // Decode .platform part
        FabricOntologyDefinitionPart platformPart = parts[0];
        Assert.That(platformPart.Path, Is.EqualTo(".platform"));
        Assert.That(platformPart.PayloadType, Is.EqualTo(PayloadType.InlineBase64));
        string platformPayload = Encoding.UTF8.GetString(Convert.FromBase64String(platformPart.Payload));
        Assert.That(platformPayload, Does.Contain("My Ontology"));
    }

    [Test]
    public void BuildUpdateRequest_Includes_EntityType_And_DataBinding()
    {
        var definition = new OntologyModel();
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

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        IList<FabricOntologyDefinitionPart> parts = request.Definition.Parts;

        bool foundEtDef = false, foundDbDef = false;
        foreach (FabricOntologyDefinitionPart part in parts)
        {
            if (part.Path == "EntityTypes/100/definition.json")
            {
                foundEtDef = true;
            }

            if (part.Path == "EntityTypes/100/DataBindings/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa.json")
            {
                foundDbDef = true;
            }
        }

        Assert.That(foundEtDef, Is.True, "Expected EntityTypes/100/definition.json part");
        Assert.That(foundDbDef, Is.True, "Expected DataBindings part");
    }

    [Test]
    public void BuildUpdateRequest_Includes_RelationshipType_And_Contextualization()
    {
        var definition = new OntologyModel();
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

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        IList<FabricOntologyDefinitionPart> parts = request.Definition.Parts;

        bool foundRtDef = false, foundCtx = false;
        foreach (FabricOntologyDefinitionPart? part in parts)
        {
            if (part == null)
            {
                continue;
            }

            if (part.Path == "RelationshipTypes/200/definition.json")
            {
                foundRtDef = true;
            }

            if (part.Path == "RelationshipTypes/200/Contextualizations/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb.json")
            {
                foundCtx = true;
            }
        }

        Assert.That(foundRtDef, Is.True, "Expected RelationshipTypes/200/definition.json part");
        Assert.That(foundCtx, Is.True, "Expected Contextualizations part");
    }

    [Test]
    public void BuildUpdateRequest_Assigns_Id_To_DataBinding_When_Null()
    {
        var definition = new OntologyModel();
        var et = new EntityType { Id = 100, Name = "Sensor" };
        var dataBinding = new DataBinding
        {
            DataBindingType = DataBindingType.NonTimeSeries,
            SourceTableProperties = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "readings"
            }
        };
        Assert.That(dataBinding.Id, Is.Null, "Precondition: DataBinding.Id should start as null");
        et.DataBindings.Add(dataBinding);
        definition.EntityTypes.Add(et);

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);

        Assert.That(dataBinding.Id, Is.Not.Null, "BuildUpdateRequest should assign an Id to the DataBinding when null");

        string expectedPath = $"EntityTypes/100/DataBindings/{dataBinding.Id!.Value:D}.json";
        bool foundPart = request.Definition.Parts.Any(p => p.Path == expectedPath);
        Assert.That(foundPart, Is.True, $"Expected part path '{expectedPath}' matching the assigned DataBinding.Id");
    }

    [Test]
    public void BuildUpdateRequest_Assigns_Id_To_RelationshipDataBinding_When_Null()
    {
        var definition = new OntologyModel();
        var rt = new RelationshipType { Id = 200, Name = "ConnectedTo", SourceEntityTypeId = 100, TargetEntityTypeId = 101 };
        var rdb = new RelationshipDataBinding
        {
            DataSource = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "relationships"
            }
        };
        Assert.That(rdb.Id, Is.Null, "Precondition: RelationshipDataBinding.Id should start as null");
        rt.DataBindings.Add(rdb);
        definition.RelationshipTypes.Add(rt);

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);

        Assert.That(rdb.Id, Is.Not.Null, "BuildUpdateRequest should assign an Id to the RelationshipDataBinding when null");

        string expectedPath = $"RelationshipTypes/200/Contextualizations/{rdb.Id!.Value:D}.json";
        bool foundPart = request.Definition.Parts.Any(p => p.Path == expectedPath);
        Assert.That(foundPart, Is.True, $"Expected part path '{expectedPath}' matching the assigned RelationshipDataBinding.Id");
    }

    [Test]
    public void DeserializeFromFabricParts_Parses_EntityType_With_Properties()
    {
        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            (".platform", /*lang=json,strict*/ """{"metadata":{"type":"Ontology","displayName":"Test"}}"""),
            ("EntityTypes/100/definition.json", /*lang=json,strict*/ """{"id":"100","name":"Sensor","namespace":"usertypes","namespaceType":"Custom","entityIdParts":["1001"],"displayNamePropertyId":"1001","properties":[{"id":"1001","name":"Temperature","valueType":"Double"}],"timeseriesProperties":[{"id":"2001","name":"Pressure","valueType":"Double"}]}""")
        ]);

        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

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
    public void DeserializeFromFabricParts_Parses_DataBinding_With_Lakehouse()
    {
        var wsId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var dbId = Guid.NewGuid();

        string dbPayload = "{\"id\":\"" + dbId.ToString("D") + "\",\"dataBindingConfiguration\":{\"dataBindingType\":\"TimeSeries\",\"timestampColumnName\":\"ts\",\"propertyBindings\":[{\"sourceColumnName\":\"temp_c\",\"targetPropertyId\":\"1001\"}],\"sourceTableProperties\":{\"sourceType\":\"LakehouseTable\",\"workspaceId\":\"" + wsId.ToString("D") + "\",\"itemId\":\"" + itemId.ToString("D") + "\",\"sourceTableName\":\"sensordata\"}}}";

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", /*lang=json,strict*/ """{"id":"100","name":"Sensor"}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbPayload)
        ]);

        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

        Assert.That(result.EntityTypes[0].DataBindings, Has.Count.EqualTo(1));
        DataBinding db = result.EntityTypes[0].DataBindings[0];
        Assert.That(db.Id, Is.EqualTo(dbId));
        Assert.That(db.DataBindingType, Is.EqualTo(DataBindingType.TimeSeries));
        Assert.That(db.TimestampColumnName, Is.EqualTo("ts"));
        Assert.That(db.PropertyBindings, Has.Count.EqualTo(1));
        Assert.That(db.PropertyBindings[0].SourceColumnName, Is.EqualTo("temp_c"));
        Assert.That(db.SourceTableProperties, Is.InstanceOf<LakehouseTableProperties>());
        var lh = (LakehouseTableProperties)db.SourceTableProperties!;
        Assert.That(lh.SourceTableName, Is.EqualTo("sensordata"));
    }

    [Test]
    public void DeserializeFromFabricParts_Parses_DataBinding_With_Eventhouse()
    {
        var dbId = Guid.NewGuid();
        var ehWsId = Guid.NewGuid();
        var ehItemId = Guid.NewGuid();

        string dbPayload = "{\"id\":\"" + dbId.ToString("D") + "\",\"dataBindingConfiguration\":{\"dataBindingType\":\"NonTimeSeries\",\"propertyBindings\":[],\"sourceTableProperties\":{\"sourceType\":\"KustoTable\",\"workspaceId\":\"" + ehWsId.ToString("D") + "\",\"itemId\":\"" + ehItemId.ToString("D") + "\",\"sourceTableName\":\"events\",\"clusterUri\":\"https://cluster.kusto.windows.net\",\"databaseName\":\"sensordb\"}}}";

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", /*lang=json,strict*/ """{"id":"100","name":"Sensor"}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbPayload)
        ]);

        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

        DataBinding db = result.EntityTypes[0].DataBindings[0];
        Assert.That(db.DataBindingType, Is.EqualTo(DataBindingType.NonTimeSeries));
        Assert.That(db.SourceTableProperties, Is.InstanceOf<EventhouseTableProperties>());
        var eh = (EventhouseTableProperties)db.SourceTableProperties!;
        Assert.That(eh.ClusterUri, Is.EqualTo("https://cluster.kusto.windows.net"));
        Assert.That(eh.DatabaseName, Is.EqualTo("sensordb"));
    }

    [Test]
    public void DeserializeFromFabricParts_Parses_RelationshipType_With_Contextualization()
    {
        var ctxId = Guid.NewGuid();
        var ctxWsId = Guid.NewGuid();
        var ctxItemId = Guid.NewGuid();

        string ctxPayload = "{\"id\":\"" + ctxId.ToString("D") + "\",\"dataBindingTable\":{\"workspaceId\":\"" + ctxWsId.ToString("D") + "\",\"itemId\":\"" + ctxItemId.ToString("D") + "\",\"sourceTableName\":\"rels\"},\"sourceKeyRefBindings\":[{\"sourceColumnName\":\"ParentId\",\"targetPropertyId\":\"1001\"}],\"targetKeyRefBindings\":[{\"sourceColumnName\":\"ChildId\",\"targetPropertyId\":\"2001\"}]}";

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("RelationshipTypes/200/definition.json", /*lang=json,strict*/ """{"id":"200","name":"ConnectedTo","namespace":"usertypes","namespaceType":"Custom","source":{"entityTypeId":"100"},"target":{"entityTypeId":"101"}}"""),
            ($"RelationshipTypes/200/Contextualizations/{ctxId:D}.json", ctxPayload)
        ]);

        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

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
    public void DeserializeFromFabricParts_Handles_Empty_Parts()
    {
        var parts = new List<FabricOntologyDefinitionPart>();
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(parts);

        Assert.That(result.EntityTypes, Is.Empty);
        Assert.That(result.RelationshipTypes, Is.Empty);
    }

    [Test]
    public void RoundTrip_EntityType_With_DataBinding_Preserves_Data()
    {
        var definition = new OntologyModel { DisplayName = "RoundTrip" };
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

        // Serialize via BuildUpdateRequest, then deserialize via DeserializeFromFabricParts
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(request.Definition.Parts);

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
        var definition = new OntologyModel { DisplayName = "RelRT" };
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

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(request.Definition.Parts);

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
        var definition = new OntologyModel();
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

        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(definition);
        OntologyModel result = OntologyClient.DeserializeFromFabricParts(request.Definition.Parts);

        DataSourceProperties? stp = result.EntityTypes[0].DataBindings[0].SourceTableProperties;
        Assert.That(stp, Is.InstanceOf<EventhouseTableProperties>());
        var eh = (EventhouseTableProperties)stp!;
        Assert.That(eh.ClusterUri, Is.EqualTo("https://cluster.kusto.windows.net"));
        Assert.That(eh.DatabaseName, Is.EqualTo("sensordb"));
    }


    // ─── Property shearing prevention tests ─────────────────────────────

    [Test]
    public void RoundTrip_Preserves_Unknown_TopLevel_Properties_In_EntityTypeDefinition()
    {
        // Entity type definition JSON that contains an extra field the SDK does not know about.
        const string etJson = """
            {
              "id": "100",
              "name": "Sensor",
              "namespace": "usertypes",
              "namespaceType": "Custom",
              "visibility": "Visible",
              "entityIdParts": [],
              "properties": [],
              "timeseriesProperties": [],
              "futureFeatureField": "preserved-value"
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", etJson)
        ]);

        // Deserialize
        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);

        // Re-serialize via BuildUpdateRequest
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        // Decode the entity type definition part
        FabricOntologyDefinitionPart etPart = request.Definition.Parts.First(p => p.Path == "EntityTypes/100/definition.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(etPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        Assert.That(doc.RootElement.TryGetProperty("futureFeatureField", out JsonElement val), Is.True,
            "Unknown top-level field should be preserved in the round-tripped entity type definition.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-value"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_EntityTypeProperty()
    {
        // Entity type property element with an extra field the SDK does not know about.
        const string etJson = """
            {
              "id": "100",
              "name": "Sensor",
              "namespace": "usertypes",
              "namespaceType": "Custom",
              "entityIdParts": [],
              "properties": [
                {
                  "id": "1001",
                  "name": "Temperature",
                  "valueType": "Double",
                  "futurePropertyMeta": "preserved-prop"
                }
              ],
              "timeseriesProperties": []
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", etJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart etPart = request.Definition.Parts.First(p => p.Path == "EntityTypes/100/definition.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(etPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement firstProp = doc.RootElement.GetProperty("properties").EnumerateArray().First();
        Assert.That(firstProp.TryGetProperty("futurePropertyMeta", out JsonElement val), Is.True,
            "Unknown property field should be preserved in the round-tripped entity type property.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-prop"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_DataBinding()
    {
        var dbId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string dbJson = $$"""
            {
              "id": "{{dbId:D}}",
              "dataBindingConfiguration": {
                "dataBindingType": "NonTimeSeries",
                "propertyBindings": []
              },
              "futureBindingField": "preserved-binding"
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor","entityIdParts":[],"properties":[],"timeseriesProperties":[]}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart dbPart = request.Definition.Parts
            .First(p => p.Path == $"EntityTypes/100/DataBindings/{dbId:D}.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(dbPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        Assert.That(doc.RootElement.TryGetProperty("futureBindingField", out JsonElement val), Is.True,
            "Unknown top-level field should be preserved in the round-tripped data binding.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-binding"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_DataBindingConfiguration()
    {
        var dbId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string dbJson = $$"""
            {
              "id": "{{dbId:D}}",
              "dataBindingConfiguration": {
                "dataBindingType": "NonTimeSeries",
                "propertyBindings": [],
                "futureConfigField": "preserved-config"
              }
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor","entityIdParts":[],"properties":[],"timeseriesProperties":[]}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart dbPart = request.Definition.Parts
            .First(p => p.Path == $"EntityTypes/100/DataBindings/{dbId:D}.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(dbPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement config = doc.RootElement.GetProperty("dataBindingConfiguration");
        Assert.That(config.TryGetProperty("futureConfigField", out JsonElement val), Is.True,
            "Unknown field inside dataBindingConfiguration should be preserved in the round-tripped data binding.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-config"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_PropertyBinding()
    {
        var dbId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        string dbJson = $$"""
            {
              "id": "{{dbId:D}}",
              "dataBindingConfiguration": {
                "dataBindingType": "NonTimeSeries",
                "propertyBindings": [
                  {
                    "sourceColumnName": "col1",
                    "targetPropertyId": "1001",
                    "futurePbField": "preserved-pb"
                  }
                ]
              }
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor","entityIdParts":[],"properties":[],"timeseriesProperties":[]}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart dbPart = request.Definition.Parts
            .First(p => p.Path == $"EntityTypes/100/DataBindings/{dbId:D}.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(dbPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement firstPb = doc.RootElement
            .GetProperty("dataBindingConfiguration")
            .GetProperty("propertyBindings")
            .EnumerateArray()
            .First();
        Assert.That(firstPb.TryGetProperty("futurePbField", out JsonElement val), Is.True,
            "Unknown field inside a property binding should be preserved in the round-tripped data binding.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-pb"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_SourceTableProperties()
    {
        var dbId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var wsId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        string dbJson = $$"""
            {
              "id": "{{dbId:D}}",
              "dataBindingConfiguration": {
                "dataBindingType": "NonTimeSeries",
                "propertyBindings": [],
                "sourceTableProperties": {
                  "sourceType": "LakehouseTable",
                  "workspaceId": "{{wsId:D}}",
                  "itemId": "{{itemId:D}}",
                  "sourceTableName": "myTable",
                  "futureSourceField": "preserved-source"
                }
              }
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("EntityTypes/100/definition.json", """{"id":"100","name":"Sensor","entityIdParts":[],"properties":[],"timeseriesProperties":[]}"""),
            ($"EntityTypes/100/DataBindings/{dbId:D}.json", dbJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart dbPart = request.Definition.Parts
            .First(p => p.Path == $"EntityTypes/100/DataBindings/{dbId:D}.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(dbPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        JsonElement stp = doc.RootElement
            .GetProperty("dataBindingConfiguration")
            .GetProperty("sourceTableProperties");
        Assert.That(stp.TryGetProperty("futureSourceField", out JsonElement val), Is.True,
            "Unknown field inside sourceTableProperties should be preserved in the round-tripped data binding.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-source"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_RelationshipTypeDefinition()
    {
        const string rtJson = """
            {
              "id": "200",
              "name": "ConnectedTo",
              "namespace": "usertypes",
              "namespaceType": "Custom",
              "source": {"entityTypeId": "100"},
              "target": {"entityTypeId": "101"},
              "futureRelField": "preserved-rel"
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("RelationshipTypes/200/definition.json", rtJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart rtPart = request.Definition.Parts
            .First(p => p.Path == "RelationshipTypes/200/definition.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(rtPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        Assert.That(doc.RootElement.TryGetProperty("futureRelField", out JsonElement val), Is.True,
            "Unknown top-level field should be preserved in the round-tripped relationship type definition.");
        Assert.That(val.GetString(), Is.EqualTo("preserved-rel"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_RelationshipEndpointObjects()
    {
        const string rtJson = """
            {
              "id": "200",
              "name": "ConnectedTo",
              "namespace": "usertypes",
              "namespaceType": "Custom",
              "source": {"entityTypeId": "100", "futureSourceEndpointField": "preserved-src"},
              "target": {"entityTypeId": "101", "futureTargetEndpointField": "preserved-tgt"}
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("RelationshipTypes/200/definition.json", rtJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart rtPart = request.Definition.Parts
            .First(p => p.Path == "RelationshipTypes/200/definition.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(rtPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        Assert.That(doc.RootElement.GetProperty("source").TryGetProperty("futureSourceEndpointField", out JsonElement srcVal), Is.True,
            "Unknown field in 'source' sub-object should be preserved.");
        Assert.That(srcVal.GetString(), Is.EqualTo("preserved-src"));

        Assert.That(doc.RootElement.GetProperty("target").TryGetProperty("futureTargetEndpointField", out JsonElement tgtVal), Is.True,
            "Unknown field in 'target' sub-object should be preserved.");
        Assert.That(tgtVal.GetString(), Is.EqualTo("preserved-tgt"));
    }

    [Test]
    public void RoundTrip_Preserves_Unknown_Properties_In_RelationshipDataBinding()
    {
        var ctxId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var wsId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        string ctxJson = $$"""
            {
              "id": "{{ctxId:D}}",
              "dataBindingTable": {
                "workspaceId": "{{wsId:D}}",
                "itemId": "{{itemId:D}}",
                "sourceTableName": "rels",
                "futureTableField": "preserved-table"
              },
              "sourceKeyRefBindings": [],
              "targetKeyRefBindings": [],
              "futureCtxField": "preserved-ctx"
            }
            """;

        IList<FabricOntologyDefinitionPart> parts = BuildFabricParts(
        [
            ("RelationshipTypes/200/definition.json", """{"id":"200","name":"ConnectedTo","source":{"entityTypeId":"100"},"target":{"entityTypeId":"101"}}"""),
            ($"RelationshipTypes/200/Contextualizations/{ctxId:D}.json", ctxJson)
        ]);

        OntologyModel ontology = OntologyClient.DeserializeFromFabricParts(parts);
        Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest request = OntologyClient.BuildUpdateRequest(ontology);

        FabricOntologyDefinitionPart ctxPart = request.Definition.Parts
            .First(p => p.Path == $"RelationshipTypes/200/Contextualizations/{ctxId:D}.json");
        string outputJson = Encoding.UTF8.GetString(Convert.FromBase64String(ctxPart.Payload));

        using var doc = JsonDocument.Parse(outputJson);
        Assert.That(doc.RootElement.TryGetProperty("futureCtxField", out JsonElement ctxVal), Is.True,
            "Unknown top-level field should be preserved in the round-tripped relationship data binding.");
        Assert.That(ctxVal.GetString(), Is.EqualTo("preserved-ctx"));

        Assert.That(doc.RootElement.GetProperty("dataBindingTable").TryGetProperty("futureTableField", out JsonElement tableVal), Is.True,
            "Unknown field inside dataBindingTable should be preserved in the round-tripped relationship data binding.");
        Assert.That(tableVal.GetString(), Is.EqualTo("preserved-table"));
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
