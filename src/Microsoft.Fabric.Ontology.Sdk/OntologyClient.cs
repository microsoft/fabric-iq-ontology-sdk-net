// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;
using FabricSensitivityLabelApplyStrategy = Microsoft.Fabric.Api.Core.Models.SensitivityLabelApplyStrategy;
using FabricSensitivityLabelSettings = Microsoft.Fabric.Api.Core.Models.SensitivityLabelSettings;
using FabricCreateOntologyRequest = Microsoft.Fabric.Api.Ontology.Models.CreateOntologyRequest;
using FabricItemsClient = Microsoft.Fabric.Api.Ontology.ItemsClient;
using FabricOntology = Microsoft.Fabric.Api.Ontology.Models.Ontology;
using FabricOntologyClientOptions = Microsoft.Fabric.Api.Ontology.OntologyClientOptions;
using FabricAsyncPageableResponse = Microsoft.Fabric.Api.Utils.AsyncPageableResponse<Microsoft.Fabric.Api.Ontology.Models.Ontology>;
using FabricPageableResponse = Microsoft.Fabric.Api.Utils.PageableResponse<Microsoft.Fabric.Api.Ontology.Models.Ontology>;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Client for Fabric ontology items and models.
/// </summary>
public class OntologyClient
{
    internal const string ModelRouteSegment = "model";
    private const string FabricScope = "https://api.fabric.microsoft.com/.default";

    private readonly Uri _endpoint;
    private readonly string _apiVersion;
    private readonly FabricItemsClient _fabricClient;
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
        _apiVersion = GetApiVersion(options.Version);
        _fabricClient = new FabricItemsClient(
            credential,
            GetVersionedEndpoint(endpoint, _apiVersion),
            CreateFabricClientOptions(options));
        _getPipeline = BuildDefinitionPipeline(options, credential, allowRetries: true);
        _postPipeline = BuildDefinitionPipeline(options, credential, allowRetries: false);
    }

    /// <summary>
    /// Initializes a client for mocking.
    /// </summary>
    protected OntologyClient()
    {
        _endpoint = null!;
        _apiVersion = null!;
        _fabricClient = null!;
        _getPipeline = null!;
        _postPipeline = null!;
    }

    /// <summary>
    /// Gets the service endpoint.
    /// </summary>
    public virtual Uri Endpoint => _endpoint;

    /// <summary>
    /// Lists ontology item metadata.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ontology items in the workspace.</returns>
    public virtual IEnumerable<OntologyItem> ListOntologies(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return MapOntologyItems(
            _fabricClient.ListOntologies(workspaceId, cancellationToken: cancellationToken));
    }

    /// <summary>
    /// Lists ontology item metadata asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ontology items in the workspace.</returns>
    public virtual IAsyncEnumerable<OntologyItem> ListOntologiesAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return MapOntologyItemsAsync(
            _fabricClient.ListOntologiesAsync(workspaceId, cancellationToken: cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Gets ontology item metadata.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The ontology item and its HTTP response.</returns>
    public virtual Response<OntologyItem> GetOntologyItem(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        Response<FabricOntology> response = _fabricClient.GetOntology(
            workspaceId,
            ontologyId,
            cancellationToken);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Gets ontology item metadata asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the ontology item and its HTTP response.</returns>
    public virtual async Task<Response<OntologyItem>> GetOntologyItemAsync(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        Response<FabricOntology> response = await _fabricClient.GetOntologyAsync(
            workspaceId,
            ontologyId,
            cancellationToken).ConfigureAwait(false);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Creates a blank ontology item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="displayName">The ontology display name.</param>
    /// <param name="options">Optional creation settings.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The created ontology item and its HTTP response.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="displayName"/> is <see langword="null"/>.</exception>
    public virtual Response<OntologyItem> CreateOntology(
        Guid workspaceId,
        string displayName,
        CreateOntologyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (displayName is null)
        {
            throw new ArgumentNullException(nameof(displayName));
        }

        Response<FabricOntology> response = _fabricClient.CreateOntology(
            workspaceId,
            BuildCreateRequest(displayName, options),
            cancellationToken);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Creates a blank ontology item asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="displayName">The ontology display name.</param>
    /// <param name="options">Optional creation settings.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the created ontology item and its HTTP response.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="displayName"/> is <see langword="null"/>.</exception>
    public virtual async Task<Response<OntologyItem>> CreateOntologyAsync(
        Guid workspaceId,
        string displayName,
        CreateOntologyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (displayName is null)
        {
            throw new ArgumentNullException(nameof(displayName));
        }

        Response<FabricOntology> response = await _fabricClient.CreateOntologyAsync(
            workspaceId,
            BuildCreateRequest(displayName, options),
            cancellationToken).ConfigureAwait(false);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Deletes an ontology item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The HTTP response.</returns>
    public virtual Response DeleteOntology(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        return _fabricClient.DeleteOntology(workspaceId, ontologyId, cancellationToken);
    }

    /// <summary>
    /// Deletes an ontology item asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the HTTP response.</returns>
    public virtual async Task<Response> DeleteOntologyAsync(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        return await _fabricClient.DeleteOntologyAsync(
            workspaceId,
            ontologyId,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the expanded ontology model.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The expanded ontology model and its HTTP response.</returns>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology model.</exception>
    public virtual Response<OntologyModel> GetOntologyModel(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        Response response = SendGet(BuildExpandedModelUri(workspaceId, ontologyId), cancellationToken);
        return CreateModelResponse(response);
    }

    /// <summary>
    /// Gets the expanded ontology model asynchronously.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task containing the expanded ontology model and its HTTP response.</returns>
    /// <exception cref="RequestFailedException">The service returned a non-success response.</exception>
    /// <exception cref="JsonException">The response did not contain a valid ontology model.</exception>
    public virtual async Task<Response<OntologyModel>> GetOntologyModelAsync(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        Response response = await SendGetAsync(
            BuildExpandedModelUri(workspaceId, ontologyId),
            cancellationToken).ConfigureAwait(false);
        return CreateModelResponse(response);
    }

    /// <summary>
    /// Replaces the complete model of an existing ontology.
    /// </summary>
    /// <param name="waitUntil">
    /// <see cref="WaitUntil.Completed"/> waits for the committed expanded model result.
    /// <see cref="WaitUntil.Started"/> returns an unfinished operation only when the service
    /// responds with <c>202 Accepted</c>. An immediate <c>200 OK</c> response contains the
    /// committed expanded model and returns a completed operation.
    /// </param>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="model">The complete ontology model to write.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// An operation whose value is the expanded ontology model committed by this write. For an unfinished
    /// <c>202</c> operation, <see cref="Operation{T}.Value"/> is unavailable until polling completes.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
    /// <exception cref="RequestFailedException">
    /// The service rejected the request or reported a failed or cancelled operation.
    /// </exception>
    /// <remarks>
    /// This operation does not create an ontology item. Write requests are not retried automatically.
    /// Qualified names are sent through their composite <c>name</c> values. Fabric validates
    /// the model, then completes and minimizes it. The returned model represents the exact committed
    /// version, not a later read. Failure to read a committed result does not undo the write.
    /// Result exceptions have <c>Data["OntologyModelWriteCommitted"]</c> set to <c>true</c>.
    /// Retry retrieving an LRO result, not the write.
    /// The ontology must support the public model API and expanded reads.
    /// </remarks>
    public virtual Operation<OntologyModel> ReplaceOntologyModel(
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

        Uri modelUri = BuildModelUri(workspaceId, ontologyId);
        Response response = SendPost(
            modelUri,
            SerializeReplaceRequest(model),
            cancellationToken);
        var operation = new OntologyModelOperation(
            _getPipeline,
            modelUri,
            response,
            disposeCurrentResponseOnProtocolError: waitUntil == WaitUntil.Completed || response.Status == 200);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            operation.WaitForCompletion(cancellationToken);
        }

        return operation;
    }

    /// <summary>
    /// Replaces the complete model of an existing ontology asynchronously.
    /// </summary>
    /// <param name="waitUntil">
    /// <see cref="WaitUntil.Completed"/> waits for the committed expanded model result.
    /// <see cref="WaitUntil.Started"/> returns an unfinished operation only when the service
    /// responds with <c>202 Accepted</c>. An immediate <c>200 OK</c> response contains the
    /// committed expanded model and returns a completed operation.
    /// </param>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyId">The ontology item identifier.</param>
    /// <param name="model">The complete ontology model to write.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// A task containing an operation whose value is the expanded ontology model committed by this write. For
    /// an unfinished <c>202</c> operation, <see cref="Operation{T}.Value"/> is unavailable until
    /// polling completes.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
    /// <exception cref="RequestFailedException">
    /// The service rejected the request or reported a failed or cancelled operation.
    /// </exception>
    /// <remarks>
    /// This operation does not create an ontology item. Write requests are not retried automatically.
    /// Qualified names are sent through their composite <c>name</c> values. Fabric validates
    /// the model, then completes and minimizes it. The returned model represents the exact committed
    /// version, not a later read. Failure to read a committed result does not undo the write.
    /// Result exceptions have <c>Data["OntologyModelWriteCommitted"]</c> set to <c>true</c>.
    /// Retry retrieving an LRO result, not the write.
    /// The ontology must support the public model API and expanded reads.
    /// </remarks>
    public virtual async Task<Operation<OntologyModel>> ReplaceOntologyModelAsync(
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

        Uri modelUri = BuildModelUri(workspaceId, ontologyId);
        Response response = await SendPostAsync(
            modelUri,
            SerializeReplaceRequest(model),
            cancellationToken).ConfigureAwait(false);
        var operation = new OntologyModelOperation(
            _getPipeline,
            modelUri,
            response,
            disposeCurrentResponseOnProtocolError: waitUntil == WaitUntil.Completed || response.Status == 200);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            await operation.WaitForCompletionAsync(cancellationToken).ConfigureAwait(false);
        }

        return operation;
    }

    // namespace and displayName are read-only projections of name; the service ignores them on write.
    private static string SerializeReplaceRequest(OntologyModel model)
    {
        JsonObject root = OntologyModelSerializer.SerializeToJsonObject(model);
        if (root["model"] is JsonObject definition)
        {
            foreach (string collection in new[] { "entities", "entityRelationships", "rules", "metrics" })
            {
                if (definition[collection] is not JsonArray items)
                {
                    continue;
                }

                foreach (JsonObject item in items.OfType<JsonObject>())
                {
                    item.Remove(JsonPropertyNames.Namespace);
                    item.Remove(JsonPropertyNames.DisplayName);
                }
            }
        }

        return root.ToJsonString(JsonNodeBackedModel.JsonOptions);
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

    internal static FabricOntologyClientOptions CreateFabricClientOptions(OntologyClientOptions source)
    {
        var options = new FabricOntologyClientOptions(ToFabricServiceVersion(source.Version))
        {
            Transport = source.Transport,
            RetryPolicy = source.RetryPolicy
        };
        CopyRetry(source.Retry, options.Retry);
        CopyDiagnostics(source.Diagnostics, options.Diagnostics);
        options.AddPolicy(
            new OntologyTelemetryPolicy(options.Diagnostics.ApplicationId),
            HttpPipelinePosition.PerCall);
        foreach ((HttpPipelinePolicy policy, HttpPipelinePosition position) in source.CustomPolicies)
        {
            options.AddPolicy(policy, position);
        }

        return options;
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

    private static string GetApiVersion(OntologyClientOptions.ServiceVersion version)
    {
        return version switch
        {
            OntologyClientOptions.ServiceVersion.V1 => "v1",
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported service version.")
        };
    }

    private static FabricOntologyClientOptions.ServiceVersion ToFabricServiceVersion(
        OntologyClientOptions.ServiceVersion version)
    {
        return version switch
        {
            OntologyClientOptions.ServiceVersion.V1 => FabricOntologyClientOptions.ServiceVersion.V1,
            _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Unsupported service version.")
        };
    }

    private static Uri GetVersionedEndpoint(Uri endpoint, string apiVersion)
    {
        return new Uri(endpoint.ToString().TrimEnd('/') + "/" + apiVersion);
    }

    private static FabricCreateOntologyRequest BuildCreateRequest(
        string displayName,
        CreateOntologyOptions? options)
    {
        return new FabricCreateOntologyRequest(displayName)
        {
            Description = options?.Description,
            SensitivityLabelSettings = ToFabricSensitivityLabelSettings(options?.SensitivityLabelSettings)
        };
    }

    private static FabricSensitivityLabelSettings? ToFabricSensitivityLabelSettings(
        OntologySensitivityLabelSettings? settings)
    {
        if (settings is null)
        {
            return null;
        }

        var result = new FabricSensitivityLabelSettings(settings.LabelId);
        if (!settings.ApplyStrategy.HasValue)
        {
            return result;
        }

        result.SensitivityLabelApplyStrategy = settings.ApplyStrategy.Value switch
        {
            OntologySensitivityLabelApplyStrategy.ApplyOrFail =>
                FabricSensitivityLabelApplyStrategy.ApplyOrFail,
            OntologySensitivityLabelApplyStrategy.Ignore =>
                FabricSensitivityLabelApplyStrategy.Ignore,
            _ => throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.ApplyStrategy,
                "Unsupported sensitivity label apply strategy.")
        };
        return result;
    }

    private static OntologyItem ToOntologyItem(FabricOntology ontology)
    {
        return new OntologyItem
        {
            Id = ontology.Id
                ?? throw new JsonException("The ontology item response did not contain an id."),
            WorkspaceId = ontology.WorkspaceId
                ?? throw new JsonException("The ontology item response did not contain a workspaceId."),
            FolderId = ontology.FolderId,
            DisplayName = ontology.DisplayName,
            Description = ontology.Description
        };
    }

    private static IEnumerable<OntologyItem> MapOntologyItems(FabricPageableResponse ontologies)
    {
        foreach (FabricOntology ontology in ontologies)
        {
            yield return ToOntologyItem(ontology);
        }
    }

    private static async IAsyncEnumerable<OntologyItem> MapOntologyItemsAsync(
        FabricAsyncPageableResponse ontologies,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (FabricOntology ontology in ontologies
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            yield return ToOntologyItem(ontology);
        }
    }

    private Uri BuildModelUri(Guid workspaceId, Guid ontologyId)
    {
        string route = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}/{1}/workspaces/{2:D}/ontologies/{3:D}/{4}",
            _endpoint.ToString().TrimEnd('/'),
            _apiVersion,
            workspaceId,
            ontologyId,
            ModelRouteSegment);
        return new Uri(route);
    }

    private Uri BuildExpandedModelUri(Guid workspaceId, Guid ontologyId) =>
        new Uri(BuildModelUri(workspaceId, ontologyId).AbsoluteUri + "?form=Expanded");

    private Response SendGet(Uri uri, CancellationToken cancellationToken)
    {
        using Request request = CreateRequest(_getPipeline, RequestMethod.Get, uri, content: null);
        Response response = _getPipeline.SendRequest(request, cancellationToken);
        ThrowIfError(response);
        return response;
    }

    private async Task<Response> SendGetAsync(Uri uri, CancellationToken cancellationToken)
    {
        using Request request = CreateRequest(_getPipeline, RequestMethod.Get, uri, content: null);
        Response response = await _getPipeline.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
        ThrowIfError(response);
        return response;
    }

    private Response SendPost(Uri uri, string json, CancellationToken cancellationToken)
    {
        using Request request = CreateRequest(_postPipeline, RequestMethod.Post, uri, json);
        Response response = _postPipeline.SendRequest(request, cancellationToken);
        ThrowIfError(response);
        return response;
    }

    private async Task<Response> SendPostAsync(Uri uri, string json, CancellationToken cancellationToken)
    {
        using Request request = CreateRequest(_postPipeline, RequestMethod.Post, uri, json);
        Response response = await _postPipeline.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
        ThrowIfError(response);
        return response;
    }

    private static Request CreateRequest(HttpPipeline pipeline, RequestMethod method, Uri uri, string? content)
    {
        Request request = pipeline.CreateRequest();
        request.Method = method;
        request.Uri.Reset(uri);
        if (content is not null)
        {
            request.Headers.SetValue("Content-Type", "application/json");
            request.Content = RequestContent.Create(content);
        }

        return request;
    }

    private static OntologyModel DeserializeResponse(Response response)
    {
        if (response.ContentStream is null)
        {
            throw new JsonException("The service response did not contain an ontology model.");
        }

        return OntologyModelSerializer.Deserialize(response.ContentStream);
    }

    private static Response<OntologyModel> CreateModelResponse(Response response)
    {
        try
        {
            return Response.FromValue(DeserializeResponse(response), response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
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
                    failure = CreateRequestFailedException(
                        response,
                        code.GetString(),
                        message,
                        requestId);
                }
            }
            catch (JsonException)
            {
                // Non-JSON or malformed errors retain Azure.Core's original status, body and headers.
            }

            throw failure;
        }
    }

    internal static RequestFailedException CreateRequestFailedException(
        Response response,
        string? code,
        string? message,
        string? requestId,
        Exception? innerException = null)
    {
        return new RequestFailedException(
            response,
            innerException,
            new FabricErrorDetailsParser(
                new ResponseError(code!, message ?? response.ReasonPhrase),
                requestId));
    }

    private sealed class OntologyTelemetryPolicy : HttpPipelineSynchronousPolicy
    {
        private readonly TelemetryDetails _telemetry;

        internal OntologyTelemetryPolicy(string? applicationId)
        {
            _telemetry = new TelemetryDetails(typeof(OntologyClient).Assembly, applicationId);
        }

        public override void OnSendingRequest(HttpMessage message)
        {
            // Let Azure.Core emit this SDK's identity instead of the delegated Fabric client's.
            _telemetry.Apply(message);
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
