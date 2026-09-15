// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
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
    public void Get_Uses_Exact_Canonical_Route_Without_Query()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        Response<OntologyModel> response = client.GetOntologyModel(s_workspaceId, s_ontologyId);

        Assert.That(response.Value, Is.Not.Null);
        Assert.That(
            transport.Requests.Single().Uri.AbsoluteUri,
            Is.EqualTo(
                "https://example.test/v1/workspaces/11111111-1111-1111-1111-111111111111/ontologies/" +
                "22222222-2222-2222-2222-222222222222/__private/definition"));
    }

    [Test]
    public void Definition_Pipelines_Preserve_Explicit_Content_Logging()
    {
        var source = new OntologyClientOptions();
        source.Diagnostics.IsLoggingContentEnabled = true;
        source.Diagnostics.LoggedContentSizeLimit = 1024 * 1024;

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
    public async Task Get_With_Expand_Uses_Exactly_Expand_True()
    {
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        _ = await client.GetOntologyModelAsync(
            s_workspaceId,
            s_ontologyId,
            new GetOntologyModelOptions { Expand = true });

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
            new MockPipelineResponse(200, """{"model":{"tables":[]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{"tables":[]}}""");

        _ = client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model);

        CapturedRequest request = transport.Requests.Single();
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

        using JsonDocument request = JsonDocument.Parse(transport.Requests.Single().Content!);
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
    public void Canonical_Response_Refreshes_Model_Before_Second_Update()
    {
        const string firstCanonical = """
            {"id":"33333333-3333-3333-3333-333333333333","model":{"tables":[{"name":"Sensors","lineageTag":"server-lineage","futureTable":true}]}}
            """;
        const string secondCanonical = """
            {"id":"33333333-3333-3333-3333-333333333333","model":{"tables":[{"name":"Readings","lineageTag":"server-lineage","futureTable":true}]}}
            """;
        var transport = new MockPipelineTransport(
            new MockPipelineResponse(200, firstCanonical),
            new MockPipelineResponse(200, secondCanonical));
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

        string secondBody = transport.Requests[1].Content!;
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

    [Test]
    public async Task Accepted_Update_Polls_Only_Standard_Location_To_Final_Model()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Running"}""")
                .WithHeader("Retry-After", "0")
                .WithHeader("Location", operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}""")
                .WithHeader("Location", operationUrl),
            new MockPipelineResponse(
                200,
                """{"compatibilityLevel":1000000,"committed":true,"model":{"entities":[]}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"compatibilityLevel":1000000,"model":{"entities":[]}}""");

        Operation<OntologyModel> operation = await client.UpdateOntologyModelAsync(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            model);

        Assert.Multiple(() =>
        {
            Assert.That(operation.HasCompleted, Is.True);
            Assert.That(operation.Value, Is.Not.SameAs(model));
            Assert.That(OntologyModelSerializer.Serialize(operation.Value), Does.Contain("\"committed\":true"));
            Assert.That(
                transport.Requests.Skip(1).Take(2).Select(request => request.Uri.AbsoluteUri),
                Is.All.EqualTo(operationUrl));
            Assert.That(transport.Requests.Last().Uri.AbsoluteUri, Is.EqualTo(operationUrl + "/result"));
            Assert.That(transport.Requests.Select(request => request.Uri.AbsoluteUri),
                Has.None.Contains("__internal"));
        });
    }

    [Test]
    public void Accepted_Update_Uses_Result_Location_When_Service_Provides_It()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        const string resultUrl = operationUrl + "/result";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}""")
                .WithHeader("Location", resultUrl),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        Operation<OntologyModel> operation = client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            model);

        Assert.That(operation.HasCompleted, Is.True);
        Assert.That(transport.Requests.Last().Uri.AbsoluteUri, Is.EqualTo(resultUrl));
    }

    [Test]
    public void Accepted_Update_Resolves_Relative_Location_Against_Definition_Request()
    {
        const string relativeOperationUrl = "operations/op-1";
        const string expectedOperationUrl =
            "https://example.test/v1/workspaces/11111111-1111-1111-1111-111111111111/ontologies/" +
            "22222222-2222-2222-2222-222222222222/__private/operations/op-1";
        var transport = new MockPipelineTransport(
            Accepted(relativeOperationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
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
        });
    }

    [Test]
    public void Accepted_Update_Appends_Result_Path_Before_Query()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1?api-version=1";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        OntologyClient client = CreateClient(transport);

        client.UpdateOntologyModel(
            WaitUntil.Completed,
            s_workspaceId,
            s_ontologyId,
            OntologyModelSerializer.Deserialize("""{"model":{}}"""));

        Assert.That(
            transport.Requests.Last().Uri.AbsoluteUri,
            Is.EqualTo("https://example.test/v1/operations/op-1/result?api-version=1"));
    }

    [Test]
    public void Successful_Update_Does_Not_Invalidate_Original_Child_Objects()
    {
        var transport = new MockPipelineTransport(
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

    [Test]
    public void Failed_Lro_Preserves_Service_Error()
    {
        const string operationUrl = "https://example.test/v1/operations/op-1";
        var transport = new MockPipelineTransport(
            Accepted(operationUrl),
            new MockPipelineResponse(
                200,
                """{"status":"Failed","error":{"errorCode":"InvalidDefinition","message":"Definition failed validation."}}"""));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize("""{"model":{}}""");

        RequestFailedException? error = Assert.Throws<RequestFailedException>(() =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.Multiple(() =>
        {
            Assert.That(error!.ErrorCode, Is.EqualTo("InvalidDefinition"));
            Assert.That(error.Message, Does.Contain("Definition failed validation."));
        });
    }

    [TestCase("Location")]
    [TestCase("x-ms-operation-id")]
    [TestCase("Retry-After")]
    public void Accepted_Update_Requires_Standard_Headers(string omittedHeader)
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

        _ = Assert.Throws<RequestFailedException>(() =>
            client.UpdateOntologyModel(WaitUntil.Started, s_workspaceId, s_ontologyId, model));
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

    [Test]
    public void Malformed_Committed_Response_Does_Not_Mutate_Model()
    {
        const string original = """{"model":{"tables":[{"name":"Sensors"}]}}""";
        var transport = new MockPipelineTransport(new MockPipelineResponse(200, "not json"));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        _ = Assert.Catch<JsonException>(() =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    [Test]
    public void Malformed_Polled_Response_Does_Not_Mutate_Model()
    {
        const string original = """{"model":{"tables":[{"name":"Sensors"}]}}""";
        var transport = new MockPipelineTransport(
            Accepted("https://example.test/v1/operations/op-1"),
            new MockPipelineResponse(200, "not json"));
        OntologyClient client = CreateClient(transport);
        OntologyModel model = OntologyModelSerializer.Deserialize(original);

        _ = Assert.Catch<JsonException>(() =>
            client.UpdateOntologyModel(WaitUntil.Completed, s_workspaceId, s_ontologyId, model));

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    private static MockPipelineResponse Accepted(string location)
    {
        return new MockPipelineResponse(202)
            .WithHeader("Location", location)
            .WithHeader("x-ms-operation-id", "op-1")
            .WithHeader("Retry-After", "0");
    }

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
