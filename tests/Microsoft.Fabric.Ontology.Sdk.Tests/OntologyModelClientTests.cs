// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyModelClientTests
{
    private static readonly Guid s_workspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid s_ontologyId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Test]
    public void Definition_Requests_Identify_The_Package_Preview_Version()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(
            transport.Requests.Single().Header("User-Agent"),
            Does.Contain("azsdk-net-Microsoft.Fabric.Ontology.Sdk/1.0.0-beta.5"));
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void Flat_Fabric_Error_Envelope_Preserves_Code_Message_RequestId_And_Response(bool async, bool update)
    {
        const string body = """
            {"requestId":"request-123","errorCode":"EntityNotFound","message":"The ontology does not exist.","isRetriable":false}
            """;
        var response = new MockPipelineResponse(404, body).WithHeader("Content-Type", "application/json");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        RequestFailedException? error;
        if (async)
        {
            error = Assert.ThrowsAsync<RequestFailedException>(async () =>
            {
                if (update)
                {
                    await client.UpdateOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
                }
                else
                {
                    await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId);
                }
            });
        }
        else
        {
            error = Assert.Throws<RequestFailedException>(() =>
            {
                if (update)
                {
                    client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
                }
                else
                {
                    client.GetOntologyModel(s_workspaceId, s_ontologyId);
                }
            });
        }

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(404));
            Assert.That(error.ErrorCode, Is.EqualTo("EntityNotFound"));
            Assert.That(error.Message, Does.Contain("The ontology does not exist."));
            Assert.That(error.Message, Does.Contain("request-123"));
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(response.Content.ToString(), Is.EqualTo(body));
            Assert.That(transport.Requests, Has.Count.EqualTo(1));
        });
    }

    [TestCase("""{"error":{"code":"StandardCode","message":"Standard error"}}""", "StandardCode")]
    [TestCase("""{"errorCode":42,"message":"Malformed code"}""", null)]
    [TestCase("""<html>Bad gateway</html>""", null)]
    public void Other_Error_Envelopes_Retain_Azure_Fallback_Behavior(string body, string? code)
    {
        var response = new MockPipelineResponse(400, body).WithHeader("Content-Type", "application/json");
        var transport = new MockPipelineTransport(response);
        RequestFailedException? error = Assert.Throws<RequestFailedException>(() =>
            CreateClient(transport).GetOntologyModel(s_workspaceId, s_ontologyId));
        Assert.That(error!.Status, Is.EqualTo(400));
        Assert.That(error.ErrorCode, Is.EqualTo(code));
        Assert.That(error.GetRawResponse(), Is.SameAs(response));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Malformed_Successful_Get_Response_Is_Disposed(bool async)
    {
        var response = new MockPipelineResponse(200, "not json");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            _ = Assert.CatchAsync<JsonException>(async () =>
                await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId));
        }
        else
        {
            _ = Assert.Catch<JsonException>(() =>
                client.GetOntologyModel(s_workspaceId, s_ontologyId));
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Update_Prepares_A_Clone_And_Removes_Get_Shaped_Derived_Name_Fields(bool async)
    {
        const string responseJson = """
            {"compatibilityLevel":1000000,"model":{
            "entities":[{"name":"E","namespace":"default","displayName":"E","properties":[{"name":"P","namespace":"keep-property-extension"}]}],
            "entityRelationships":[{"name":"R","Namespace":null,"DisplayName":42,"future":true}],
            "rules":[{"name":"Rule","namespace":"default","displayName":"Rule"}],
            "metrics":[{"type":"explicit","name":"ops#M","namespace":"ops","displayName":"M","future":null},
            {"type":"futureMetric","NAMESPACE":"future","DISPLAYNAME":"future","payload":{"namespace":"keep"}},
            {"namespace":"missing","displayName":"missing"}],
            "futureCollection":[{"namespace":"keep","displayName":"keep"}]}}
            """;
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, responseJson),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = async
            ? (await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId)).Value
            : client.GetOntologyModel(s_workspaceId, s_ontologyId).Value;
        model.Description = "Unrelated edit";
        string callerJson = OntologyModelSerializer.Serialize(model);
        if (async)
        {
            await client.UpdateOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        JsonObject expected = (JsonObject)JsonNode.Parse(callerJson)!;
        foreach (string collection in new[] { "entities", "entityRelationships", "rules" })
        {
            foreach (JsonObject item in ((JsonArray)expected["model"]![collection]!).OfType<JsonObject>())
            {
                foreach (string key in item.Select(pair => pair.Key)
                    .Where(key => key.Equals("namespace", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("displayName", StringComparison.OrdinalIgnoreCase)).ToArray())
                {
                    item.Remove(key);
                }
            }
        }
        JsonObject knownMetric = (JsonObject)expected["model"]!["metrics"]![0]!;
        knownMetric.Remove("namespace");
        knownMetric.Remove("displayName");
        Assert.That(transport.Requests[1].Content, Is.EqualTo(expected.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(callerJson));
        Assert.Multiple(() =>
        {
            Assert.That(model.Metrics[0].ToJsonObject().ContainsKey("namespace"), Is.True);
            Assert.That(
                transport.Requests[1].Content,
                Does.Contain(
                    """"type":"futureMetric","NAMESPACE":"future","DISPLAYNAME":"future""""));
            Assert.That(
                transport.Requests[1].Content,
                Does.Contain(""""namespace":"missing","displayName":"missing""""));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Update_Sends_Post_Add_Duplicate_Renames_Unchanged(bool async)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"A"},{"name":"B"}]}}""");
        model.Entities[1].Name = "default#A";
        string json = OntologyModelSerializer.Serialize(model);
        Assert.That(OntologyModelSerializer.Deserialize(json).Entities, Has.Count.EqualTo(2));
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.UpdateOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{}]}}""")]
    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":null}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":null}]}}""")]
    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":42}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":42}]}}""")]
    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"bad%"}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"bad%"}]}}""")]
    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"E"},{"name":"default#E"}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"E"},{"name":"default#E"}]}}""")]
    public async Task Update_Sends_Missing_Malformed_And_Duplicate_Entity_Names_Unchanged(bool async, string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.UpdateOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [TestCase("""{"compatibilityLevel":1700,"model":{"entities":[{"name":"E"}]}}""", typeof(NotSupportedException))]
    [TestCase("""{"model":{"entities":[{"name":"E"}]}}""", typeof(NotSupportedException))]
    [TestCase("""{"compatibilityLevel":null,"model":{}}""", typeof(InvalidOperationException))]
    [TestCase("""{"compatibilityLevel":"future","model":{}}""", typeof(InvalidOperationException))]
    public void Update_Rejects_Incompatible_State_Before_Transport_And_Leaves_Input_Alone(string json, Type exceptionType)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = new MockPipelineTransport();
        OntologyClient client = CreateClient(transport);
        Assert.Throws(exceptionType, () =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));
        Assert.That(transport.Requests, Is.Empty);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Update_Sends_Incomplete_And_Unknown_Content_Without_Client_Validation()
    {
        const string json = """
            {"compatibilityLevel":1000000,"model":{
            "entities":[{"name":"E","properties":[{}],"resourceLinks":[{"type":"FabricItem","item":{}}]}],
            "rules":[{}],"annotations":[{}],"metrics":[{}],
            "relationships":[{"type":"multiColumn","fromColumns":["A"],"toColumns":["B"]}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
    }

    [Test]
    public void Get_Requests_An_Expanded_Definition()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        Response<OntologyModel> response = client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(response.Value, Is.Not.Null);
        Uri requestUri = transport.Requests.Single().Uri;
        string expectedPath =
            $"/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}/{OntologyClient.DefinitionRouteSegment}";
        Assert.Multiple(() =>
        {
            Assert.That(requestUri.Host, Is.EqualTo("example.test"));
            Assert.That(requestUri.AbsolutePath, Is.EqualTo(expectedPath));
            Assert.That(requestUri.Query, Is.EqualTo("?expand=true"));
        });
    }

    [Test]
    public void Definition_Pipelines_Preserve_Explicit_Content_Logging()
    {
        var source = new OntologyClientOptions();
        source.Diagnostics.IsLoggingContentEnabled = true;
        source.Diagnostics.LoggedContentSizeLimit = 1024 * 1024;
        source.Diagnostics.LoggedHeaderNames.Add("x-ontology-test");

        OntologyClientOptions getOptions =
            OntologyClient.CreateDefinitionClientOptions(source, allowRetries: true);
        OntologyClientOptions postOptions =
            OntologyClient.CreateDefinitionClientOptions(source, allowRetries: false);

        Assert.Multiple(() =>
        {
            Assert.That(getOptions.Diagnostics.IsLoggingContentEnabled, Is.True);
            Assert.That(postOptions.Diagnostics.IsLoggingContentEnabled, Is.True);
            Assert.That(
                getOptions.Diagnostics.LoggedContentSizeLimit,
                Is.EqualTo(1024 * 1024));
            Assert.That(
                postOptions.Diagnostics.LoggedContentSizeLimit,
                Is.EqualTo(1024 * 1024));
            Assert.That(getOptions.Diagnostics.LoggedHeaderNames, Does.Contain("x-ontology-test"));
            Assert.That(postOptions.Diagnostics.LoggedHeaderNames, Does.Contain("x-ontology-test"));
        });
    }

    [Test]
    public void Definition_Pipelines_Preserve_Custom_Get_Retry_Policy_Without_Retrying_Posts()
    {
        var source = new OntologyClientOptions();
        var retryPolicy = new Moq.Mock<HttpPipelinePolicy>().Object;
        source.RetryPolicy = retryPolicy;

        OntologyClientOptions getOptions =
            OntologyClient.CreateDefinitionClientOptions(source, allowRetries: true);
        OntologyClientOptions postOptions =
            OntologyClient.CreateDefinitionClientOptions(source, allowRetries: false);

        Assert.Multiple(() =>
        {
            Assert.That(getOptions.RetryPolicy, Is.SameAs(retryPolicy));
            Assert.That(postOptions.RetryPolicy, Is.Null);
            Assert.That(postOptions.Retry.MaxRetries, Is.Zero);
        });
    }

    [Test]
    public async Task Async_Get_Uses_Exactly_Expand_True()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        _ = await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId);

        Assert.That(transport.Requests.Single().Uri.Query, Is.EqualTo("?expand=true"));
    }

    [Test]
    public void Payload_Too_Large_Preserves_Service_Status_And_Message()
    {
        var response = new MockPipelineResponse(
            413,
            """{"error":{"code":"PayloadTooLarge","message":"Definition exceeds the service limit."}}""");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        RequestFailedException? error = Assert.Throws<RequestFailedException>(() =>
            client.UpdateOntologyModel(
                WaitUntil.Completed,
                s_workspaceId,
                s_ontologyId,
                OntologyModelSerializer.Deserialize("""{"model":{}}""")));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(413));
            Assert.That(error.Message, Does.Contain("Definition exceeds the service limit."));
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(transport.Requests, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Get_Uses_Configured_Standard_Retries()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(500, """{"error":"transient"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport, maxRetries: 1);

        Response<OntologyModel> response = client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(response.Value, Is.Not.Null);
        Assert.That(transport.Requests, Has.Count.EqualTo(2));
    }

    [Test]
    public void Get_NonSuccess_Response_Throws_RequestFailedException()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(302, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        _ = Assert.Throws<RequestFailedException>(() =>
            client.GetOntologyModel(s_workspaceId, s_ontologyId));
    }

    [Test]
    public void Update_Posts_Direct_ApplicationJson()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{"tables":[]}}"""),
            new MockPipelineResponse(200, """{"model":{"tables":[]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{"tables":[]}}""");

        _ = client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        CapturedRequest request = transport.Requests[0];
        Assert.Multiple(() =>
        {
            Assert.That(request.Method, Is.EqualTo(RequestMethod.Post));
            Assert.That(request.Header("Content-Type"), Is.EqualTo("application/json"));
            Assert.That(request.Content, Is.EqualTo("""{"model":{"tables":[]}}"""));
            Assert.That(request.Content, Does.Not.Contain("parts"));
            Assert.That(request.Content, Does.Not.Contain("payload"));
            Assert.That(request.Content, Does.Not.Contain(".platform"));
        });
    }

    [Test]
    public void Update_Posts_Typed_Model_Using_Current_Definition_Contract()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);
        var entity = new OntologyEntity
        {
            QualifiedName = new OntologyQualifiedName("default", "Order")
        };
        entity.AddProperty(new OntologyEntityProperty
        {
            QualifiedName = new OntologyQualifiedName("default", "Id"),
            DataType = "int64",
            BackingColumn = new OntologyColumnReference { Table = "Orders", Column = "Id" }
        });
        var model = new OntologyModel();
        model.AddEntity(entity);

        _ = client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        using JsonDocument request = JsonDocument.Parse(transport.Requests[0].Content!);
        JsonElement serializedEntity = request.RootElement
            .GetProperty("model")
            .GetProperty("entities")[0];
        JsonElement serializedProperty = serializedEntity.GetProperty("properties")[0];
        JsonElement backingConfiguration = serializedProperty.GetProperty("backingConfiguration");
        Assert.Multiple(() =>
        {
            Assert.That(serializedEntity.TryGetProperty("namespace", out _), Is.False);
            Assert.That(serializedEntity.TryGetProperty("displayName", out _), Is.False);
            Assert.That(serializedProperty.TryGetProperty("backingColumn", out _), Is.False);
            Assert.That(
                backingConfiguration.GetProperty("type").GetString(),
                Is.EqualTo("default"));
            Assert.That(
                backingConfiguration.GetProperty("valueColumn").GetProperty("column").GetString(),
                Is.EqualTo("Id"));
        });
    }

    [Test]
    public void Expanded_Readback_Refreshes_Model_Before_Second_Update()
    {
        const string firstExpanded = """
            {"id":"33333333-3333-3333-3333-333333333333","model":{"tables":[{"name":"Sensors","lineageTag":"server-lineage","futureTable":true}]}}
            """;
        const string secondExpanded = """
            {"id":"33333333-3333-3333-3333-333333333333","model":{"tables":[{"name":"Readings","lineageTag":"server-lineage","futureTable":true}]}}
            """;
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, firstExpanded),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, secondExpanded));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"model":{"tables":[{"name":"Sensors"}]}}""");

        Operation<OntologyModel> first = client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            model);
        OntologyModel committed = first.Value;
        committed.Tables[0].Name = "Readings";
        Operation<OntologyModel> second = client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            committed);

        string secondBody = transport.Requests[2].Content!;
        Assert.Multiple(() =>
        {
            Assert.That(first.Value, Is.Not.SameAs(model));
            Assert.That(second.Value, Is.Not.SameAs(committed));
            Assert.That(secondBody, Does.Contain("\"id\":\"33333333-3333-3333-3333-333333333333\""));
            Assert.That(secondBody, Does.Contain("\"lineageTag\":\"server-lineage\""));
            Assert.That(secondBody, Does.Contain("\"futureTable\":true"));
            Assert.That(secondBody, Does.Contain("\"name\":\"Readings\""));
            Assert.That(
                OntologyModelSerializer.Serialize(second.Value),
                Does.Contain("\"id\":\"33333333-3333-3333-3333-333333333333\""));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Created_Definition_Response_Completes_Without_Polling(bool async)
    {
        var initialResponse = new MockPipelineResponse(201);
        var expandedResponse = new MockPipelineResponse(
            200,
            """{"compatibilityLevel":1000000,"model":{"namespaces":[{"name":"default","lineageTag":"default"}]}}""");
        var transport = new MockPipelineTransport(initialResponse, expandedResponse);
        OntologyClient client = CreateClient(transport);
        var input = new OntologyModel();
        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, input)
            : client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, input);

        Assert.That(operation.HasCompleted, Is.True);
        Assert.That(operation.HasValue, Is.True);
        Assert.That(operation.GetRawResponse().Status, Is.EqualTo(200));
        Assert.That(operation.Value, Is.Not.SameAs(input));
        Assert.That(operation.Value.Namespaces[0].LineageTag, Is.EqualTo("default"));
        Assert.That(transport.Requests, Has.Count.EqualTo(2));
        Assert.That(transport.Requests[0].Uri.Query, Is.Empty);
        Assert.That(transport.Requests[1].Uri.Query, Is.EqualTo("?expand=true"));
        Assert.That(initialResponse.IsDisposed, Is.True);
        Assert.That(expandedResponse.IsDisposed, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Immediate_Response_Is_Disposed_When_Expanded_Read_Has_No_Response(bool async)
    {
        var initialResponse = new MockPipelineResponse(200);
        var transport = new MockPipelineTransport(initialResponse);
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            _ = Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()));
        }
        else
        {
            _ = Assert.Throws<InvalidOperationException>(() =>
                client.UpdateOntologyModel(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()));
        }

        Assert.That(initialResponse.IsDisposed, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Immediate_Update_Reads_Back_Expanded_Model_Even_When_Only_Started_Is_Requested(bool async)
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{"stored":true}}"""),
            new MockPipelineResponse(200, """{"model":{"expanded":true}}"""));
        OntologyClient client = CreateClient(transport);

        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.UpdateOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"expanded\":true"));
            Assert.That(transport.Requests, Has.Count.EqualTo(2));
            Assert.That(transport.Requests[1].Uri.Query, Is.EqualTo("?expand=true"));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Started_Lro_Does_Not_Read_Result_Or_Expanded_Model_Until_Polled(bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        MockPipelineResponse initialResponse = Accepted(operationUrl);
        var pollResponse = new MockPipelineResponse(200, """{"status":"Succeeded"}""");
        var resultResponse = new MockPipelineResponse(200, """{"model":{"stored":true}}""");
        var expandedResponse = new MockPipelineResponse(200, """{"model":{"expanded":true}}""");
        var transport = new MockPipelineTransport(
            initialResponse,
            pollResponse,
            resultResponse,
            expandedResponse);
        OntologyClient client = CreateClient(transport);

        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.UpdateOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.False);
            Assert.That(operation.HasValue, Is.False);
            Assert.That(operation.GetRawResponse().Status, Is.EqualTo(202));
            Assert.That(transport.Requests, Has.Count.EqualTo(1));
        });

        if (async)
        {
            await operation.UpdateStatusAsync();
        }
        else
        {
            operation.UpdateStatus();
        }

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"expanded\":true"));
            Assert.That(transport.Requests, Has.Count.EqualTo(4));
            Assert.That(initialResponse.IsDisposed, Is.False);
            Assert.That(pollResponse.IsDisposed, Is.False);
            Assert.That(resultResponse.IsDisposed, Is.True);
            Assert.That(expandedResponse.IsDisposed, Is.False);
        });
    }

    [Test]
    public void Expanded_Readback_Uses_Get_Retries_Without_Replaying_Post()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(500, """{"error":"transient"}"""),
            new MockPipelineResponse(200, """{"model":{"expanded":true}}"""));
        OntologyClient client = CreateClient(transport, maxRetries: 1);

        Operation<OntologyModel> operation = client.UpdateOntologyModel(
            WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"expanded\":true"));
            Assert.That(transport.Requests.Count(request => request.Method == RequestMethod.Post), Is.EqualTo(1));
            Assert.That(transport.Requests.Count(request => request.Method == RequestMethod.Get), Is.EqualTo(2));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Accepted_Update_Polls_Only_Standard_Location_To_Final_Model(bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        MockPipelineResponse initialResponse = Accepted(operationUrl);
        var runningResponse = new MockPipelineResponse(200, """{"status":"Running"}""")
            .WithHeader("Retry-After", "0")
            .WithHeader("Location", operationUrl);
        var succeededResponse = new MockPipelineResponse(200, """{"status":"Succeeded"}""");
        var resultResponse = new MockPipelineResponse(
            200,
            """{"compatibilityLevel":1000000,"model":{"entities":[]}}""");
        var expandedResponse = new MockPipelineResponse(
            200,
            """{"compatibilityLevel":1000000,"expanded":true,"model":{"entities":[]}}""");
        var transport = new MockPipelineTransport(
            initialResponse,
            runningResponse,
            succeededResponse,
            resultResponse,
            expandedResponse);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[]}}""");

        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model)
            : client.UpdateOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.Value, Is.Not.SameAs(model));
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"expanded\":true"));
            Assert.That(
                transport.Requests.Skip(1).Take(2).Select(request => request.Uri.AbsoluteUri),
                Is.All.EqualTo(operationUrl));
            Assert.That(transport.Requests[^2].Uri.AbsoluteUri, Is.EqualTo(operationUrl + "/result"));
            Assert.That(transport.Requests.Last().Uri.Query, Is.EqualTo("?expand=true"));
            Assert.That(transport.Requests.Select(request => request.Uri.AbsoluteUri),
                Has.None.Contains("__internal"));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(runningResponse.IsDisposed, Is.True);
            Assert.That(succeededResponse.IsDisposed, Is.True);
            Assert.That(resultResponse.IsDisposed, Is.True);
            Assert.That(expandedResponse.IsDisposed, Is.False);
        });
    }

    [Test]
    public void Accepted_Update_Uses_Result_Location_When_Service_Provides_It()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        const string resultUrl = "https://example.test/v1/operationResults/op-1?sig=opaque";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}""")
                .WithHeader("Location", resultUrl),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        Operation<OntologyModel> operation = client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            model);

        Assert.That(operation.HasCompleted, Is.True);
        Assert.That(transport.Requests[^2].Uri.AbsoluteUri, Is.EqualTo(resultUrl));
        Assert.That(transport.Requests.Last().Uri.Query, Is.EqualTo("?expand=true"));
    }

    [Test]
    public void Accepted_Update_Resolves_Relative_Location_Against_Definition_Request()
    {
        const string relativeOperationUrl = "operations/op-1";
        var definitionUrl = new Uri(
            $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}/" +
            OntologyClient.DefinitionRouteSegment);
        string expectedOperationUrl = new Uri(definitionUrl, relativeOperationUrl).AbsoluteUri;
        var transport = new MockPipelineTransport(
            Accepted(relativeOperationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            OntologyModelSerializer.Deserialize("""{"model":{}}"""));

        Assert.Multiple(() =>
        {
            Assert.That(transport.Requests[1].Uri.AbsoluteUri, Is.EqualTo(expectedOperationUrl));
            Assert.That(transport.Requests[2].Uri.AbsoluteUri, Is.EqualTo(expectedOperationUrl + "/result"));
            Assert.That(transport.Requests[3].Uri.Query, Is.EqualTo("?expand=true"));
        });
    }

    [Test]
    public void Accepted_Update_Appends_Result_Path_Before_Query()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1?api-version=1";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            OntologyModelSerializer.Deserialize("""{"model":{}}"""));

        Assert.That(
            transport.Requests[^2].Uri.AbsoluteUri,
            Is.EqualTo("https://example.test/v1/operations/op-1/result?api-version=1"));
    }

    [Test]
    public void Successful_Update_Does_Not_Invalidate_Original_Child_Objects()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{"tables":[{"name":"Stored"}]}}"""),
            new MockPipelineResponse(200, """{"model":{"tables":[{"name":"Canonical"}]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel submitted = OntologyModelSerializer.Deserialize(
            """{"model":{"tables":[{"name":"Submitted"}]}}""");
        OntologyTable originalTable = submitted.Tables[0];

        Operation<OntologyModel> operation = client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            submitted);
        originalTable.Name = "EditedAfterSubmit";

        Assert.Multiple(() =>
        {
            Assert.That(submitted.Tables[0].Name, Is.EqualTo("EditedAfterSubmit"));
            Assert.That(operation.Value.Tables[0].Name, Is.EqualTo("Canonical"));
        });
    }

    [TestCase(false, "Failed", "errorCode", true)]
    [TestCase(false, "Cancelled", "code", false)]
    [TestCase(true, "Failed", "code", false)]
    [TestCase(true, "Cancelled", "errorCode", true)]
    public async Task Terminal_Lro_Failure_Preserves_Response_And_Service_Details(
        bool async,
        string status,
        string codeProperty,
        bool nestedRequestId)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        const string requestId = "request-123";
        string nestedId = nestedRequestId ? ",\"requestId\":\"" + requestId + "\"" : string.Empty;
        string topLevelId = ",\"requestId\":\""
            + (nestedRequestId ? "top-level-request" : requestId)
            + "\"";
        string body =
            "{\"status\":\"" + status
            + "\",\"error\":{\"" + codeProperty
            + "\":\"InvalidDefinition\",\"message\":\"Definition failed validation.\""
            + nestedId + "}" + topLevelId + "}";
        var response = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(Accepted(operationUrl), response);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");
        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(WaitUntil.Started, s_workspaceId, s_ontologyId, model)
            : client.UpdateOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model);

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await operation.UpdateStatusAsync())
            : Assert.Throws<RequestFailedException>(() => operation.UpdateStatus());

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(200));
            Assert.That(error.ErrorCode, Is.EqualTo("InvalidDefinition"));
            Assert.That(error.Message, Does.Contain("Definition failed validation."));
            Assert.That(error.Message, Does.Contain(requestId));
            Assert.That(error.Data["requestId"], Is.EqualTo(requestId));
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(operation.GetRawResponse(), Is.SameAs(response));
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.HasValue, Is.False);
            Assert.That(response.ContentStream!.Position, Is.EqualTo(0));
            Assert.That(ReadRemainingBody(response), Is.EqualTo(body));
        });

        Response completedResponse = async
            ? await operation.UpdateStatusAsync()
            : operation.UpdateStatus();
        RequestFailedException? cachedError = Assert.Throws<RequestFailedException>(() => _ = operation.Value);

        Assert.Multiple(() =>
        {
            Assert.That(completedResponse, Is.SameAs(response));
            Assert.That(cachedError, Is.SameAs(error));
            Assert.That(transport.Requests, Has.Count.EqualTo(2));
        });
    }

    [TestCase(false, "Failed", false)]
    [TestCase(false, "Cancelled", true)]
    [TestCase(true, "Failed", true)]
    [TestCase(true, "Cancelled", false)]
    public async Task Terminal_Lro_Failure_Without_Code_Preserves_Response(
        bool async,
        string status,
        bool hasError)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        string body = hasError
            ? "{\"status\":\"" + status + "\",\"error\":{\"message\":\"The operation stopped.\"}}"
            : "{\"status\":\"" + status + "\"}";
        var response = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(Accepted(operationUrl), response);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");
        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(WaitUntil.Started, s_workspaceId, s_ontologyId, model)
            : client.UpdateOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model);

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await operation.UpdateStatusAsync())
            : Assert.Throws<RequestFailedException>(() => operation.UpdateStatus());

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(200));
            Assert.That(error.ErrorCode, Is.Null);
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(operation.GetRawResponse(), Is.SameAs(response));
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.HasValue, Is.False);
            Assert.That(response.ContentStream!.Position, Is.EqualTo(0));
            Assert.That(ReadRemainingBody(response), Is.EqualTo(body));
            if (hasError)
            {
                Assert.That(error.Message, Does.Contain("The operation stopped."));
            }
            else
            {
                Assert.That(error.Message, Does.Contain("The ontology definition operation " + status + "."));
            }
        });

        Response completedResponse = async
            ? await operation.UpdateStatusAsync()
            : operation.UpdateStatus();
        RequestFailedException? cachedError = Assert.Throws<RequestFailedException>(() => _ = operation.Value);

        Assert.Multiple(() =>
        {
            Assert.That(completedResponse, Is.SameAs(response));
            Assert.That(cachedError, Is.SameAs(error));
            Assert.That(transport.Requests, Has.Count.EqualTo(2));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Failed_Lro_Result_Response_Remains_Usable(bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        var resultResponse = new MockPipelineResponse(
            500,
            """{"error":{"code":"ResultUnavailable","message":"The result is unavailable."}}""");
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            resultResponse);
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.UpdateOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await operation.UpdateStatusAsync())
            : Assert.Throws<RequestFailedException>(() => operation.UpdateStatus());

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(500));
            Assert.That(error.ErrorCode, Is.EqualTo("ResultUnavailable"));
            Assert.That(error.GetRawResponse(), Is.SameAs(resultResponse));
            Assert.That(resultResponse.IsDisposed, Is.False);
            Assert.That(resultResponse.Content.ToString(), Does.Contain("The result is unavailable."));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Failed_Expanded_Response_Remains_Usable(bool async)
    {
        var initialResponse = new MockPipelineResponse(200);
        var expandedResponse = new MockPipelineResponse(
            500,
            """{"error":{"code":"ExpandedReadFailed","message":"The expanded read failed."}}""");
        var transport = new MockPipelineTransport(initialResponse, expandedResponse);
        OntologyClient client = CreateClient(transport);

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()))
            : Assert.Throws<RequestFailedException>(() =>
                client.UpdateOntologyModel(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(500));
            Assert.That(error.ErrorCode, Is.EqualTo("ExpandedReadFailed"));
            Assert.That(error.GetRawResponse(), Is.SameAs(expandedResponse));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(expandedResponse.IsDisposed, Is.False);
            Assert.That(expandedResponse.Content.ToString(), Does.Contain("The expanded read failed."));
        });
    }

    [TestCase("Location", false)]
    [TestCase("Location", true)]
    [TestCase("x-ms-operation-id", false)]
    [TestCase("x-ms-operation-id", true)]
    [TestCase("Retry-After", false)]
    [TestCase("Retry-After", true)]
    public void Accepted_Update_Requires_Standard_Headers(string omittedHeader, bool async)
    {
        MockPipelineResponse response = new MockPipelineResponse(202);
        if (omittedHeader != "Location")
        {
            response.WithHeader("Location", "https://example.test/v1/operations/op-1");
        }

        if (omittedHeader != "x-ms-operation-id")
        {
            response.WithHeader("x-ms-operation-id", "op-1");
        }

        if (omittedHeader != "Retry-After")
        {
            response.WithHeader("Retry-After", "0");
        }

        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        if (async)
        {
            _ = Assert.ThrowsAsync<RequestFailedException>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Throws<RequestFailedException>(() =>
                client.UpdateOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase("Location", "http://[", false)]
    [TestCase("Location", "http://[", true)]
    [TestCase("Retry-After", "later", false)]
    [TestCase("Retry-After", "later", true)]
    public void Accepted_Update_Disposes_Response_When_Headers_Are_Invalid(
        string header,
        string value,
        bool async)
    {
        MockPipelineResponse response = Accepted("https://example.test/v1/operations/op-1")
            .WithHeader(header, value);
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        var model = new OntologyModel();

        if (async)
        {
            _ = Assert.ThrowsAsync<RequestFailedException>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Throws<RequestFailedException>(() =>
                client.UpdateOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase(400)]
    [TestCase(409)]
    public void Failed_Update_Does_Not_Mutate_Model(int status)
    {
        const string original = """{"unknown":"keep","model":{"tables":[{"name":"Sensors"}]}}""";
        var transport = new MockPipelineTransport(new MockPipelineResponse(status, """{"error":"no"}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);
        _ = Assert.Throws<RequestFailedException>(() =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    [Test]
    public void Transient_Post_Failure_Is_Not_Replayed()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(500, """{"error":"transient"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport, maxRetries: 3);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        _ = Assert.Throws<RequestFailedException>(() =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(transport.Requests, Has.Count.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Malformed_Committed_Response_Does_Not_Mutate_Model(bool async)
    {
        const string original = """{"model":{"tables":[{"name":"Sensors"}]}}""";
        var initialResponse = new MockPipelineResponse(200);
        var expandedResponse = new MockPipelineResponse(200, "not json");
        var transport = new MockPipelineTransport(
            initialResponse,
            expandedResponse);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        if (async)
        {
            _ = Assert.CatchAsync<JsonException>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Catch<JsonException>(() =>
                client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));
        }

        Assert.Multiple(() =>
        {
            Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(expandedResponse.IsDisposed, Is.True);
        });
    }

    [TestCase("not json", false)]
    [TestCase("not json", true)]
    [TestCase("""{"status":"Unexpected"}""", false)]
    [TestCase("""{"status":"Unexpected"}""", true)]
    public void Invalid_Polled_Response_Is_Disposed_Without_Mutating_Model(string body, bool async)
    {
        const string original = """{"model":{"tables":[{"name":"Sensors"}]}}""";
        MockPipelineResponse initialResponse = Accepted("https://example.test/v1/operations/op-1");
        var pollResponse = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(
            initialResponse,
            pollResponse);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        Exception? error = async
            ? Assert.CatchAsync<Exception>(async () =>
                await client.UpdateOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, model))
            : Assert.Catch<Exception>(() =>
                client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.Multiple(() =>
        {
            Assert.That(
                error,
                body == "not json"
                    ? Is.InstanceOf<JsonException>()
                    : Is.TypeOf<RequestFailedException>());
            Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(pollResponse.IsDisposed, Is.True);
        });
    }

    [TestCase("not json", false)]
    [TestCase("not json", true)]
    [TestCase("""{"status":"Unexpected"}""", false)]
    [TestCase("""{"status":"Unexpected"}""", true)]
    public async Task Started_Update_Preserves_Invalid_Poll_Response(string body, bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        MockPipelineResponse initialResponse = Accepted(operationUrl);
        var pollResponse = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(initialResponse, pollResponse);
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.UpdateOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.UpdateOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        if (async)
        {
            _ = Assert.CatchAsync<Exception>(async () => await operation.UpdateStatusAsync());
        }
        else
        {
            _ = Assert.Catch<Exception>(() => operation.UpdateStatus());
        }

        Assert.Multiple(() =>
        {
            Assert.That(operation.GetRawResponse(), Is.SameAs(pollResponse));
            Assert.That(initialResponse.IsDisposed, Is.False);
            Assert.That(pollResponse.IsDisposed, Is.False);
        });
    }

    private static MockPipelineResponse Accepted(string location)
    {
        return new MockPipelineResponse(202)
            .WithHeader("Location", location)
            .WithHeader("x-ms-operation-id", "op-1")
            .WithHeader("Retry-After", "0");
    }

    private static string ReadRemainingBody(Response response)
    {
        using var reader = new StreamReader(response.ContentStream!, leaveOpen: true);
        return reader.ReadToEnd();
    }

    private static MockPipelineTransport SuccessfulImmediateUpdate() =>
        new(
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));

    private static OntologyClient CreateClient(MockPipelineTransport transport, int maxRetries = 0)
    {
        var options = new OntologyClientOptions
        {
            Transport = transport
        };
        options.Retry.MaxRetries = maxRetries;
        options.Retry.Delay = TimeSpan.Zero;
        options.Retry.MaxDelay = TimeSpan.Zero;
        return new OntologyClient(new Uri("https://example.test"), new TestTokenCredential(), options);
    }
}
