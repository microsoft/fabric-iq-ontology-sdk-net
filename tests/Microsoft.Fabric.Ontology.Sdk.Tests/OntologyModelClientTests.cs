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
    public void Definition_Requests_Identify_The_Package_Version()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(
            transport.Requests.Single().Header("User-Agent"),
            Does.Contain("azsdk-net-Microsoft.Fabric.Ontology.Sdk/1.0.0-beta.6"));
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
                    await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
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
                    client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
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
            Assert.That(error.Data.Contains("OntologyModelWriteCommitted"), Is.False);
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
    public async Task Replace_Sends_Post_Add_Duplicate_Renames_Unchanged(bool async)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"A"},{"name":"B"}]}}""");
        model.Entities[1].Name = "A";
        string json = OntologyModelSerializer.Serialize(model);
        Assert.That(OntologyModelSerializer.Deserialize(json).Entities, Has.Count.EqualTo(2));
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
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
    [TestCase(false, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"E"},{"name":"E"}]}}""")]
    [TestCase(true, """{"compatibilityLevel":1000000,"model":{"entities":[{"name":"E"},{"name":"E"}]}}""")]
    public async Task Replace_Sends_Missing_Malformed_And_Duplicate_Entity_Names_Unchanged(bool async, string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [TestCase("""{"compatibilityLevel":1700,"model":{"entities":[{"name":"E"}]}}""", false)]
    [TestCase("""{"compatibilityLevel":1700,"model":{"entities":[{"name":"E"}]}}""", true)]
    [TestCase("""{"model":{"entities":[{"name":"E"}]}}""", false)]
    [TestCase("""{"model":{"entities":[{"name":"E"}]}}""", true)]
    [TestCase("""{"compatibilityLevel":null,"model":{}}""", false)]
    [TestCase("""{"compatibilityLevel":null,"model":{}}""", true)]
    [TestCase("""{"compatibilityLevel":"future","model":{}}""", false)]
    [TestCase("""{"compatibilityLevel":"future","model":{}}""", true)]
    public async Task Replace_Preserves_Unknown_Compatibility_Metadata(
        string json,
        bool async)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Replace_Sends_Incomplete_And_Unknown_Content_Without_Client_Validation()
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
        client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Replace_Omits_ReadOnly_Name_Projections_Without_Mutating_Model(bool async)
    {
        const string json = """
            {"model":{"namespaces":[{"name":"Ops"}],
            "entities":[{"name":"Ops#E","namespace":"Ops","displayName":"E"}],
            "entityRelationships":[{"name":"R","namespace":"default","displayName":"R"}],
            "rules":[{"name":"Ops#Q","namespace":"Ops","displayName":"Q"}],
            "metrics":[{"name":"M","namespace":"default","displayName":"M"}]}}
            """;
        const string expected = """
            {"model":{"namespaces":[{"name":"Ops"}],
            "entities":[{"name":"Ops#E"}],"entityRelationships":[{"name":"R"}],
            "rules":[{"name":"Ops#Q"}],"metrics":[{"name":"M"}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);
        if (async)
        {
            await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        Assert.That(transport.Requests[0].Content, Is.EqualTo(JsonNode.Parse(expected)!.ToJsonString()));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
    }

    [Test]
    public void Get_Requests_An_Expanded_Model()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        Response<OntologyModel> response = client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(response.Value, Is.Not.Null);
        Uri requestUri = transport.Requests.Single().Uri;
        string expectedPath =
            $"/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}/{OntologyClient.ModelRouteSegment}";
        Assert.Multiple(() =>
        {
            Assert.That(requestUri.Host, Is.EqualTo("example.test"));
            Assert.That(requestUri.AbsolutePath, Is.EqualTo(expectedPath));
            Assert.That(requestUri.Query, Is.EqualTo("?form=Expanded"));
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
    public async Task Async_Get_Uses_Expanded_Form()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        _ = await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId);

        Assert.That(transport.Requests.Single().Uri.Query, Is.EqualTo("?form=Expanded"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Existing_Default_CancellationToken_Call_Remains_Unambiguous(bool async)
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            _ = await client.GetOntologyModelAsync(s_workspaceId, s_ontologyId, default);
        }
        else
        {
            _ = client.GetOntologyModel(s_workspaceId, s_ontologyId, default);
        }

        Assert.That(transport.Requests.Single().Uri.Query, Is.EqualTo("?form=Expanded"));
    }

    [Test]
    public void Public_Model_Api_Does_Not_Expose_Form_Selection()
    {
        Assert.That(typeof(OntologyClient).Assembly.GetType(
            "Microsoft.Fabric.Ontology.Sdk.Models.OntologyModelForm"), Is.Null);
        foreach (string method in new[] { "GetOntologyModel", "GetOntologyModelAsync" })
        {
            var overloads = typeof(OntologyClient).GetMethods().Where(m => m.Name == method).ToArray();
            Assert.That(overloads, Has.Length.EqualTo(1));
            Assert.That(overloads[0].GetParameters().Select(p => p.ParameterType),
                Is.EqualTo(new[] { typeof(Guid), typeof(Guid), typeof(CancellationToken) }));
        }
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
            client.ReplaceOntologyModel(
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
    public void Replace_Posts_Direct_ApplicationJson()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{"tables":[]}}"""),
            new MockPipelineResponse(200, """{"model":{"tables":[]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{"tables":[]}}""");

        _ = client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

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
    public void Replace_Posts_Typed_Model_Using_Current_Definition_Contract()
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

        _ = client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        using JsonDocument request = JsonDocument.Parse(transport.Requests[0].Content!);
        JsonElement serializedEntity = request.RootElement
            .GetProperty("model")
            .GetProperty("entities")[0];
        JsonElement serializedProperty = serializedEntity.GetProperty("properties")[0];
        JsonElement backingConfiguration = serializedProperty.GetProperty("backingConfiguration");
        Assert.Multiple(() =>
        {
            Assert.That(serializedEntity.TryGetProperty("lineageTag", out _), Is.False);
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

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public async Task Replace_Sends_Only_Authored_Entity_Lineage(bool async, bool explicitLineage)
    {
        var entity = new OntologyEntity { Name = "Machine" };
        if (explicitLineage)
        {
            entity.LineageTag = "caller-lineage";
        }
        var model = new OntologyModel();
        model.AddEntity(entity);
        string expected = explicitLineage
            ? """{"model":{"entities":[{"name":"Machine","lineageTag":"caller-lineage"}]}}"""
            : """{"model":{"entities":[{"name":"Machine"}]}}""";
        var transport = SuccessfulImmediateUpdate();
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }
        else
        {
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        }

        Assert.Multiple(() =>
        {
            Assert.That(transport.Requests.Single().Content, Is.EqualTo(expected));
            Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(expected));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Committed_Result_Preserves_Server_Metadata_For_Second_Update(bool async)
    {
        const string firstExpanded = """
            {"name":"SensorsOntology","compatibilityLevel":1000000,"model":{
            "tables":[{"name":"Sensors","lineageTag":"server-lineage","futureTable":true}],
            "entities":[{"name":"Sensor","backingTable":"Sensors","lineageTag":"server-entity-lineage","futureEntity":true}]}}
            """;
        const string secondExpanded = """
            {"name":"SensorsOntology","compatibilityLevel":1000000,"model":{
            "tables":[{"name":"Readings","lineageTag":"server-lineage","futureTable":true}],
            "entities":[{"name":"Reading","backingTable":"Readings","lineageTag":"server-entity-lineage","futureEntity":true}]}}
            """;
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, firstExpanded),
            new MockPipelineResponse(200, secondExpanded));
        OntologyClient client = CreateClient(transport);
        var model = new OntologyModel
        {
            Entities = { new OntologyEntity { Name = "Sensor" } }
        };

        Operation<OntologyModel> first = async
            ? await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, model)
            : client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);
        OntologyModel committed = first.Value;
        committed.Tables[0].Name = "Readings";
        committed.Entities[0].Name = "Reading";
        committed.Entities[0].BackingTable = "Readings";
        Operation<OntologyModel> second = async
            ? await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, committed)
            : client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, committed);

        string secondBody = transport.Requests[1].Content!;
        Assert.Multiple(() =>
        {
            Assert.That(transport.Requests.Select(request => request.Method),
                Is.EqualTo(new[] { RequestMethod.Post, RequestMethod.Post }));
            Assert.That(first.Value, Is.Not.SameAs(model));
            Assert.That(second.Value, Is.Not.SameAs(committed));
            Assert.That(transport.Requests[0].Content,
                Is.EqualTo("""{"model":{"entities":[{"name":"Sensor"}]}}"""));
            Assert.That(secondBody, Does.Contain("\"name\":\"SensorsOntology\""));
            Assert.That(secondBody, Does.Contain("\"lineageTag\":\"server-lineage\""));
            Assert.That(secondBody, Does.Contain("\"lineageTag\":\"server-entity-lineage\""));
            Assert.That(secondBody, Does.Contain("\"futureEntity\":true"));
            Assert.That(secondBody, Does.Contain("\"futureTable\":true"));
            Assert.That(secondBody, Does.Contain("\"name\":\"Readings\""));
            Assert.That(secondBody, Does.Contain("\"name\":\"Reading\""));
            Assert.That(second.Value.Entities[0].LineageTag, Is.EqualTo("server-entity-lineage"));
            Assert.That(
                OntologyModelSerializer.Serialize(second.Value),
                Does.Contain("\"name\":\"SensorsOntology\""));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Immediate_Model_Response_Returns_Committed_Expanded_Model_Without_Get(bool async)
    {
        var response = new MockPipelineResponse(
            200,
            """{"compatibilityLevel":1000000,"model":{"namespaces":[{"name":"default","lineageTag":"default"}]}}""");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        var input = new OntologyModel();
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(WaitUntil.Completed, s_workspaceId, s_ontologyId, input)
            : client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, input);

        Assert.That(operation.HasCompleted, Is.True);
        Assert.That(operation.HasValue, Is.True);
        Assert.That(operation.GetRawResponse().Status, Is.EqualTo(200));
        Assert.That(operation.Value, Is.Not.SameAs(input));
        Assert.That(operation.Value.Namespaces[0].LineageTag, Is.EqualTo("default"));
        Assert.That(transport.Requests, Has.Count.EqualTo(1));
        Assert.That(transport.Requests[0].Uri.AbsolutePath, Does.EndWith("/model"));
        Assert.That(operation.GetRawResponse(), Is.SameAs(response));
        Assert.That(response.IsDisposed, Is.False);

        Response completedResponse = async
            ? await operation.UpdateStatusAsync()
            : operation.UpdateStatus();
        Assert.That(completedResponse, Is.SameAs(response));
        Assert.That(transport.Requests, Has.Count.EqualTo(1));
    }

    [TestCase(false, WaitUntil.Completed)]
    [TestCase(true, WaitUntil.Completed)]
    [TestCase(false, WaitUntil.Started)]
    [TestCase(true, WaitUntil.Started)]
    public void Malformed_Operation_Result_Is_Disposed(bool async, WaitUntil waitUntil)
    {
        var response = new MockPipelineResponse(200, "not json");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        JsonException? error = async
            ? Assert.CatchAsync<JsonException>(async () => await client.ReplaceOntologyModelAsync(
                waitUntil, s_workspaceId, s_ontologyId, new OntologyModel()))
            : Assert.Catch<JsonException>(() => client.ReplaceOntologyModel(
                waitUntil, s_workspaceId, s_ontologyId, new OntologyModel()));

        Assert.That(response.IsDisposed, Is.True);
        Assert.That(error!.Data["OntologyModelWriteCommitted"], Is.True);
        Assert.That(error.Message, Does.Contain("write succeeded"));
        Assert.That(error.InnerException, Is.InstanceOf<JsonException>());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Immediate_Replace_Returns_Committed_Version_Even_When_Only_Started_Is_Requested(bool async)
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"name":"ServerName","model":{"expanded":true}}"""),
            new MockPipelineResponse(200, """{"name":"ConcurrentWriter","model":{}}"""));
        OntologyClient client = CreateClient(transport);

        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"expanded\":true"));
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Not.Contain("ConcurrentWriter"));
            Assert.That(operation.Value.Name, Is.EqualTo("ServerName"));
            Assert.That(transport.Requests, Has.Count.EqualTo(1));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Started_Lro_Does_Not_Read_Result_Until_Polled(bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        MockPipelineResponse initialResponse = Accepted(operationUrl);
        var pollResponse = new MockPipelineResponse(200, """{"status":"Succeeded"}""");
        var resultResponse = new MockPipelineResponse(200, """{"model":{"expanded":true}}""");
        var transport = new MockPipelineTransport(
            initialResponse,
            pollResponse,
            resultResponse);
        OntologyClient client = CreateClient(transport);

        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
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
            Assert.That(transport.Requests, Has.Count.EqualTo(3));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(pollResponse.IsDisposed, Is.True);
            Assert.That(resultResponse.IsDisposed, Is.False);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Accepted_Replace_Polls_Only_Standard_Location_To_Final_Model(bool async)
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
        var transport = new MockPipelineTransport(
            initialResponse,
            runningResponse,
            succeededResponse,
            resultResponse);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[]}}""");

        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model)
            : client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.Value, Is.Not.SameAs(model));
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"entities\":[]"));
            Assert.That(
                transport.Requests.Skip(1).Take(2).Select(request => request.Uri.AbsoluteUri),
                Is.All.EqualTo(operationUrl));
            Assert.That(transport.Requests.Last().Uri.AbsoluteUri, Is.EqualTo(OperationResultUrl));
            Assert.That(transport.Requests.Select(request => request.Uri.AbsoluteUri),
                Has.None.Contains("__internal"));
            Assert.That(initialResponse.IsDisposed, Is.True);
            Assert.That(runningResponse.IsDisposed, Is.True);
            Assert.That(succeededResponse.IsDisposed, Is.True);
            Assert.That(resultResponse.IsDisposed, Is.False);
        });
    }

    [Test]
    public void Accepted_Replace_Falls_Back_To_Standard_Result_When_Terminal_Location_Repeats_Poll_Url()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}""")
                .WithHeader("Location", operationUrl),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        Operation<OntologyModel> operation = client.ReplaceOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            model);

        Assert.That(operation.HasCompleted, Is.True);
        Assert.That(transport.Requests.Last().Uri.AbsoluteUri, Is.EqualTo(OperationResultUrl));
    }

    [Test]
    public void Accepted_Replace_Resolves_Relative_Location_Against_Model_Request()
    {
        const string relativeOperationUrl = "operations/op-1";
        var modelUrl = new Uri(
            $"https://example.test/v1/workspaces/{s_workspaceId}/ontologies/{s_ontologyId}/" +
            OntologyClient.ModelRouteSegment);
        string expectedOperationUrl = new Uri(modelUrl, relativeOperationUrl).AbsoluteUri;
        var transport = new MockPipelineTransport(
            Accepted(relativeOperationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.ReplaceOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            OntologyModelSerializer.Deserialize("""{"model":{}}"""));

        Assert.Multiple(() =>
        {
            Assert.That(transport.Requests[1].Uri.AbsoluteUri, Is.EqualTo(expectedOperationUrl));
            Assert.That(transport.Requests[2].Uri.AbsoluteUri, Is.EqualTo(expectedOperationUrl + "/result"));
        });
    }

    [TestCase(false, "https://example.test/v1/operations/relocated/result?ticket=abc", "https://example.test/v1/operations/relocated/result?ticket=abc")]
    [TestCase(true, "https://example.test/v1/operations/relocated/result?ticket=abc", "https://example.test/v1/operations/relocated/result?ticket=abc")]
    [TestCase(false, "op-1/result?ticket=abc", "https://example.test/v1/operations/op-1/result?ticket=abc")]
    [TestCase(true, "op-1/result?ticket=abc", "https://example.test/v1/operations/op-1/result?ticket=abc")]
    [TestCase(false, null, "https://example.test/v1/operations/op-1/result?api-version=1")]
    [TestCase(true, null, "https://example.test/v1/operations/op-1/result?api-version=1")]
    public async Task Accepted_Replace_Uses_Terminal_Result_Location_Or_Standard_Fallback(
        bool async, string? location, string expectedResultUrl)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1?api-version=1";
        var succeeded = new MockPipelineResponse(200, """{"status":"Succeeded"}""");
        if (location is not null)
        {
            succeeded.WithHeader("Location", location);
        }
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            succeeded,
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        if (async)
        {
            await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
        }
        else
        {
            client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());
        }

        Assert.That(
            transport.Requests.Last().Uri.AbsoluteUri,
            Is.EqualTo(expectedResultUrl));
        Assert.That(transport.Requests, Has.Count.EqualTo(3));
    }

    [Test]
    public void Successful_Replace_Does_Not_Invalidate_Original_Child_Objects()
    {
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, """{"model":{"tables":[{"name":"Expanded"}]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel submitted = OntologyModelSerializer.Deserialize(
            """{"model":{"tables":[{"name":"Submitted"}]}}""");
        OntologyTable originalTable = submitted.Tables[0];

        Operation<OntologyModel> operation = client.ReplaceOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            submitted);
        originalTable.Name = "EditedAfterSubmit";

        Assert.Multiple(() =>
        {
            Assert.That(submitted.Tables[0].Name, Is.EqualTo("EditedAfterSubmit"));
            Assert.That(operation.Value.Tables[0].Name, Is.EqualTo("Expanded"));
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
            + "\":\"InvalidOntologyModel\",\"message\":\"Model failed validation.\""
            + nestedId + "}" + topLevelId + "}";
        var response = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(Accepted(operationUrl), response);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(WaitUntil.Started, s_workspaceId, s_ontologyId, model)
            : client.ReplaceOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model);

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await operation.UpdateStatusAsync())
            : Assert.Throws<RequestFailedException>(() => operation.UpdateStatus());

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(200));
            Assert.That(error.ErrorCode, Is.EqualTo("InvalidOntologyModel"));
            Assert.That(error.Message, Does.Contain("Model failed validation."));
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
            ? await client.ReplaceOntologyModelAsync(WaitUntil.Started, s_workspaceId, s_ontologyId, model)
            : client.ReplaceOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model);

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
                Assert.That(error.Message, Does.Contain("The ontology model operation " + status + "."));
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
    public async Task Failed_Operation_Result_Preserves_Details_And_Can_Be_Retried_Without_Polling(bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        var resultResponse = new MockPipelineResponse(
            500,
            """{"errorCode":"ResultUnavailable","message":"Result storage is unavailable.","requestId":"result-123","moreDetails":[{"message":"Retry the result."}]}""");
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            resultResponse,
            new MockPipelineResponse(200, """{"name":"ServerName","model":{"expanded":true}}"""));
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await operation.UpdateStatusAsync())
            : Assert.Throws<RequestFailedException>(() => operation.UpdateStatus());

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.EqualTo(500));
            Assert.That(error.ErrorCode, Is.EqualTo("ResultUnavailable"));
            Assert.That(error.Message, Does.Contain("write succeeded"));
            Assert.That(error.Message, Does.Contain("Result storage is unavailable."));
            Assert.That(error.Data["OntologyModelWriteCommitted"], Is.True);
            Assert.That(error.Data["requestId"], Is.EqualTo("result-123"));
            Assert.That(error.GetRawResponse(), Is.SameAs(resultResponse));
            Assert.That(resultResponse.IsDisposed, Is.False);
            Assert.That(resultResponse.Content.ToString(), Does.Contain("Retry the result."));
            Assert.That(operation.HasCompleted, Is.False);
            Assert.That(operation.HasValue, Is.False);
            Assert.Throws<InvalidOperationException>(() => _ = operation.Value);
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
            Assert.That(operation.Value.Name, Is.EqualTo("ServerName"));
            Assert.That(transport.Requests.Count(r => r.Method == RequestMethod.Post), Is.EqualTo(1));
            Assert.That(transport.Requests.Skip(2).Select(r => r.Uri.AbsoluteUri),
                Is.All.EqualTo(OperationResultUrl));
            Assert.That(resultResponse.IsDisposed, Is.True);
        });
    }

    [TestCase(204, false)]
    [TestCase(204, true)]
    [TestCase(206, false)]
    [TestCase(206, true)]
    public void Unexpected_Operation_Result_Status_Explains_Expected_Status(int status, bool async)
    {
        var response = new MockPipelineResponse(status);
        var transport = new MockPipelineTransport(
            Accepted("https://example.test/v1/operations/op-1"),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            response);
        OntologyClient client = CreateClient(transport);

        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()))
            : Assert.Throws<RequestFailedException>(() => client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Message, Does.Contain(
                $"The committed ontology model result returned unexpected status {status}; expected 200."));
            Assert.That(error.Message, Does.Contain("Do not repeat the write."));
            Assert.That(error.Status, Is.EqualTo(status));
            Assert.That(error.ErrorCode, Is.Null);
            Assert.That(error.Data["OntologyModelWriteCommitted"], Is.True);
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(response.IsDisposed, Is.False);
            Assert.That(transport.Requests, Has.Count.EqualTo(3));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Operation_Result_Retries_Get_Not_Post(bool async)
    {
        var transport = new MockPipelineTransport(
            Accepted("https://example.test/v1/operations/op-1"),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(500, """{"errorCode":"TemporaryFailure","message":"Retry read."}"""),
            new MockPipelineResponse(200, """{"name":"ServerName","model":{}}"""));
        OntologyClient client = CreateClient(transport, maxRetries: 1);

        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel());

        Assert.Multiple(() =>
        {
            Assert.That(operation.Value.Name, Is.EqualTo("ServerName"));
            Assert.That(transport.Requests.Count(r => r.Method == RequestMethod.Post), Is.EqualTo(1));
            Assert.That(transport.Requests.TakeLast(2).Select(r => r.Uri.AbsoluteUri),
                Is.All.EqualTo(OperationResultUrl));
        });
    }

    [TestCase(false, WaitUntil.Started)]
    [TestCase(true, WaitUntil.Started)]
    [TestCase(false, WaitUntil.Completed)]
    [TestCase(true, WaitUntil.Completed)]
    public void Expansion_Disabled_Fails_The_Write_Without_A_Committed_Result(bool async, WaitUntil waitUntil)
    {
        var failure = new MockPipelineResponse(400, """{"errorCode":"ExpandNotSupported","message":"Expansion is disabled."}""");
        var transport = new MockPipelineTransport(failure);
        OntologyClient client = CreateClient(transport);
        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await client.ReplaceOntologyModelAsync(
                waitUntil, s_workspaceId, s_ontologyId, new OntologyModel()))
            : Assert.Throws<RequestFailedException>(() => client.ReplaceOntologyModel(
                waitUntil, s_workspaceId, s_ontologyId, new OntologyModel()));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Data.Contains("OntologyModelWriteCommitted"), Is.False);
            Assert.That(error.ErrorCode, Is.EqualTo("ExpandNotSupported"));
            Assert.That(error.GetRawResponse(), Is.SameAs(failure));
            Assert.That(failure.IsDisposed, Is.False);
            Assert.That(transport.Requests.Select(r => r.Method),
                Is.EqualTo(new[] { RequestMethod.Post }));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Cancellation_After_Lro_Success_Can_Resume_Operation_Result(bool async)
    {
        using var cancellation = new CancellationTokenSource();
        var transport = new MockPipelineTransport(
            Accepted("https://example.test/v1/operations/op-1"),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"name":"ServerName","model":{}}"""))
        {
            OnRequest = message =>
            {
                if (message.Request.Uri.ToUri().AbsolutePath.EndsWith("/result", StringComparison.Ordinal))
                {
                    cancellation.Cancel();
                    message.CancellationToken.ThrowIfCancellationRequested();
                }
            }
        };
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        OperationCanceledException? error = async
            ? Assert.CatchAsync<OperationCanceledException>(async () => await operation.UpdateStatusAsync(cancellation.Token))
            : Assert.Catch<OperationCanceledException>(() => operation.UpdateStatus(cancellation.Token));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Data["OntologyModelWriteCommitted"], Is.True);
            Assert.That(error.Message, Does.Contain("write succeeded"));
            Assert.That(error.CancellationToken, Is.EqualTo(cancellation.Token));
            Assert.That(operation.HasCompleted, Is.False);
            Assert.That(operation.HasValue, Is.False);
        });

        transport.OnRequest = null;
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
            Assert.That(operation.Value.Name, Is.EqualTo("ServerName"));
            Assert.That(transport.Requests.Count(r => r.Method == RequestMethod.Post), Is.EqualTo(1));
            Assert.That(transport.Requests.Count(r => r.Uri.AbsoluteUri == "https://example.test/v1/operations/op-1"), Is.EqualTo(1));
            Assert.That(transport.Requests.Last().Uri.AbsoluteUri, Is.EqualTo(OperationResultUrl));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Cancellation_After_Immediate_Response_Does_Not_Discard_The_Committed_Result(bool async)
    {
        using var cancellation = new CancellationTokenSource();
        var initial = new MockPipelineResponse(200, """{"name":"Committed","model":{}}""");
        var transport = new MockPipelineTransport(initial)
        {
            OnRequest = message =>
            {
                if (message.Request.Method == RequestMethod.Post)
                {
                    cancellation.Cancel();
                }
            }
        };
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel(), cancellation.Token)
            : client.ReplaceOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel(), cancellation.Token);

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.Value.Name, Is.EqualTo("Committed"));
            Assert.That(initial.IsDisposed, Is.False);
            Assert.That(transport.Requests, Has.Count.EqualTo(1));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Result_Transport_Failure_Reports_Commit_And_Disposes_Unreturned_Response(bool async)
    {
        var initial = Accepted("https://example.test/v1/operations/op-1");
        var succeeded = new MockPipelineResponse(200, """{"status":"Succeeded"}""");
        var cause = new RequestFailedException(0, "Connection failed.", "TransportFailure", null);
        var transport = new MockPipelineTransport(initial, succeeded)
        {
            OnRequest = message =>
            {
                if (message.Request.Uri.ToUri().AbsolutePath.EndsWith("/result", StringComparison.Ordinal))
                {
                    throw cause;
                }
            }
        };
        OntologyClient client = CreateClient(transport);
        RequestFailedException? error = async
            ? Assert.ThrowsAsync<RequestFailedException>(async () => await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()))
            : Assert.Throws<RequestFailedException>(() => client.ReplaceOntologyModel(
                WaitUntil.Completed, s_workspaceId, s_ontologyId, new OntologyModel()));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Status, Is.Zero);
            Assert.That(error.ErrorCode, Is.EqualTo("TransportFailure"));
            Assert.That(error.InnerException, Is.SameAs(cause));
            Assert.That(error.Data["OntologyModelWriteCommitted"], Is.True);
            Assert.That(error.Message, Does.Contain("write succeeded"));
            Assert.That(initial.IsDisposed, Is.True);
            Assert.That(succeeded.IsDisposed, Is.True);
            Assert.That(transport.Requests.Count(r => r.Method == RequestMethod.Post), Is.EqualTo(1));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Malformed_Lro_Result_Can_Be_Retried_Without_Repeating_The_Write(bool async)
    {
        var malformed = new MockPipelineResponse(200, "not json");
        var expanded = new MockPipelineResponse(200, """{"name":"ServerName","model":{}}""");
        var transport = new MockPipelineTransport(
            Accepted("https://example.test/v1/operations/op-1"),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            malformed,
            expanded);
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel());

        JsonException? error = async
            ? Assert.CatchAsync<JsonException>(async () => await operation.UpdateStatusAsync())
            : Assert.Catch<JsonException>(() => operation.UpdateStatus());
        Assert.Multiple(() =>
        {
            Assert.That(error!.Data["OntologyModelWriteCommitted"], Is.True);
            Assert.That(operation.HasCompleted, Is.False);
            Assert.That(operation.HasValue, Is.False);
            Assert.That(operation.GetRawResponse(), Is.SameAs(malformed));
            Assert.That(malformed.IsDisposed, Is.False);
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
            Assert.That(operation.GetRawResponse(), Is.SameAs(expanded));
            Assert.That(operation.Value.Name, Is.EqualTo("ServerName"));
            Assert.That(malformed.IsDisposed, Is.True);
            Assert.That(transport.Requests.Count(r => r.Method == RequestMethod.Post), Is.EqualTo(1));
            Assert.That(transport.Requests.Skip(2).Select(r => r.Uri.AbsoluteUri),
                Is.All.EqualTo(OperationResultUrl));
        });
    }

    [TestCase("Location", false)]
    [TestCase("Location", true)]
    [TestCase("x-ms-operation-id", false)]
    [TestCase("x-ms-operation-id", true)]
    [TestCase("Retry-After", false)]
    [TestCase("Retry-After", true)]
    public void Accepted_Replace_Requires_Standard_Headers(string omittedHeader, bool async)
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
                await client.ReplaceOntologyModelAsync(
                    WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Throws<RequestFailedException>(() =>
                client.ReplaceOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase("Location", "http://[", false)]
    [TestCase("Location", "http://[", true)]
    [TestCase("Retry-After", "later", false)]
    [TestCase("Retry-After", "later", true)]
    public void Accepted_Replace_Disposes_Response_When_Headers_Are_Invalid(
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
                await client.ReplaceOntologyModelAsync(
                    WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Throws<RequestFailedException>(() =>
                client.ReplaceOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model));
        }

        Assert.That(response.IsDisposed, Is.True);
    }

    [TestCase(400)]
    [TestCase(409)]
    public void Failed_Replace_Does_Not_Mutate_Model(int status)
    {
        const string original = """{"unknown":"keep","model":{"tables":[{"name":"Sensors"}]}}""";
        var transport = new MockPipelineTransport(new MockPipelineResponse(status, """{"error":"no"}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);
        _ = Assert.Throws<RequestFailedException>(() =>
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    [Test]
    public void Validation_Error_Preserves_The_Stable_Code_And_Issue_Details()
    {
        const string body = """
            {"errorCode":"InvalidOntologyModel","message":"The model is invalid.","moreDetails":[
            {"errorCode":"InvalidOntologyModel","message":"A name is required.","parameters":[
            {"name":"jsonPath","value":"$.model.entities[0].name"}]}],"isRetriable":false,"requestId":"request-123"}
            """;
        var response = new MockPipelineResponse(400, body).WithHeader("Content-Type", "application/json");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);

        RequestFailedException? error = Assert.Throws<RequestFailedException>(() =>
            client.ReplaceOntologyModel(
                WaitUntil.Completed,
                s_workspaceId,
                s_ontologyId,
                new OntologyModel()));

        Assert.Multiple(() =>
        {
            Assert.That(error!.ErrorCode, Is.EqualTo("InvalidOntologyModel"));
            Assert.That(error.Message, Does.Contain("The model is invalid."));
            Assert.That(error.GetRawResponse(), Is.SameAs(response));
            Assert.That(response.Content.ToString(), Does.Contain("$.model.entities[0].name"));
        });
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
            client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(transport.Requests, Has.Count.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Malformed_Operation_Result_Does_Not_Mutate_Model(bool async)
    {
        const string original = """{"model":{"tables":[{"name":"Sensors"}]}}""";
        var response = new MockPipelineResponse(200, "not json");
        var transport = new MockPipelineTransport(response);
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        if (async)
        {
            _ = Assert.CatchAsync<JsonException>(async () =>
                await client.ReplaceOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, model));
        }
        else
        {
            _ = Assert.Catch<JsonException>(() =>
                client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));
        }

        Assert.Multiple(() =>
        {
            Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
            Assert.That(response.IsDisposed, Is.True);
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
                await client.ReplaceOntologyModelAsync(
                    WaitUntil.Completed, s_workspaceId, s_ontologyId, model))
            : Assert.Catch<Exception>(() =>
                client.ReplaceOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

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
    public async Task Started_Replace_Preserves_Invalid_Poll_Response(string body, bool async)
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        MockPipelineResponse initialResponse = Accepted(operationUrl);
        var pollResponse = new MockPipelineResponse(200, body);
        var transport = new MockPipelineTransport(initialResponse, pollResponse);
        OntologyClient client = CreateClient(transport);
        Operation<OntologyModel> operation = async
            ? await client.ReplaceOntologyModelAsync(
                WaitUntil.Started, s_workspaceId, s_ontologyId, new OntologyModel())
            : client.ReplaceOntologyModel(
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
            Assert.That(initialResponse.IsDisposed, Is.True);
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
        new(new MockPipelineResponse(200, """{"name":"ServerName","model":{}}"""));

    private static string OperationResultUrl =>
        "https://example.test/v1/operations/op-1/result";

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
