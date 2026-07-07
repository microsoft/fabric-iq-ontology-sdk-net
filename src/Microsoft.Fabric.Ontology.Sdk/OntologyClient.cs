// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;
using Microsoft.Fabric.Ontology.Sdk.Tmsl;
using FabricCreateOntologyRequest = Microsoft.Fabric.Api.Ontology.Models.CreateOntologyRequest;
using FabricItemsClient = Microsoft.Fabric.Api.Ontology.ItemsClient;
using FabricOntology = Microsoft.Fabric.Api.Ontology.Models.Ontology;
using FabricOntologyDefinition = Microsoft.Fabric.Api.Ontology.Models.OntologyDefinition;
using FabricOntologyDefinitionPart = Microsoft.Fabric.Api.Ontology.Models.OntologyDefinitionPart;
using FabricOntologyDefinitionResponse = Microsoft.Fabric.Api.Ontology.Models.OntologyDefinitionResponse;
using FabricPayloadType = Microsoft.Fabric.Api.Core.Models.PayloadType;
using FabricUpdateOntologyDefinitionRequest = Microsoft.Fabric.Api.Ontology.Models.UpdateOntologyDefinitionRequest;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Client for managing ontologies in Microsoft Fabric.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="OntologyClient"/> provides methods to list, create, delete, load, and update ontologies.
/// The SDK uses a mutable
/// in-memory model: load an ontology, mutate it via normal C# operations, then call
/// <see cref="UpdateOntologyAsync(string,string,Models.Ontology,CancellationToken)"/> to persist the updated definition.
/// </para>
/// <para>
/// All persistence operations use upsert semantics — the entire ontology definition is
/// replaced on update. The operation is idempotent when no in-memory changes have been made.
/// </para>
/// <para>
/// The client accepts an <see cref="TokenCredential"/> for authentication,
/// compatible with <c>DefaultAzureCredential</c> and other Azure.Identity credential types.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var credential = new DefaultAzureCredential();
/// var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);
///
/// var ontology = await client.GetOntologyAsync(workspaceId, itemId);
/// ontology.AddEntity(new OntologyEntity { Name = "Sensor", BackingTable = "Sensors" });
/// await client.UpdateOntologyAsync(workspaceId, itemId, ontology);
/// </code>
/// </example>
public class OntologyClient
{
    private readonly Uri _endpoint;
    private readonly TokenCredential _credential;
    private readonly OntologyClientOptions _options;
    private readonly FabricItemsClient _fabricClient;

    // The Fabric API path version segment used by this SDK release.
    // This must match the LatestVersion of Microsoft.Fabric.Api.Ontology.OntologyClientOptions.
    // When upgrading Microsoft.Fabric.Api, verify that OntologyClientOptions.ServiceVersion has
    // not introduced a new LatestVersion; if it has, update this constant accordingly.
    // The unit test FabricApiVersion_Matches_Package_LatestVersion will fail to flag this.
    internal const string FabricApiVersion = "v1";

    // The single item-definition part that carries the whole TMSL++ (ontology v2) document.
    private const string ModelBimPartPath = "model.bim";


    /// <summary>
    /// Initializes a new instance of the <see cref="OntologyClient"/> class.
    /// </summary>
    /// <param name="endpoint">The Fabric API base endpoint URI (e.g., <c>https://api.fabric.microsoft.com</c>). Do not include the API version segment; the client manages versioning internally.</param>
    /// <param name="credential">The token credential used to authenticate requests.</param>
    /// <param name="options">Optional client configuration options.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="endpoint"/> or <paramref name="credential"/> is <c>null</c>.
    /// </exception>
    public OntologyClient(Uri endpoint, TokenCredential credential, OntologyClientOptions? options = null)
    {
        _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        _credential = credential ?? throw new ArgumentNullException(nameof(credential));
        _options = options ?? new OntologyClientOptions();

        _fabricClient = new FabricItemsClient(credential, GetVersionedEndpoint(_endpoint), CreateFabricClientOptions(_options));
    }

    /// <summary>
    /// Protected parameterless constructor for mocking.
    /// </summary>
    protected OntologyClient()
    {
        _endpoint = null!;
        _credential = null!;
        _options = null!;
        _fabricClient = null!;
    }

    private static Uri GetVersionedEndpoint(Uri baseEndpoint)
    {
        var baseString = baseEndpoint.ToString().TrimEnd('/');
        return new Uri($"{baseString}/{FabricApiVersion}");
    }

    private static Microsoft.Fabric.Api.Ontology.OntologyClientOptions CreateFabricClientOptions(OntologyClientOptions options)
    {
        var fabricOptions = new Microsoft.Fabric.Api.Ontology.OntologyClientOptions();

        // Forward standard Azure.Core.ClientOptions settings so configuration behaves consistently.
        fabricOptions.Transport = options.Transport;

        // Copy retry options
        if (options.Retry != null && fabricOptions.Retry != null)
        {
            fabricOptions.Retry.Mode = options.Retry.Mode;
            fabricOptions.Retry.MaxRetries = options.Retry.MaxRetries;
            fabricOptions.Retry.Delay = options.Retry.Delay;
            fabricOptions.Retry.MaxDelay = options.Retry.MaxDelay;
            fabricOptions.Retry.NetworkTimeout = options.Retry.NetworkTimeout;
        }

        // Copy diagnostics options
        if (options.Diagnostics != null && fabricOptions.Diagnostics != null)
        {
            fabricOptions.Diagnostics.IsLoggingEnabled = options.Diagnostics.IsLoggingEnabled;
            fabricOptions.Diagnostics.IsTelemetryEnabled = options.Diagnostics.IsTelemetryEnabled;
            fabricOptions.Diagnostics.IsDistributedTracingEnabled = options.Diagnostics.IsDistributedTracingEnabled;

            fabricOptions.Diagnostics.LoggedHeaderNames.Clear();
            foreach (var name in options.Diagnostics.LoggedHeaderNames)
            {
                fabricOptions.Diagnostics.LoggedHeaderNames.Add(name);
            }

            fabricOptions.Diagnostics.LoggedQueryParameters.Clear();
            foreach (var parameter in options.Diagnostics.LoggedQueryParameters)
            {
                fabricOptions.Diagnostics.LoggedQueryParameters.Add(parameter);
            }
        }

        // Forward custom pipeline policies added via AddPolicy().
        foreach (var (policy, position) in options.CustomPolicies)
        {
            fabricOptions.AddPolicy(policy, position);
        }

        return fabricOptions;
    }

    /// <summary>
    /// Gets the endpoint URI used by this client.
    /// </summary>
    public virtual Uri Endpoint => _endpoint;

    /// <summary>
    /// Returns lightweight ontology references for a workspace.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>The list of ontology references.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> is <c>null</c> or empty.</exception>
    public virtual async Task<IReadOnlyList<OntologyReference>> ListOntologiesAsync(
        string workspaceId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));

        var items = new List<OntologyReference>();

        await foreach (FabricOntology ontology in _fabricClient.ListOntologiesAsync(
            Guid.Parse(workspaceId),
            recursive: null,
            rootFolderId: null,
            continuationToken: null,
            cancellationToken: cancellationToken))
        {
            items.Add(ToOntologyReference(ontology));
        }

        return items;
    }

    /// <summary>
    /// Returns lightweight ontology references for a workspace.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>The list of ontology references.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> is <c>null</c> or empty.</exception>
    public virtual IReadOnlyList<OntologyReference> ListOntologies(
        string workspaceId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));

        var items = new List<OntologyReference>();

        foreach (FabricOntology ontology in _fabricClient.ListOntologies(
            Guid.Parse(workspaceId),
            recursive: null,
            rootFolderId: null,
            continuationToken: null,
            cancellationToken: cancellationToken))
        {
            items.Add(ToOntologyReference(ontology));
        }

        return items;
    }

    /// <summary>
    /// Creates a new ontology in the specified workspace.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="displayName">The ontology display name.</param>
    /// <param name="options">Optional ontology create settings.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A response containing the created ontology reference.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="displayName"/> is <c>null</c> or empty.</exception>
    public virtual async Task<Response<OntologyReference>> CreateOntologyAsync(
        string workspaceId,
        string displayName,
        CreateOntologyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(displayName, nameof(displayName));

        options ??= new CreateOntologyOptions();
        FabricCreateOntologyRequest request = BuildCreateRequest(displayName, options);

        Response<FabricOntology> response = await _fabricClient.CreateOntologyAsync(
            Guid.Parse(workspaceId),
            request,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return Response.FromValue(ToOntologyReference(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Creates a new ontology in the specified workspace.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="displayName">The ontology display name.</param>
    /// <param name="options">Optional ontology create settings.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A response containing the created ontology reference.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="displayName"/> is <c>null</c> or empty.</exception>
    public virtual Response<OntologyReference> CreateOntology(
        string workspaceId,
        string displayName,
        CreateOntologyOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(displayName, nameof(displayName));

        options ??= new CreateOntologyOptions();
        FabricCreateOntologyRequest request = BuildCreateRequest(displayName, options);

        Response<FabricOntology> response = _fabricClient.CreateOntology(
            Guid.Parse(workspaceId),
            request,
            cancellationToken: cancellationToken);

        return Response.FromValue(ToOntologyReference(response.Value), response.GetRawResponse());
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.</exception>
    public virtual async Task<Response> DeleteOntologyAsync(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        return await _fabricClient.DeleteOntologyAsync(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.</exception>
    public virtual Response DeleteOntology(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        return _fabricClient.DeleteOntology(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontology">The ontology to delete.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontology"/> is <c>null</c> or empty.</exception>
    public virtual Task<Response> DeleteOntologyAsync(
        string workspaceId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        string ontologyId = ontology.Id ?? throw new ArgumentException("Ontology Id cannot be null.", nameof(ontology));
        ValidateRequiredParameter(ontologyId, nameof(ontology.Id));
        return DeleteOntologyAsync(workspaceId, ontologyId, cancellationToken);
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyReference">The ontology reference to delete.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontologyReference"/> is <c>null</c> or empty.</exception>
    public virtual Task<Response> DeleteOntologyAsync(
        string workspaceId,
        OntologyReference ontologyReference,
        CancellationToken cancellationToken = default)
    {
        if (ontologyReference is null)
        {
            throw new ArgumentNullException(nameof(ontologyReference));
        }

        string ontologyId = ontologyReference.Id ?? throw new ArgumentException("Ontology reference Id cannot be null.", nameof(ontologyReference));
        ValidateRequiredParameter(ontologyId, nameof(ontologyReference.Id));
        return DeleteOntologyAsync(workspaceId, ontologyId, cancellationToken);
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontology">The ontology to delete.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontology"/> is <c>null</c> or empty.</exception>
    public virtual Response DeleteOntology(
        string workspaceId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        string ontologyId = ontology.Id ?? throw new ArgumentException("Ontology Id cannot be null.", nameof(ontology));
        ValidateRequiredParameter(ontologyId, nameof(ontology.Id));
        return DeleteOntology(workspaceId, ontologyId, cancellationToken);
    }

    /// <summary>
    /// Deletes an ontology.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontologyReference">The ontology reference to delete.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontologyReference"/> is <c>null</c> or empty.</exception>
    public virtual Response DeleteOntology(
        string workspaceId,
        OntologyReference ontologyReference,
        CancellationToken cancellationToken = default)
    {
        if (ontologyReference is null)
        {
            throw new ArgumentNullException(nameof(ontologyReference));
        }

        string ontologyId = ontologyReference.Id ?? throw new ArgumentException("Ontology reference Id cannot be null.", nameof(ontologyReference));
        ValidateRequiredParameter(ontologyId, nameof(ontologyReference.Id));
        return DeleteOntology(workspaceId, ontologyId, cancellationToken);
    }

    /// <summary>
    /// Retrieves a full ontology definition for the specified workspace and item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response{T}"/> containing the <see cref="Models.Ontology"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    public virtual async Task<Response<Models.Ontology>> GetOntologyAsync(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        Response<FabricOntologyDefinitionResponse> response = await _fabricClient.GetOntologyDefinitionAsync(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            cancellationToken: cancellationToken).ConfigureAwait(false);

        Models.Ontology ontology = DeserializeFromFabricParts(response.Value.Definition.Parts);
        ontology.Id ??= itemId;
        return Response.FromValue(ontology, response.GetRawResponse());
    }

    /// <summary>
    /// Retrieves the ontology definition for the specified workspace and item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response{T}"/> containing the <see cref="Models.Ontology"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    public virtual Response<Models.Ontology> GetOntology(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        Response<FabricOntologyDefinitionResponse> response = _fabricClient.GetOntologyDefinition(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            cancellationToken: cancellationToken);

        Models.Ontology ontology = DeserializeFromFabricParts(response.Value.Definition.Parts);
        ontology.Id ??= itemId;
        return Response.FromValue(ontology, response.GetRawResponse());
    }


    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="ontology">The ontology to update.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/>, <paramref name="itemId"/>, or <paramref name="ontology"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    /// <remarks>
    /// This method uses upsert semantics — the entire ontology definition is replaced.
    /// The operation is idempotent when no in-memory changes have been made.
    /// Validation is performed server-side; invalid definitions will result in a <see cref="RequestFailedException"/>.
    /// </remarks>
    public virtual async Task<Response> UpdateOntologyAsync(
        string workspaceId,
        string itemId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        FabricUpdateOntologyDefinitionRequest request = BuildUpdateRequest(ontology);
        Response response = await _fabricClient.UpdateOntologyDefinitionAsync(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            request,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        return response;
    }

    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontology">The ontology to update.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontology"/> is <c>null</c> or empty.</exception>
    public virtual Task<Response> UpdateOntologyAsync(
        string workspaceId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        string ontologyId = ontology.Id ?? throw new ArgumentException("Ontology Id cannot be null.", nameof(ontology));
        ValidateRequiredParameter(ontologyId, nameof(ontology.Id));
        return UpdateOntologyAsync(workspaceId, ontologyId, ontology, cancellationToken);
    }

    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="ontology">The ontology to update.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/>, <paramref name="itemId"/>, or <paramref name="ontology"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    /// <remarks>
    /// This method uses upsert semantics — the entire ontology definition is replaced.
    /// The operation is idempotent when no in-memory changes have been made.
    /// Validation is performed server-side; invalid definitions will result in a <see cref="RequestFailedException"/>.
    /// </remarks>
    public virtual Response UpdateOntology(
        string workspaceId,
        string itemId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        FabricUpdateOntologyDefinitionRequest request = BuildUpdateRequest(ontology);
        Response response = _fabricClient.UpdateOntologyDefinition(
            Guid.Parse(workspaceId),
            Guid.Parse(itemId),
            request,
            cancellationToken: cancellationToken);

        return response;
    }

    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="ontology">The ontology to update.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="workspaceId"/> or <paramref name="ontology"/> is <c>null</c> or empty.</exception>
    public virtual Response UpdateOntology(
        string workspaceId,
        Models.Ontology ontology,
        CancellationToken cancellationToken = default)
    {
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        string ontologyId = ontology.Id ?? throw new ArgumentException("Ontology Id cannot be null.", nameof(ontology));
        ValidateRequiredParameter(ontologyId, nameof(ontology.Id));
        return UpdateOntology(workspaceId, ontologyId, ontology, cancellationToken);
    }

    // ─── Fabric SDK integration ──────────────────────────────────────────────

    internal static FabricCreateOntologyRequest BuildCreateRequest(string displayName, CreateOntologyOptions options)
    {
        var request = new FabricCreateOntologyRequest(displayName)
        {
            Description = options.Description
        };

        if (options.Definition != null)
        {
            request.Definition = BuildUpdateRequest(options.Definition).Definition;
        }

        return request;
    }

    /// <summary>
    /// Builds an <see cref="FabricUpdateOntologyDefinitionRequest"/> from an <see cref="Models.Ontology"/>.
    /// </summary>
    internal static FabricUpdateOntologyDefinitionRequest BuildUpdateRequest(Models.Ontology definition)
    {
        var fabricParts = new List<FabricOntologyDefinitionPart>();

        // .platform — item metadata (display name + item type).
        var platformObj = new { metadata = new { type = "Ontology", displayName = definition.DisplayName ?? string.Empty } };
        fabricParts.Add(CreateFabricPart(".platform", JsonSerializer.Serialize(platformObj, OntologyJsonHelper.JsonOptions)));

        // model.bim — the single canonical TMSL++ (ontology v2) document. The ergonomic model is
        // merged back onto the originally decoded document (when present) so server-managed lineage
        // tags and not-yet-modeled TMSL members are preserved across load/modify/save.
        TmslDocument document = OntologyTmslMapper.ToDocument(definition);
        string modelBim = TmslPlusPlusCodec.Instance.Encode(document);
        fabricParts.Add(CreateFabricPart(ModelBimPartPath, modelBim));

        var fabricDefinition = new FabricOntologyDefinition(fabricParts);
        return new FabricUpdateOntologyDefinitionRequest(fabricDefinition);
    }

    private static FabricOntologyDefinitionPart CreateFabricPart(string path, string json)
    {
        string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return new FabricOntologyDefinitionPart(path, base64, FabricPayloadType.InlineBase64);
    }

    /// <summary>
    /// Deserializes Fabric SDK definition parts into an <see cref="Models.Ontology"/>.
    /// </summary>
    internal static Models.Ontology DeserializeFromFabricParts(IList<FabricOntologyDefinitionPart> fabricParts)
    {
        var definition = new Models.Ontology();
        string? platformJson = null;
        string? modelBimJson = null;

        foreach (FabricOntologyDefinitionPart part in fabricParts)
        {
            string path = part.Path;
            string? payload = part.Payload;

            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(payload))
            {
                continue;
            }

            string json = DecodeBase64(payload!);

            if (path == ".platform")
            {
                platformJson = json;
            }
            else if (string.Equals(path, ModelBimPartPath, StringComparison.Ordinal))
            {
                modelBimJson = json;
            }
        }

        if (modelBimJson is not null)
        {
            TmslDocument document = TmslPlusPlusCodec.Instance.Decode(modelBimJson);
            definition = OntologyTmslMapper.ToOntology(document);
        }

        if (platformJson is not null)
        {
            DeserializePlatform(platformJson, definition);
        }

        return definition;
    }

    private static void DeserializePlatform(string json, Models.Ontology definition)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (root.TryGetProperty("metadata", out JsonElement metadataElement))
        {
            if (metadataElement.TryGetProperty("displayName", out JsonElement displayNameElement))
            {
                definition.DisplayName = displayNameElement.GetString();
            }
        }
    }


    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static OntologyReference ToOntologyReference(FabricOntology ontology)
    {
        return new OntologyReference
        {
            Id = ontology.Id?.ToString("D"),
            DisplayName = ontology.DisplayName,
            Description = ontology.Description,
            WorkspaceId = ontology.WorkspaceId?.ToString("D"),
            FolderId = ontology.FolderId?.ToString("D")
        };
    }

    private static string DecodeBase64(string base64)
    {
        byte[] bytes = Convert.FromBase64String(base64);
        return Encoding.UTF8.GetString(bytes);
    }

    private static void ValidateRequiredParameter(string value, string paramName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentNullException(paramName);
        }
    }
}
