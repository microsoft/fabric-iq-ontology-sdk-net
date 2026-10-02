// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

internal sealed class MockPipelineTransport : HttpPipelineTransport, IDisposable
{
    private readonly Queue<MockPipelineResponse> _responses;
    private readonly HttpClientTransport _requestFactory = new();

    internal MockPipelineTransport(params MockPipelineResponse[] responses)
    {
        _responses = new Queue<MockPipelineResponse>(responses);
    }

    internal IList<CapturedRequest> Requests { get; } = new List<CapturedRequest>();

    internal Action<HttpMessage>? OnRequest { get; set; }

    public override Request CreateRequest() => _requestFactory.CreateRequest();

    public override void Process(HttpMessage message)
    {
        Capture(message.Request);
        OnRequest?.Invoke(message);
        message.Response = NextResponse();
    }

    public override async ValueTask ProcessAsync(HttpMessage message)
    {
        await CaptureAsync(message.Request).ConfigureAwait(false);
        OnRequest?.Invoke(message);
        message.Response = NextResponse();
    }

    public void Dispose()
    {
        _requestFactory.Dispose();
    }

    private MockPipelineResponse NextResponse()
    {
        if (_responses.Count == 0)
        {
            throw new InvalidOperationException("The mock transport has no response for this request.");
        }

        return _responses.Dequeue();
    }

    private void Capture(Request request)
    {
        string? content = null;
        if (request.Content is not null)
        {
            using var stream = new MemoryStream();
            request.Content.WriteTo(stream, CancellationToken.None);
            content = Encoding.UTF8.GetString(stream.ToArray());
        }

        Requests.Add(new CapturedRequest(request.Method, request.Uri.ToUri(), request.Headers, content));
    }

    private async Task CaptureAsync(Request request)
    {
        string? content = null;
        if (request.Content is not null)
        {
            using var stream = new MemoryStream();
            await request.Content.WriteToAsync(stream, CancellationToken.None).ConfigureAwait(false);
            content = Encoding.UTF8.GetString(stream.ToArray());
        }

        Requests.Add(new CapturedRequest(request.Method, request.Uri.ToUri(), request.Headers, content));
    }
}

internal sealed class CapturedRequest
{
    private readonly Dictionary<string, string> _headers;

    internal CapturedRequest(RequestMethod method, Uri uri, RequestHeaders headers, string? content)
    {
        Method = method;
        Uri = uri;
        Content = content;
        _headers = headers.ToDictionary(header => header.Name, header => header.Value, StringComparer.OrdinalIgnoreCase);
    }

    internal RequestMethod Method { get; }

    internal Uri Uri { get; }

    internal string? Content { get; }

    internal string? Header(string name) => _headers.TryGetValue(name, out string? value) ? value : null;
}

internal sealed class MockPipelineResponse : Response
{
    private readonly Dictionary<string, string> _headers = new(StringComparer.OrdinalIgnoreCase);

    internal MockPipelineResponse(int status, string? content = null)
    {
        Status = status;
        ReasonPhrase = status >= 400 ? "Error" : "OK";
        if (content is not null)
        {
            ContentStream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        }
    }

    public override int Status { get; }

    public override string ReasonPhrase { get; }

    public override Stream? ContentStream { get; set; }

    public override string ClientRequestId { get; set; } = string.Empty;

    internal bool IsDisposed { get; private set; }

    internal MockPipelineResponse WithHeader(string name, string value)
    {
        _headers[name] = value;
        return this;
    }

    public override void Dispose()
    {
        IsDisposed = true;
        ContentStream?.Dispose();
    }

    protected override bool ContainsHeader(string name) => _headers.ContainsKey(name);

    protected override IEnumerable<HttpHeader> EnumerateHeaders() =>
        _headers.Select(pair => new HttpHeader(pair.Key, pair.Value));

    protected override bool TryGetHeader(string name, out string value) =>
        _headers.TryGetValue(name, out value!);

    protected override bool TryGetHeaderValues(string name, out IEnumerable<string> values)
    {
        if (_headers.TryGetValue(name, out string? value))
        {
            values = new[] { value };
            return true;
        }

        values = null!;
        return false;
    }
}

internal sealed class TestTokenCredential : TokenCredential
{
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        return new AccessToken("token", DateTimeOffset.MaxValue);
    }

    public override ValueTask<AccessToken> GetTokenAsync(
        TokenRequestContext requestContext,
        CancellationToken cancellationToken)
    {
        return new ValueTask<AccessToken>(GetToken(requestContext, cancellationToken));
    }
}
