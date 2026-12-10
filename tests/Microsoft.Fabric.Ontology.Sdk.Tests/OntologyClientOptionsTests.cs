// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;
using Moq;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyClientOptionsTests
{
    [Test]
    public void Default_Version_Is_Latest()
    {
        var options = new OntologyClientOptions();

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V1));
    }

    [Test]
    public void Can_Specify_Version()
    {
        var options = new OntologyClientOptions(OntologyClientOptions.ServiceVersion.V1);

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V1));
    }

    [Test]
    public void Throws_On_Invalid_Version()
    {
        _ = Assert.Throws<ArgumentException>(() => new OntologyClientOptions(default));
        _ = Assert.Throws<ArgumentException>(
            () => new OntologyClientOptions((OntologyClientOptions.ServiceVersion)2));
    }

    [Test]
    public void AddPolicy_Records_Policy_In_CustomPolicies()
    {
        var options = new OntologyClientOptions();
        var policy = new Mock<HttpPipelinePolicy>().Object;

        options.AddPolicy(policy, HttpPipelinePosition.PerCall);

        Assert.That(options.CustomPolicies, Has.Count.EqualTo(1));
        Assert.That(options.CustomPolicies[0].Policy, Is.SameAs(policy));
        Assert.That(options.CustomPolicies[0].Position, Is.EqualTo(HttpPipelinePosition.PerCall));
    }

    [Test]
    public void AddPolicy_Records_Multiple_Policies_In_Order()
    {
        var options = new OntologyClientOptions();
        var perCallPolicy = new Mock<HttpPipelinePolicy>().Object;
        var perRetryPolicy = new Mock<HttpPipelinePolicy>().Object;

        options.AddPolicy(perCallPolicy, HttpPipelinePosition.PerCall);
        options.AddPolicy(perRetryPolicy, HttpPipelinePosition.PerRetry);

        Assert.That(options.CustomPolicies, Has.Count.EqualTo(2));
        Assert.That(options.CustomPolicies[0].Policy, Is.SameAs(perCallPolicy));
        Assert.That(options.CustomPolicies[0].Position, Is.EqualTo(HttpPipelinePosition.PerCall));
        Assert.That(options.CustomPolicies[1].Policy, Is.SameAs(perRetryPolicy));
        Assert.That(options.CustomPolicies[1].Position, Is.EqualTo(HttpPipelinePosition.PerRetry));
    }

    [Test]
    public void CustomPolicies_Is_Empty_When_No_Policies_Added()
    {
        var options = new OntologyClientOptions();

        Assert.That(options.CustomPolicies, Is.Empty);
    }

    [Test]
    public void Fabric_Client_Options_Forward_Transport_Retry_And_Diagnostics()
    {
        using var transport = new MockPipelineTransport();
        var retryPolicy = new Mock<HttpPipelinePolicy>().Object;
        var source = new OntologyClientOptions
        {
            Transport = transport,
            RetryPolicy = retryPolicy
        };
        source.Retry.MaxRetries = 7;
        source.Retry.Delay = TimeSpan.FromSeconds(3);
        source.Diagnostics.IsLoggingContentEnabled = true;
        source.Diagnostics.ApplicationId = "ontology-tests";

        ClientOptions result = (ClientOptions)typeof(OntologyClient)
            .GetMethod(
                "CreateFabricClientOptions",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(null, new object[] { source })!;

        Assert.Multiple(() =>
        {
            Assert.That(result.Transport, Is.SameAs(transport));
            Assert.That(result.RetryPolicy, Is.SameAs(retryPolicy));
            Assert.That(result.Retry.MaxRetries, Is.EqualTo(7));
            Assert.That(result.Retry.Delay, Is.EqualTo(TimeSpan.FromSeconds(3)));
            Assert.That(result.Diagnostics.IsLoggingContentEnabled, Is.True);
            Assert.That(result.Diagnostics.ApplicationId, Is.EqualTo("ontology-tests"));
        });
    }

    [Test]
    public async Task Requests_Use_Sdk_Telemetry_And_Respect_Diagnostics(
        [Values(false, true)] bool async,
        [Values(null, "ontology-application-123")] string? applicationId,
        [Values(false, true)] bool telemetryEnabled)
    {
        Guid workspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid ontologyId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        using var transport = new MockPipelineTransport(
            new MockPipelineResponse(200),
            new MockPipelineResponse(200, """{"model":{}}"""),
            new MockPipelineResponse(202)
                .WithHeader("Location", "https://example.test/v1/operations/op-1")
                .WithHeader("x-ms-operation-id", "op-1")
                .WithHeader("Retry-After", "0"),
            new MockPipelineResponse(200, """{"status":"Succeeded"}"""),
            new MockPipelineResponse(200, """{"model":{}}"""));
        var options = new OntologyClientOptions { Transport = transport };
        options.Diagnostics.ApplicationId = applicationId;
        options.Diagnostics.IsTelemetryEnabled = telemetryEnabled;
        var client = new OntologyClient(new Uri("https://example.test"), new TestTokenCredential(), options);

        if (async)
        {
            await client.DeleteOntologyAsync(workspaceId, ontologyId);
            await client.GetOntologyModelAsync(workspaceId, ontologyId);
            await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, workspaceId, ontologyId, new OntologyModel());
        }
        else
        {
            client.DeleteOntology(workspaceId, ontologyId);
            client.GetOntologyModel(workspaceId, ontologyId);
            client.ReplaceOntologyModel(
                WaitUntil.Completed, workspaceId, ontologyId, new OntologyModel());
        }

        string? expectedUserAgent = telemetryEnabled
            ? new TelemetryDetails(typeof(OntologyClient).Assembly, applicationId).ToString()
            : null;
        Assert.Multiple(() =>
        {
            Assert.That(transport.Requests, Has.Count.EqualTo(5));
            foreach (CapturedRequest request in transport.Requests)
            {
                Assert.That(request.Header("User-Agent"), Is.EqualTo(expectedUserAgent),
                    $"{request.Method} {request.Uri}");
            }
        });
    }
}
