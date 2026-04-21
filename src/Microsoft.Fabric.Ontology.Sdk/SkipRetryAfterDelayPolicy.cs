// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// An HTTP pipeline policy that removes the <c>Retry-After</c> header from every response.
/// </summary>
/// <remarks>
/// The Fabric backend currently returns <c>Retry-After: 20</c> on the first response of every
/// long-running operation, but the backend team has confirmed that this wait period does not need
/// to be honoured. By wrapping the response before Azure.Core's LRO poller inspects it, the
/// poller falls back to its own (much shorter) default polling interval and the unnecessary
/// 20-second delay is avoided.
/// </remarks>
internal sealed class SkipRetryAfterDelayPolicy : HttpPipelinePolicy
{
    public override void Process(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
    {
        ProcessNext(message, pipeline);
        if (message.HasResponse)
        {
            message.Response = new RetryAfterStrippedResponse(message.Response);
        }
    }

    public override async ValueTask ProcessAsync(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
    {
        await ProcessNextAsync(message, pipeline).ConfigureAwait(false);
        if (message.HasResponse)
        {
            message.Response = new RetryAfterStrippedResponse(message.Response);
        }
    }
}

/// <summary>
/// A <see cref="Response"/> decorator that suppresses the <c>Retry-After</c> header.
/// All other response properties and headers are delegated to the wrapped inner response.
/// </summary>
/// <remarks>
/// <para>
/// Azure.Core's <see cref="ResponseHeaders"/> struct is read-only; headers cannot be removed
/// directly from a live <see cref="Response"/>. This decorator works around that limitation by
/// eagerly copying all response headers — except <c>Retry-After</c> — from the inner response
/// at construction time (using the public <see cref="ResponseHeaders.GetEnumerator()"/> API),
/// then serving the filtered set through the <c>protected internal</c> abstract methods that
/// back <see cref="ResponseHeaders"/>.
/// </para>
/// </remarks>
internal sealed class RetryAfterStrippedResponse : Response
{
    private const string RetryAfterHeaderName = "Retry-After";

    private readonly Response _inner;

    // All response headers except Retry-After, keyed case-insensitively.
    // Multi-value headers (e.g. Set-Cookie) are stored as a list of values.
    private readonly ILookup<string, string> _headers;

    internal RetryAfterStrippedResponse(Response inner)
    {
        _inner = inner;
        _headers = inner.Headers
            .Where(h => !h.Name.Equals(RetryAfterHeaderName, StringComparison.OrdinalIgnoreCase))
            .ToLookup(h => h.Name, h => h.Value, StringComparer.OrdinalIgnoreCase);
    }

    public override int Status => _inner.Status;

    public override string ReasonPhrase => _inner.ReasonPhrase;

    public override Stream? ContentStream
    {
        get => _inner.ContentStream;
        set => _inner.ContentStream = value;
    }

    public override string ClientRequestId
    {
        get => _inner.ClientRequestId;
        set => _inner.ClientRequestId = value;
    }

    public override void Dispose() => _inner.Dispose();

    // CS8765: The [NotNullWhen(true)] attribute on the base class members is not reproducible in
    // netstandard2.0 without a polyfill; the implementation satisfies the same contract.
#pragma warning disable CS8765
    protected override bool TryGetHeader(string name, out string? value)
    {
        var group = _headers[name].ToList();
        if (group.Count == 0)
        {
            value = null;
            return false;
        }
        value = group[0];
        return true;
    }

    protected override bool TryGetHeaderValues(string name, out IEnumerable<string>? values)
    {
        var group = _headers[name].ToList();
        if (group.Count > 0)
        {
            values = group;
            return true;
        }

        values = null;
        return false;
    }
#pragma warning restore CS8765

    protected override bool ContainsHeader(string name)
        => _headers.Contains(name);

    protected override IEnumerable<HttpHeader> EnumerateHeaders()
        => _headers.SelectMany(g => g.Select(v => new HttpHeader(g.Key, v)));
}
