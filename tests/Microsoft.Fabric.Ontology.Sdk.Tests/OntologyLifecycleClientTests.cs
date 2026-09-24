// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyLifecycleClientTests
{
    private static readonly Guid s_workspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid s_ontologyId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid s_folderId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid s_sensitivityLabelId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Test]
    public void List_Maps_Items_And_Traverses_Fabric_Pages()
    {
        string continuationUri =
            $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies" +
            "?continuationToken=next-token";
        var firstResponse = new MockPipelineResponse(
            200,
            $$"""
            {
              "value": [{
                "id": "{{s_ontologyId}}",
                "workspaceId": "{{s_workspaceId}}",
                "folderId": "{{s_folderId}}",
                "displayName": "First",
                "description": "First description",
                "type": "Ontology"
              }],
              "continuationToken": "next-token",
              "continuationUri": "https://example.test/v1/workspaces/{{s_workspaceId}}/ontologies?continuationToken=next-token"
            }
            """);
        var secondResponse = new MockPipelineResponse(
            200,
            $$"""
            {
              "value": [{
                "id": "44444444-4444-4444-4444-444444444444",
                "workspaceId": "{{s_workspaceId}}",
                "displayName": "Second",
                "type": "Ontology"
              }]
            }
            """);
        using var transport = new MockPipelineTransport(firstResponse, secondResponse);
        OntologyClient client = CreateClient(transport);

        OntologyItem[] items = client.ListOntologies(s_workspaceId).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(items, Has.Length.EqualTo(2));
            AssertItem(items[0], s_ontologyId, s_folderId, "First", "First description");
            Assert.That(items[1].DisplayName, Is.EqualTo("Second"));
            Assert.That(
                transport.Requests[0].Uri.AbsoluteUri,
                Is.EqualTo($"https://example.test/v1/workspaces/{s_workspaceId}/ontologies"));
            Assert.That(
                transport.Requests[1].Uri.AbsoluteUri,
                Is.EqualTo(continuationUri));
        });
    }

    [Test]
    public async Task ListAsync_Maps_Items_And_Traverses_Fabric_Pages()
    {
        string continuationUri =
            $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies" +
            "?continuationToken=next-token";
        var firstResponse = new MockPipelineResponse(
            200,
            $$"""
            {
              "value": [{
                "id": "{{s_ontologyId}}",
                "workspaceId": "{{s_workspaceId}}",
                "folderId": "{{s_folderId}}",
                "displayName": "First",
                "description": "First description",
                "type": "Ontology"
              }],
              "continuationToken": "next-token",
              "continuationUri": "https://example.test/v1/workspaces/{{s_workspaceId}}/ontologies?continuationToken=next-token"
            }
            """);
        var secondResponse = new MockPipelineResponse(
            200,
            $$"""
            {
              "value": [{
                "id": "44444444-4444-4444-4444-444444444444",
                "workspaceId": "{{s_workspaceId}}",
                "displayName": "Second",
                "type": "Ontology"
              }]
            }
            """);
        using var transport = new MockPipelineTransport(firstResponse, secondResponse);
        OntologyClient client = CreateClient(transport);
        var items = new List<OntologyItem>();

        await foreach (OntologyItem item in client.ListOntologiesAsync(s_workspaceId))
        {
            items.Add(item);
        }

        Assert.Multiple(() =>
        {
            Assert.That(items, Has.Count.EqualTo(2));
            AssertItem(items[0], s_ontologyId, s_folderId, "First", "First description");
            Assert.That(items[1].DisplayName, Is.EqualTo("Second"));
            Assert.That(transport.Requests, Has.Count.EqualTo(2));
            Assert.That(transport.Requests[1].Uri.AbsoluteUri, Is.EqualTo(continuationUri));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Get_Maps_Item_Metadata_And_Preserves_Raw_Response(bool async)
    {
        var response = new MockPipelineResponse(
            200,
            ItemJson(s_ontologyId, "Equipment", "Equipment description", s_folderId));
        using var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        Response<OntologyItem> result = async
            ? await client.GetOntologyItemAsync(s_workspaceId, s_ontologyId)
            : client.GetOntologyItem(s_workspaceId, s_ontologyId);

        Assert.Multiple(() =>
        {
            AssertItem(result.Value, s_ontologyId, s_folderId, "Equipment", "Equipment description");
            Assert.That(result.GetRawResponse(), Is.SameAs(response));
            Assert.That(transport.Requests.Single().Method, Is.EqualTo(RequestMethod.Get));
            Assert.That(
                transport.Requests.Single().Uri.AbsoluteUri,
                Is.EqualTo(
                    $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}"));
        });
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void Generated_Lifecycle_Response_Is_Disposed_Before_Mapping_Failure(bool create, bool async)
    {
        var response = new MockPipelineResponse(
            create ? 201 : 200,
            """{"displayName":"Equipment","type":"Ontology"}""");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            _ = Assert.CatchAsync<JsonException>(async () =>
            {
                if (create)
                {
                    await client.CreateOntologyAsync(s_workspaceId, "Equipment");
                }
                else
                {
                    await client.GetOntologyItemAsync(s_workspaceId, s_ontologyId);
                }
            });
        }
        else
        {
            _ = Assert.Catch<JsonException>(() =>
            {
                if (create)
                {
                    client.CreateOntology(s_workspaceId, "Equipment");
                }
                else
                {
                    client.GetOntologyItem(s_workspaceId, s_ontologyId);
                }
            });
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Create_Uses_Fabric_Item_Route_And_Maps_Response(bool async)
    {
        var response = new MockPipelineResponse(
            201,
            ItemJson(s_ontologyId, "Equipment", "Equipment description", s_folderId));
        using var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        var options = new CreateOntologyOptions
        {
            Description = "Equipment description",
            SensitivityLabelSettings = new OntologySensitivityLabelSettings(s_sensitivityLabelId)
            {
                ApplyStrategy = OntologySensitivityLabelApplyStrategy.Ignore
            }
        };

        Response<OntologyItem> result = async
            ? await client.CreateOntologyAsync(s_workspaceId, "Equipment", options)
            : client.CreateOntology(s_workspaceId, "Equipment", options);

        CapturedRequest request = transport.Requests.Single();
        JsonObject content = (JsonObject)JsonNode.Parse(request.Content!)!;
        Assert.Multiple(() =>
        {
            AssertItem(result.Value, s_ontologyId, s_folderId, "Equipment", "Equipment description");
            Assert.That(result.GetRawResponse(), Is.SameAs(response));
            Assert.That(request.Method, Is.EqualTo(RequestMethod.Post));
            Assert.That(
                request.Uri.AbsoluteUri,
                Is.EqualTo($"https://example.test/v1/workspaces/{s_workspaceId}/ontologies"));
            Assert.That(content["displayName"]!.GetValue<string>(), Is.EqualTo("Equipment"));
            Assert.That(content["description"]!.GetValue<string>(), Is.EqualTo("Equipment description"));
            Assert.That(
                content["sensitivityLabelSettings"]!["labelId"]!.GetValue<Guid>(),
                Is.EqualTo(s_sensitivityLabelId));
            Assert.That(
                content["sensitivityLabelSettings"]!["sensitivityLabelApplyStrategy"]!.GetValue<string>(),
                Is.EqualTo("Ignore"));
            Assert.That(content.ContainsKey("definition"), Is.False);
            Assert.That(content.ContainsKey("model"), Is.False);
        });
    }

    [Test]
    public void Create_With_Default_Label_Strategy_Omits_The_Strategy()
    {
        var response = new MockPipelineResponse(
            201,
            ItemJson(s_ontologyId, "Equipment", string.Empty, folderId: null));
        using var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        client.CreateOntology(
            s_workspaceId,
            "Equipment",
            new CreateOntologyOptions
            {
                SensitivityLabelSettings = new OntologySensitivityLabelSettings(s_sensitivityLabelId)
            });

        JsonObject content = (JsonObject)JsonNode.Parse(transport.Requests.Single().Content!)!;
        JsonObject settings = (JsonObject)content["sensitivityLabelSettings"]!;
        Assert.Multiple(() =>
        {
            Assert.That(settings["labelId"]!.GetValue<Guid>(), Is.EqualTo(s_sensitivityLabelId));
            Assert.That(settings.ContainsKey("sensitivityLabelApplyStrategy"), Is.False);
        });
    }

    [Test]
    public void Create_With_No_Options_Sends_A_Blank_Item_Request()
    {
        var response = new MockPipelineResponse(
            201,
            ItemJson(s_ontologyId, "Blank", string.Empty, folderId: null));
        using var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        client.CreateOntology(s_workspaceId, "Blank", options: null);

        JsonObject content = (JsonObject)JsonNode.Parse(transport.Requests.Single().Content!)!;
        Assert.Multiple(() =>
        {
            Assert.That(content["displayName"]!.GetValue<string>(), Is.EqualTo("Blank"));
            Assert.That(content.ContainsKey("description"), Is.False);
            Assert.That(content.ContainsKey("definition"), Is.False);
            Assert.That(content.ContainsKey("model"), Is.False);
            Assert.That(content.ContainsKey("sensitivityLabelSettings"), Is.False);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Delete_Uses_Fabric_Item_Route_And_Preserves_Response(bool async)
    {
        var response = new MockPipelineResponse(200);
        using var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        Response result = async
            ? await client.DeleteOntologyAsync(s_workspaceId, s_ontologyId)
            : client.DeleteOntology(s_workspaceId, s_ontologyId);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.SameAs(response));
            Assert.That(transport.Requests.Single().Method, Is.EqualTo(RequestMethod.Delete));
            Assert.That(
                transport.Requests.Single().Uri.AbsoluteUri,
                Is.EqualTo(
                    $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}"));
        });
    }

    private static OntologyClient CreateClient(MockPipelineTransport transport)
    {
        return new OntologyClient(
            new Uri("https://example.test"),
            new TestTokenCredential(),
            new OntologyClientOptions { Transport = transport });
    }

    private static string ItemJson(
        Guid id,
        string displayName,
        string description,
        Guid? folderId)
    {
        var item = new JsonObject
        {
            ["id"] = id,
            ["workspaceId"] = s_workspaceId,
            ["displayName"] = displayName,
            ["description"] = description,
            ["type"] = "Ontology"
        };
        if (folderId.HasValue)
        {
            item["folderId"] = folderId.Value;
        }

        return item.ToJsonString();
    }

    private static void AssertItem(
        OntologyItem item,
        Guid id,
        Guid? folderId,
        string displayName,
        string description)
    {
        Assert.Multiple(() =>
        {
            Assert.That(item.Id, Is.EqualTo(id));
            Assert.That(item.WorkspaceId, Is.EqualTo(s_workspaceId));
            Assert.That(item.FolderId, Is.EqualTo(folderId));
            Assert.That(item.DisplayName, Is.EqualTo(displayName));
            Assert.That(item.Description, Is.EqualTo(description));
        });
    }
}
