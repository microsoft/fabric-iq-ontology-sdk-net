// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Client for reading and updating Fabric ontology definitions.
/// </summary>
public class OntologyClient
{
    internal const string FabricApiVersion = "v1";
    internal const string DefinitionRouteSegment = "__private/definition";
    private const string FabricScope = "https://api.fabric.microsoft.com/.default";

    private readonly Uri _endpoint;
    private readonly HttpPipeline _getPipeline;
    private readonly HttpPipeline _postPipeline;

    /// <summary>
    /// Initializes a new client.
    /// </summary>
    /// <param name="endpoint">
    /// The Fabric API base endpoint. Do not include the API version segment.
    /// </param>
    /// <param name="credential">The token credential used to authenticate requests.</param>
    /// <param name="options">Optional client configuration.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="endpoint"/> or <paramref name="credential"/> is <see langword="null"/>.
    /// </exception>
    public OntologyClient(Uri endpoint, TokenCredential credential, OntologyClientOptions? options = null)
    {
        _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        if (credential is null)
        {
            throw new ArgumentNullException(nameof(credential));
        }

        options ??= new OntologyClientOptions();
        _getPipeline = BuildDefinitionPipeline(options, credential, allowRetries: true);
        _postPipeline = BuildDefinitionPipeline(options, credential, allowRetries: false);
    }

    /// <summary>
    /// Initializes a client for mocking.
    /// </summary>
    protected OntologyClient()
    {
        _endpoint = null!;
        _getPipeline = null!;
        _postPipeline = null!;
    }

    /// <summary>
    /// Gets the service endpoint.
    /// </summary>
    public virtual Uri Endpoint => _endpoint;

    /// <summary>
    /// Gets the stored ontology definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The server-returned ontology model and its HTTP response.</returns>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology definition.</exception>
    public virtual Response<OntologyModel> GetOntologyModel(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        return GetOntologyModel(workspaceId, ontologyId, new GetOntologyModelOptions(), cancellationToken);
    }

    /// <summary>
    /// Gets an ontology definition using the supplied options.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="options">Options that control the definition response.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ontology model and its HTTP response.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology definition.</exception>
    public virtual Response<OntologyModel> GetOntologyModel(
        Guid workspaceId,
        Guid ontologyId,
        GetOntologyModelOptions options,
        CancellationToken cancellationToken = default)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        Response response = SendGet(BuildDefinitionUri(workspaceId, ontologyId, options.Expand), cancellationToken);
        OntologyModel model = DeserializeResponse(response);
        return Response.FromValue(model, response);
    }

    /// <summary>
    /// Gets the stored ontology definition asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the server-returned ontology model and its HTTP response.</returns>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology definition.</exception>
    public virtual Task<Response<OntologyModel>> GetOntologyModelAsync(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        return GetOntologyModelAsync(workspaceId, ontologyId, new GetOntologyModelOptions(), cancellationToken);
    }

    /// <summary>
    /// Gets an ontology definition asynchronously using the supplied options.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="options">Options that control the definition response.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the ontology model and its HTTP response.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology definition.</exception>
    public virtual async Task<Response<OntologyModel>> GetOntologyModelAsync(
        Guid workspaceId,
        Guid ontologyId,
        GetOntologyModelOptions options,
        CancellationToken cancellationToken = default)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        Response response = await SendGetAsync(
            BuildDefinitionUri(workspaceId, ontologyId, options.Expand),
            cancellationToken).ConfigureAwait(false);
        OntologyModel model = DeserializeResponse(response);
        return Response.FromValue(model, response);
    }

    /// <summary>
    /// Replaces an ontology definition and optionally waits for the server-returned model.
    /// </summary>
    /// <param name="waitUntil">
    /// <see cref="WaitUntil.Completed"/> to wait for the committed model; otherwise,
    /// <see cref="WaitUntil.Started"/>.
    /// </param>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="model">The complete ontology definition to write.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>An operation whose value is the server-returned ontology model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">An outgoing entity name is invalid or duplicated, or compatibilityLevel is not an integer.</exception>
    /// <exception cref="NotSupportedException">The outgoing compatibility level does not support the update.</exception>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <remarks>
    /// This operation replaces the complete definition. Update requests are not retried automatically.
    /// A request-specific clone checks compatibility and canonical entity names and removes the
    /// server-derived namespace/displayName fields on entities, entity relationships, rules and metrics.
    /// The caller's model is not mutated. Backend required fields, references, variants and feature
    /// policy are not validated locally; ordinary serialization does not perform this preparation.
    /// </remarks>
    public virtual Operation<OntologyModel> UpdateOntologyModel(
        WaitUntil waitUntil,
        Guid workspaceId,
        Guid ontologyId,
        OntologyModel model,
        CancellationToken cancellationToken = default)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        Uri definitionUri = BuildDefinitionUri(workspaceId, ontologyId, expand: false);
        Response response = SendPost(
            definitionUri,
            OntologyModelSerializer.Serialize(OntologyUpdateRequest.Prepare(model)),
            cancellationToken);
        var operation = new OntologyModelOperation(_getPipeline, definitionUri, response);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            operation.WaitForCompletion(cancellationToken);
        }

        return operation;
    }

    /// <summary>
    /// Replaces an ontology definition asynchronously and optionally waits for the server-returned model.
    /// </summary>
    /// <param name="waitUntil">
    /// <see cref="WaitUntil.Completed"/> to wait for the committed model; otherwise,
    /// <see cref="WaitUntil.Started"/>.
    /// </param>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="model">The complete ontology definition to write.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing an operation whose value is the server-returned ontology model.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">An outgoing entity name is invalid or duplicated, or compatibilityLevel is not an integer.</exception>
    /// <exception cref="NotSupportedException">The outgoing compatibility level does not support the update.</exception>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <remarks>
    /// This operation replaces the complete definition. Update requests are not retried automatically.
    /// A request-specific clone checks compatibility and canonical entity names and removes the
    /// server-derived namespace/displayName fields on entities, entity relationships, rules and metrics.
    /// The caller's model is not mutated. Backend required fields, references, variants and feature
    /// policy are not validated locally; ordinary serialization does not perform this preparation.
    /// </remarks>
    public virtual async Task<Operation<OntologyModel>> UpdateOntologyModelAsync(
        WaitUntil waitUntil,
        Guid workspaceId,
        Guid ontologyId,
        OntologyModel model,
        CancellationToken cancellationToken = default)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        Uri definitionUri = BuildDefinitionUri(workspaceId, ontologyId, expand: false);
        Response response = await SendPostAsync(
            definitionUri,
            OntologyModelSerializer.Serialize(OntologyUpdateRequest.Prepare(model)),
            cancellationToken).ConfigureAwait(false);
        var operation = new OntologyModelOperation(_getPipeline, definitionUri, response);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            await operation.WaitForCompletionAsync(cancellationToken).ConfigureAwait(false);
        }

        return operation;
    }

    private static HttpPipeline BuildDefinitionPipeline(
        OntologyClientOptions source,
        TokenCredential credential,
        bool allowRetries)
    {
        OntologyClientOptions options = CreateDefinitionClientOptions(source, allowRetries);

        return HttpPipelineBuilder.Build(
            options,
            new HttpPipelinePolicy[] { new BearerTokenAuthenticationPolicy(credential, FabricScope) });
    }

    internal static OntologyClientOptions CreateDefinitionClientOptions(
        OntologyClientOptions source,
        bool allowRetries)
    {
        var options = new OntologyClientOptions
        {
            Transport = source.Transport,
            RetryPolicy = allowRetries ? source.RetryPolicy : null
        };
        CopyRetry(source.Retry, options.Retry);
        if (!allowRetries)
        {
            options.Retry.MaxRetries = 0;
        }

        CopyDiagnostics(source.Diagnostics, options.Diagnostics);
        foreach ((HttpPipelinePolicy policy, HttpPipelinePosition position) in source.CustomPolicies)
        {
            options.AddPolicy(policy, position);
        }

        return options;
    }

    private static void CopyRetry(RetryOptions source, RetryOptions target)
    {
        target.Mode = source.Mode;
        target.MaxRetries = source.MaxRetries;
        target.Delay = source.Delay;
        target.MaxDelay = source.MaxDelay;
        target.NetworkTimeout = source.NetworkTimeout;
    }

    private static void CopyDiagnostics(
        DiagnosticsOptions source,
        DiagnosticsOptions target)
    {
        target.IsLoggingEnabled = source.IsLoggingEnabled;
        target.IsTelemetryEnabled = source.IsTelemetryEnabled;
        target.IsDistributedTracingEnabled = source.IsDistributedTracingEnabled;
        target.IsLoggingContentEnabled = source.IsLoggingContentEnabled;
        target.LoggedContentSizeLimit = source.LoggedContentSizeLimit;
        target.ApplicationId = source.ApplicationId;
        target.LoggedHeaderNames.Clear();
        foreach (string name in source.LoggedHeaderNames)
        {
            target.LoggedHeaderNames.Add(name);
        }

        target.LoggedQueryParameters.Clear();
        foreach (string parameter in source.LoggedQueryParameters)
        {
            target.LoggedQueryParameters.Add(parameter);
        }
    }

    private Uri BuildDefinitionUri(Guid workspaceId, Guid ontologyId, bool expand)
    {
        string route = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}/{1}/workspaces/{2:D}/ontologies/{3:D}/{4}",
            _endpoint.ToString().TrimEnd('/'),
            FabricApiVersion,
            workspaceId,
            ontologyId,
            DefinitionRouteSegment);
        return new Uri(expand ? route + "?expand=true" : route);
    }

    private Response SendGet(Uri uri, CancellationToken cancellationToken)
    {
        HttpMessage message = CreateMessage(_getPipeline, RequestMethod.Get, uri, content: null);
        _getPipeline.Send(message, cancellationToken);
        ThrowIfError(message.Response);
        return message.Response;
    }

    private async Task<Response> SendGetAsync(Uri uri, CancellationToken cancellationToken)
    {
        HttpMessage message = CreateMessage(_getPipeline, RequestMethod.Get, uri, content: null);
        await _getPipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
        ThrowIfError(message.Response);
        return message.Response;
    }

    private Response SendPost(Uri uri, string json, CancellationToken cancellationToken)
    {
        HttpMessage message = CreateMessage(_postPipeline, RequestMethod.Post, uri, json);
        _postPipeline.Send(message, cancellationToken);
        ThrowIfError(message.Response);
        return message.Response;
    }

    private async Task<Response> SendPostAsync(Uri uri, string json, CancellationToken cancellationToken)
    {
        HttpMessage message = CreateMessage(_postPipeline, RequestMethod.Post, uri, json);
        await _postPipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
        ThrowIfError(message.Response);
        return message.Response;
    }

    private static HttpMessage CreateMessage(HttpPipeline pipeline, RequestMethod method, Uri uri, string? content)
    {
        HttpMessage message = pipeline.CreateMessage();
        message.Request.Method = method;
        message.Request.Uri.Reset(uri);
        if (content is not null)
        {
            message.Request.Headers.SetValue("Content-Type", "application/json");
            message.Request.Content = RequestContent.Create(content);
        }

        return message;
    }

    private static OntologyModel DeserializeResponse(Response response)
    {
        if (response.ContentStream is null)
        {
            throw new JsonException("The service response did not contain an ontology definition.");
        }

        return OntologyModelSerializer.Deserialize(response.ContentStream);
    }

    internal static void ThrowIfError(Response response)
    {
        if (response.Status < 200 || response.Status >= 300)
        {
            var failure = new RequestFailedException(response);
            if (failure.ErrorCode is not null || response.ContentStream is null)
            {
                throw failure;
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(response.Content.ToMemory());
                JsonElement root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("errorCode", out JsonElement code)
                    && code.ValueKind == JsonValueKind.String
                    && !string.IsNullOrEmpty(code.GetString()))
                {
                    string? message = root.TryGetProperty("message", out JsonElement text)
                        && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
                    string? requestId = root.TryGetProperty("requestId", out JsonElement id)
                        && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
                    failure = new RequestFailedException(
                        response,
                        innerException: null,
                        new FabricErrorDetailsParser(
                            new ResponseError(code.GetString()!, message ?? response.ReasonPhrase),
                            requestId));
                }
            }
            catch (JsonException)
            {
                // Non-JSON or malformed errors retain Azure.Core's original status, body and headers.
            }

            throw failure;
        }
    }

    private sealed class FabricErrorDetailsParser : RequestFailedDetailsParser
    {
        private readonly ResponseError _error;
        private readonly IDictionary<string, string>? _data;

        internal FabricErrorDetailsParser(ResponseError error, string? requestId)
        {
            _error = error;
            _data = requestId is null ? null : new Dictionary<string, string> { ["requestId"] = requestId };
        }

        public override bool TryParse(Response response, out ResponseError? error, out IDictionary<string, string>? data)
        {
            error = _error;
            data = _data;
            return true;
        }
    }
}
