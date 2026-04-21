// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class SkipRetryAfterDelayPolicyTests
{
    // ─── RetryAfterStrippedResponse ──────────────────────────────────────

    [Test]
    public void RetryAfterStrippedResponse_Removes_RetryAfter_Header()
    {
        var inner = new FakeResponse(202,
            new[] { new HttpHeader("Retry-After", "20"), new HttpHeader("X-Custom", "value") });

        var wrapped = new RetryAfterStrippedResponse(inner);

        Assert.That(wrapped.Headers.Contains("Retry-After"), Is.False,
            "Retry-After should be suppressed");
        Assert.That(wrapped.Headers.Contains("X-Custom"), Is.True,
            "Other headers should pass through");
    }

    [Test]
    public void RetryAfterStrippedResponse_Removes_RetryAfter_Case_Insensitively()
    {
        var inner = new FakeResponse(202,
            new[] { new HttpHeader("retry-after", "20"), new HttpHeader("RETRY-AFTER", "10") });

        var wrapped = new RetryAfterStrippedResponse(inner);

        Assert.That(wrapped.Headers.Contains("Retry-After"), Is.False);
        Assert.That(wrapped.Headers.Contains("retry-after"), Is.False);
    }

    [Test]
    public void RetryAfterStrippedResponse_Preserves_All_Non_RetryAfter_Headers()
    {
        var headers = new[]
        {
            new HttpHeader("Content-Type", "application/json"),
            new HttpHeader("X-Request-Id", "abc123"),
            new HttpHeader("Retry-After", "20"),
        };
        var inner = new FakeResponse(200, headers);

        var wrapped = new RetryAfterStrippedResponse(inner);

        var resultHeaders = wrapped.Headers.ToList();
        Assert.That(resultHeaders, Has.Count.EqualTo(2));
        Assert.That(resultHeaders.Select(h => h.Name), Does.Not.Contain("Retry-After"));
        Assert.That(resultHeaders.Select(h => h.Name), Does.Contain("Content-Type"));
        Assert.That(resultHeaders.Select(h => h.Name), Does.Contain("X-Request-Id"));
    }

    [Test]
    public void RetryAfterStrippedResponse_TryGetValue_Returns_False_For_RetryAfter()
    {
        var inner = new FakeResponse(202, new[] { new HttpHeader("Retry-After", "20") });

        var wrapped = new RetryAfterStrippedResponse(inner);

        Assert.That(wrapped.Headers.TryGetValue("Retry-After", out string? value), Is.False);
        Assert.That(value, Is.Null);
    }

    [Test]
    public void RetryAfterStrippedResponse_TryGetValue_Returns_True_For_Other_Headers()
    {
        var inner = new FakeResponse(202,
            new[] { new HttpHeader("Retry-After", "20"), new HttpHeader("Location", "/operations/1") });

        var wrapped = new RetryAfterStrippedResponse(inner);

        Assert.That(wrapped.Headers.TryGetValue("Location", out string? value), Is.True);
        Assert.That(value, Is.EqualTo("/operations/1"));
    }

    [Test]
    public void RetryAfterStrippedResponse_Delegates_Status()
    {
        var inner = new FakeResponse(202, Array.Empty<HttpHeader>());

        var wrapped = new RetryAfterStrippedResponse(inner);

        Assert.That(wrapped.Status, Is.EqualTo(202));
    }

    [Test]
    public void RetryAfterStrippedResponse_Works_When_No_RetryAfter_Present()
    {
        var inner = new FakeResponse(200,
            new[] { new HttpHeader("Content-Type", "application/json") });

        var wrapped = new RetryAfterStrippedResponse(inner);

        var resultHeaders = wrapped.Headers.ToList();
        Assert.That(resultHeaders, Has.Count.EqualTo(1));
        Assert.That(resultHeaders[0].Name, Is.EqualTo("Content-Type"));
    }

    // ─── SkipRetryAfterDelayPolicy ────────────────────────────────────────

    [Test]
    public void Policy_Is_Registered_In_CreateFabricClientOptions()
    {
        // Verify that CreateFabricClientOptions registers SkipRetryAfterDelayPolicy in the
        // per-retry policy list so that the Retry-After header is stripped on every response.
        //
        // NOTE: GetPerRetryPolicies uses reflection against the Azure.Core internal Policies
        // backing field ("<Policies>k__BackingField"). If Azure.Core changes its internal
        // storage, this test will need to be updated accordingly.
        var options = new OntologyClientOptions();

        var fabricOptions = InvokeCreateFabricClientOptions(options);

        bool policyRegistered = GetPerRetryPolicies(fabricOptions)
            .Any(p => p is SkipRetryAfterDelayPolicy);

        Assert.That(policyRegistered, Is.True,
            "SkipRetryAfterDelayPolicy must be registered in the FabricItemsClient pipeline.");
    }

    [Test]
    public async Task PolicyAsync_Wraps_Response_In_RetryAfterStrippedResponse()
    {
        var fakeResponse = new FakeResponse(202,
            new[] { new HttpHeader("Retry-After", "20"), new HttpHeader("X-Custom", "val") });
        var setResponsePolicy = new SetResponsePolicy(fakeResponse);
        var nextPipeline = new ReadOnlyMemory<HttpPipelinePolicy>(new HttpPipelinePolicy[] { setResponsePolicy });

        var policy = new SkipRetryAfterDelayPolicy();
        HttpMessage message = HttpPipelineBuilder.Build(new OntologyClientOptions()).CreateMessage();

        await policy.ProcessAsync(message, nextPipeline);

        Assert.That(message.Response, Is.InstanceOf<RetryAfterStrippedResponse>());
        Assert.That(message.Response.Headers.Contains("Retry-After"), Is.False);
        Assert.That(message.Response.Headers.Contains("X-Custom"), Is.True);
    }

    [Test]
    public void PolicySync_Wraps_Response_In_RetryAfterStrippedResponse()
    {
        var fakeResponse = new FakeResponse(202,
            new[] { new HttpHeader("Retry-After", "20"), new HttpHeader("X-Custom", "val") });
        var setResponsePolicy = new SetResponsePolicy(fakeResponse);
        var nextPipeline = new ReadOnlyMemory<HttpPipelinePolicy>(new HttpPipelinePolicy[] { setResponsePolicy });

        var policy = new SkipRetryAfterDelayPolicy();
        HttpMessage message = HttpPipelineBuilder.Build(new OntologyClientOptions()).CreateMessage();

        policy.Process(message, nextPipeline);

        Assert.That(message.Response, Is.InstanceOf<RetryAfterStrippedResponse>());
        Assert.That(message.Response.Headers.Contains("Retry-After"), Is.False);
        Assert.That(message.Response.Headers.Contains("X-Custom"), Is.True);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────

    /// <summary>Calls the private static CreateFabricClientOptions method via reflection.</summary>
    private static Microsoft.Fabric.Api.Ontology.OntologyClientOptions InvokeCreateFabricClientOptions(
        OntologyClientOptions options)
    {
        var method = typeof(OntologyClient).GetMethod(
            "CreateFabricClientOptions",
            BindingFlags.NonPublic | BindingFlags.Static);

        Assert.That(method, Is.Not.Null, "CreateFabricClientOptions method not found.");

        return (Microsoft.Fabric.Api.Ontology.OntologyClientOptions)method!.Invoke(null, new object[] { options })!;
    }

    /// <summary>
    /// Returns the pipeline policies registered on a <see cref="ClientOptions"/> instance
    /// using reflection (the list is not exposed publicly).
    /// </summary>
    private static IEnumerable<HttpPipelinePolicy> GetPerRetryPolicies(ClientOptions options)
    {
        // In Azure.Core 1.44.x, policies are stored as List<(HttpPipelinePosition, HttpPipelinePolicy)>
        // in the backing field for the internal Policies property.
        var field = typeof(ClientOptions).GetField(
            "<Policies>k__BackingField",
            BindingFlags.NonPublic | BindingFlags.Instance);

        if (field?.GetValue(options) is System.Collections.IEnumerable entries)
        {
            foreach (var entry in entries)
            {
                // Each entry is a ValueTuple<HttpPipelinePosition, HttpPipelinePolicy>
                var policyField = entry.GetType().GetField("Item2");
                if (policyField?.GetValue(entry) is HttpPipelinePolicy policy)
                {
                    yield return policy;
                }
            }
        }
    }

    // ─── Test doubles ─────────────────────────────────────────────────────

    /// <summary>A pipeline policy that immediately sets a fixed response on the message.</summary>
    private sealed class SetResponsePolicy : HttpPipelinePolicy
    {
        private readonly Response _response;
        public SetResponsePolicy(Response response) => _response = response;

        public override void Process(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
            => message.Response = _response;

        public override ValueTask ProcessAsync(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
        {
            message.Response = _response;
            return default;
        }
    }

    /// <summary>
    /// A minimal concrete <see cref="Response"/> backed by an in-memory header collection,
    /// suitable for unit tests.
    /// </summary>
    private sealed class FakeResponse : Response
    {
        private readonly int _status;
        private readonly Dictionary<string, List<string>> _headers;

        public FakeResponse(int status, IEnumerable<HttpHeader> headers)
        {
            _status = status;
            _headers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in headers)
            {
                if (!_headers.TryGetValue(h.Name, out var list))
                {
                    list = new List<string>();
                    _headers[h.Name] = list;
                }
                list.Add(h.Value);
            }
        }

        public override int Status => _status;
        public override string ReasonPhrase => string.Empty;
        public override Stream? ContentStream { get; set; }
        public override string ClientRequestId { get; set; } = string.Empty;
        public override void Dispose() { }

        // CS8765: [NotNullWhen(true)] on base cannot be reproduced in netstandard2.0 without a polyfill.
#pragma warning disable CS8765
        protected override bool TryGetHeader(string name, out string? value)
        {
            if (_headers.TryGetValue(name, out var list) && list.Count > 0)
            {
                value = list[0];
                return true;
            }
            value = null;
            return false;
        }

        protected override bool TryGetHeaderValues(string name, out IEnumerable<string>? values)
        {
            if (_headers.TryGetValue(name, out var list) && list.Count > 0)
            {
                values = list;
                return true;
            }
            values = null;
            return false;
        }
#pragma warning restore CS8765

        protected override bool ContainsHeader(string name) => _headers.ContainsKey(name);

        protected override IEnumerable<HttpHeader> EnumerateHeaders()
            => _headers.SelectMany(kvp => kvp.Value.Select(v => new HttpHeader(kvp.Key, v)));
    }
}
