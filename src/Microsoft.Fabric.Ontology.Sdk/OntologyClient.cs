// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;
using FabricCreateOntologyRequest = Microsoft.Fabric.Api.Ontology.Models.CreateOntologyRequest;
using FabricItemsClient = Microsoft.Fabric.Api.Ontology.ItemsClient;
using FabricOntology = Microsoft.Fabric.Api.Ontology.Models.Ontology;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Client for Fabric ontology items and their TMSL++ definitions.
/// </summary>
public class OntologyClient
{
    internal const string FabricApiVersion = "v1";
    internal const string DefinitionRouteSegment = "__private/definition";
    private const string FabricScope = "https://api.fabric.microsoft.com/.default";

    private readonly Uri _endpoint;
    private readonly FabricItemsClient _fabricClient;
    private readonly HttpPipeline _getPipeline;
    private readonly HttpPipeline _postPipeline;

    /// <summary>
    /// Initializes a new client.
    /// </summary>
    public OntologyClient(Uri endpoint, TokenCredential credential, OntologyClientOptions? options = null)
    {
        _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        if (credential is null)
        {
            throw new ArgumentNullException(nameof(credential));
        }

        options ??= new OntologyClientOptions();
        _fabricClient = new FabricItemsClient(
            credential,
            GetVersionedEndpoint(endpoint),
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
    public virtual Pageable<OntologyItem> ListOntologies(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return new OntologyItemPageable(this, workspaceId, cancellationToken);
    }

    /// <summary>
    /// Lists ontology item metadata asynchronously.
    /// </summary>
    public virtual AsyncPageable<OntologyItem> ListOntologiesAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return new OntologyItemAsyncPageable(this, workspaceId, cancellationToken);
    }

    /// <summary>
    /// Gets ontology item metadata.
    /// </summary>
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
    /// Creates ontology item metadata.
    /// </summary>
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
            BuildCreateRequest(displayName, options ?? new CreateOntologyOptions()),
            cancellationToken);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Creates ontology item metadata asynchronously.
    /// </summary>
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
            BuildCreateRequest(displayName, options ?? new CreateOntologyOptions()),
            cancellationToken).ConfigureAwait(false);
        return Response.FromValue(ToOntologyItem(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Deletes an ontology item.
    /// </summary>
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
    public virtual async Task<Response> DeleteOntologyAsync(
        Guid workspaceId,
        Guid ontologyId,
        CancellationToken cancellationToken = default)
    {
        return await _fabricClient.DeleteOntologyAsync(workspaceId, ontologyId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the canonical ontology definition.
    /// </summary>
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
    /// Gets the canonical ontology definition asynchronously.
    /// </summary>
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
    /// Replaces an ontology definition and optionally waits for the committed canonical model.
    /// </summary>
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
            OntologyModelSerializer.Serialize(model),
            cancellationToken);
        var operation = new OntologyModelOperation(_getPipeline, definitionUri, response);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            operation.WaitForCompletion(cancellationToken);
        }

        return operation;
    }

    /// <summary>
    /// Replaces an ontology definition asynchronously and optionally waits for the committed canonical model.
    /// </summary>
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
            OntologyModelSerializer.Serialize(model),
            cancellationToken).ConfigureAwait(false);
        var operation = new OntologyModelOperation(_getPipeline, definitionUri, response);
        if (waitUntil == WaitUntil.Completed && !operation.HasCompleted)
        {
            await operation.WaitForCompletionAsync(cancellationToken).ConfigureAwait(false);
        }

        return operation;
    }

    internal static FabricCreateOntologyRequest BuildCreateRequest(string displayName, CreateOntologyOptions options)
    {
        return new FabricCreateOntologyRequest(displayName)
        {
            Description = options.Description
        };
    }

    internal static Microsoft.Fabric.Api.Ontology.OntologyClientOptions CreateFabricClientOptions(
        OntologyClientOptions options)
    {
        var fabricOptions = new Microsoft.Fabric.Api.Ontology.OntologyClientOptions
        {
            Transport = options.Transport
        };

        CopyRetry(options.Retry, fabricOptions.Retry);
        CopyDiagnostics(options.Diagnostics, fabricOptions.Diagnostics, disableContentLogging: false);
        foreach ((HttpPipelinePolicy policy, HttpPipelinePosition position) in options.CustomPolicies)
        {
            fabricOptions.AddPolicy(policy, position);
        }

        return fabricOptions;
    }

    private static HttpPipeline BuildDefinitionPipeline(
        OntologyClientOptions source,
        TokenCredential credential,
        bool allowRetries)
    {
        var options = new OntologyClientOptions
        {
            Transport = source.Transport
        };
        CopyRetry(source.Retry, options.Retry);
        if (!allowRetries)
        {
            options.Retry.MaxRetries = 0;
        }

        CopyDiagnostics(source.Diagnostics, options.Diagnostics, disableContentLogging: true);
        foreach ((HttpPipelinePolicy policy, HttpPipelinePosition position) in source.CustomPolicies)
        {
            options.AddPolicy(policy, position);
        }

        return HttpPipelineBuilder.Build(
            options,
            new HttpPipelinePolicy[] { new BearerTokenAuthenticationPolicy(credential, FabricScope) });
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
        DiagnosticsOptions target,
        bool disableContentLogging)
    {
        target.IsLoggingEnabled = source.IsLoggingEnabled;
        target.IsTelemetryEnabled = source.IsTelemetryEnabled;
        target.IsDistributedTracingEnabled = source.IsDistributedTracingEnabled;
        target.IsLoggingContentEnabled = disableContentLogging ? false : source.IsLoggingContentEnabled;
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

    private static Uri GetVersionedEndpoint(Uri endpoint)
    {
        return new Uri(endpoint.ToString().TrimEnd('/') + "/" + FabricApiVersion);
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

    private Uri BuildListUri(Guid workspaceId, string? continuationToken)
    {
        string route = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}/{1}/workspaces/{2:D}/ontologies",
            _endpoint.ToString().TrimEnd('/'),
            FabricApiVersion,
            workspaceId);
        return new Uri(
            continuationToken is null
                ? route
                : route + "?continuationToken=" + Uri.EscapeDataString(continuationToken));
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
            throw new RequestFailedException(response);
        }
    }

    private static OntologyItem ToOntologyItem(FabricOntology ontology)
    {
        return new OntologyItem
        {
            Id = ontology.Id ?? throw new JsonException("The ontology item response did not contain an id."),
            WorkspaceId = ontology.WorkspaceId
                ?? throw new JsonException("The ontology item response did not contain a workspaceId."),
            FolderId = ontology.FolderId,
            DisplayName = ontology.DisplayName,
            Description = ontology.Description
        };
    }

    private static OntologyItem ToOntologyItem(JsonObject ontology)
    {
        return new OntologyItem
        {
            Id = GetRequiredGuid(ontology, "id"),
            WorkspaceId = GetRequiredGuid(ontology, "workspaceId"),
            FolderId = GetOptionalGuid(ontology, "folderId"),
            DisplayName = GetOptionalString(ontology, "displayName"),
            Description = GetOptionalString(ontology, "description")
        };
    }

    private static OntologyItemPage ReadOntologyItemPage(Response response)
    {
        if (response.ContentStream is null)
        {
            throw new JsonException("The ontology list response did not contain JSON.");
        }

        JsonNode? root = JsonNode.Parse(response.ContentStream);
        if (root is not JsonObject rootObject || rootObject["value"] is not JsonArray value)
        {
            throw new JsonException("The ontology list response did not contain a value array.");
        }

        IReadOnlyList<OntologyItem> items = value
            .OfType<JsonObject>()
            .Select(ToOntologyItem)
            .ToArray();
        return new OntologyItemPage(
            items,
            GetOptionalString(rootObject, "continuationToken"),
            GetOptionalString(rootObject, "continuationUri"));
    }

    private static Guid GetRequiredGuid(JsonObject value, string propertyName)
    {
        string? text = GetOptionalString(value, propertyName);
        return Guid.TryParse(text, out Guid result)
            ? result
            : throw new JsonException("The ontology item response did not contain a valid " + propertyName + ".");
    }

    private static Guid? GetOptionalGuid(JsonObject value, string propertyName)
    {
        string? text = GetOptionalString(value, propertyName);
        return Guid.TryParse(text, out Guid result) ? result : null;
    }

    private static string? GetOptionalString(JsonObject value, string propertyName)
    {
        return value[propertyName] is JsonValue property
            && property.TryGetValue(out string? result)
            ? result
            : null;
    }

    private sealed class OntologyItemPageable : Pageable<OntologyItem>
    {
        private readonly OntologyClient _client;
        private readonly Guid _workspaceId;
        private readonly CancellationToken _cancellationToken;

        internal OntologyItemPageable(
            OntologyClient client,
            Guid workspaceId,
            CancellationToken cancellationToken)
        {
            _client = client;
            _workspaceId = workspaceId;
            _cancellationToken = cancellationToken;
        }

        public override IEnumerable<Page<OntologyItem>> AsPages(
            string? continuationToken = null,
            int? pageSizeHint = null)
        {
            Uri uri = _client.BuildListUri(_workspaceId, continuationToken);
            while (true)
            {
                Response response = _client.SendGet(uri, _cancellationToken);
                OntologyItemPage page = ReadOntologyItemPage(response);
                yield return Page<OntologyItem>.FromValues(page.Values, page.ContinuationToken, response);
                if (page.ContinuationToken is null)
                {
                    yield break;
                }

                uri = page.ContinuationUri is not null
                    ? new Uri(page.ContinuationUri, UriKind.Absolute)
                    : _client.BuildListUri(_workspaceId, page.ContinuationToken);
            }
        }
    }

    private sealed class OntologyItemAsyncPageable : AsyncPageable<OntologyItem>
    {
        private readonly OntologyClient _client;
        private readonly Guid _workspaceId;

        internal OntologyItemAsyncPageable(
            OntologyClient client,
            Guid workspaceId,
            CancellationToken cancellationToken)
            : base(cancellationToken)
        {
            _client = client;
            _workspaceId = workspaceId;
        }

        public override async IAsyncEnumerable<Page<OntologyItem>> AsPages(
            string? continuationToken = null,
            int? pageSizeHint = null)
        {
            Uri uri = _client.BuildListUri(_workspaceId, continuationToken);
            while (true)
            {
                Response response = await _client.SendGetAsync(uri, CancellationToken).ConfigureAwait(false);
                OntologyItemPage page = ReadOntologyItemPage(response);
                yield return Page<OntologyItem>.FromValues(page.Values, page.ContinuationToken, response);
                if (page.ContinuationToken is null)
                {
                    yield break;
                }

                uri = page.ContinuationUri is not null
                    ? new Uri(page.ContinuationUri, UriKind.Absolute)
                    : _client.BuildListUri(_workspaceId, page.ContinuationToken);
            }
        }
    }

    private sealed class OntologyItemPage
    {
        internal OntologyItemPage(
            IReadOnlyList<OntologyItem> values,
            string? continuationToken,
            string? continuationUri)
        {
            Values = values;
            ContinuationToken = continuationToken;
            ContinuationUri = continuationUri;
        }

        internal IReadOnlyList<OntologyItem> Values { get; }

        internal string? ContinuationToken { get; }

        internal string? ContinuationUri { get; }
    }
}
