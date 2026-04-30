// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Globalization;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;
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
/// ontology.AddEntityType(new EntityType { Name = "Sensor" });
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

        // .platform
        var platformObj = new { metadata = new { type = "Ontology", displayName = definition.DisplayName ?? string.Empty } };
        fabricParts.Add(CreateFabricPart(".platform", JsonSerializer.Serialize(platformObj, OntologyJsonHelper.JsonOptions)));

        // definition.json (empty)
        fabricParts.Add(CreateFabricPart("definition.json", JsonSerializer.Serialize(new object(), OntologyJsonHelper.JsonOptions)));

        // Entity types
        foreach (EntityType entityType in definition.EntityTypes)
        {
            string entityTypeIdStr = entityType.Id.ToString(CultureInfo.InvariantCulture);

            fabricParts.Add(CreateFabricPart($"EntityTypes/{entityTypeIdStr}/definition.json", SerializeEntityTypeDefinition(entityType)));

            foreach (DataBinding dataBinding in entityType.DataBindings)
            {
                string dataBindingId = dataBinding.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                fabricParts.Add(CreateFabricPart($"EntityTypes/{entityTypeIdStr}/DataBindings/{dataBindingId}.json", SerializeDataBinding(dataBinding)));
            }
        }

        // Relationship types
        foreach (RelationshipType relationshipType in definition.RelationshipTypes)
        {
            string relationshipTypeIdStr = relationshipType.Id.ToString(CultureInfo.InvariantCulture);

            fabricParts.Add(CreateFabricPart($"RelationshipTypes/{relationshipTypeIdStr}/definition.json", SerializeRelationshipTypeDefinition(relationshipType)));

            foreach (RelationshipDataBinding relationshipDataBinding in relationshipType.DataBindings)
            {
                string relationshipDataBindingId = relationshipDataBinding.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                fabricParts.Add(CreateFabricPart($"RelationshipTypes/{relationshipTypeIdStr}/Contextualizations/{relationshipDataBindingId}.json", SerializeRelationshipDataBinding(relationshipDataBinding)));
            }
        }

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

        // Temporary dictionaries to build nested structure
        var entityTypesById = new Dictionary<string, EntityType>();
        var relationshipTypesById = new Dictionary<string, RelationshipType>();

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
                DeserializePlatform(json, definition);
            }
            else if (path.StartsWith("EntityTypes/", StringComparison.Ordinal) && path.EndsWith("/definition.json", StringComparison.Ordinal))
            {
                string entityTypeIdStr = ExtractIdFromPath(path, "EntityTypes/", "/definition.json");
                EntityType entityType = DeserializeEntityType(json);
                entityTypesById[entityTypeIdStr] = entityType;
                definition.EntityTypes.Add(entityType);
            }
            else if (path.StartsWith("EntityTypes/", StringComparison.Ordinal) && path.IndexOf("/DataBindings/", StringComparison.Ordinal) >= 0)
            {
                string entityTypeIdStr = ExtractIdFromPath(path, "EntityTypes/", "/DataBindings/");
                DataBinding dataBinding = DeserializeDataBinding(json);

                if (entityTypesById.TryGetValue(entityTypeIdStr, out EntityType? ownerET))
                {
                    ownerET.DataBindings.Add(dataBinding);
                }
            }
            else if (path.StartsWith("RelationshipTypes/", StringComparison.Ordinal) && path.EndsWith("/definition.json", StringComparison.Ordinal))
            {
                string relTypeIdStr = ExtractIdFromPath(path, "RelationshipTypes/", "/definition.json");
                RelationshipType relType = DeserializeRelationshipType(json);
                relationshipTypesById[relTypeIdStr] = relType;
                definition.RelationshipTypes.Add(relType);
            }
            else if (path.StartsWith("RelationshipTypes/", StringComparison.Ordinal) && path.IndexOf("/Contextualizations/", StringComparison.Ordinal) >= 0)
            {
                string relTypeIdStr = ExtractIdFromPath(path, "RelationshipTypes/", "/Contextualizations/");
                RelationshipDataBinding relDataBinding = DeserializeRelationshipDataBinding(json);

                if (relationshipTypesById.TryGetValue(relTypeIdStr, out RelationshipType? ownerRT))
                {
                    ownerRT.DataBindings.Add(relDataBinding);
                }
            }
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

    private static EntityType DeserializeEntityType(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        var entityType = new EntityType();
        entityType.RawJson = json;

        if (root.TryGetProperty("id", out JsonElement idElement))
        {
            long? parsedId = OntologyJsonHelper.ParseBigIntId(idElement);
            if (parsedId.HasValue)
            {
                entityType.Id = parsedId.Value;
            }
        }

        if (root.TryGetProperty("name", out JsonElement nameElement))
        {
            entityType.Name = nameElement.GetString();
        }

        if (root.TryGetProperty("namespace", out JsonElement namespaceElement))
        {
            entityType.Namespace = namespaceElement.GetString() ?? "usertypes";
        }

        if (root.TryGetProperty("namespaceType", out JsonElement namespaceTypeElement))
        {
            entityType.NamespaceType = namespaceTypeElement.GetString() ?? "Custom";
        }

        if (root.TryGetProperty("visibility", out JsonElement visibilityElement))
        {
            entityType.Visibility = visibilityElement.GetString();
        }

        if (root.TryGetProperty("baseEntityTypeId", out JsonElement baseEntityTypeIdElement) && baseEntityTypeIdElement.ValueKind != JsonValueKind.Null)
        {
            entityType.BaseEntityTypeId = OntologyJsonHelper.ParseBigIntId(baseEntityTypeIdElement);
        }

        if (root.TryGetProperty("displayNamePropertyId", out JsonElement displayNamePropertyIdElement))
        {
            entityType.DisplayNamePropertyId = OntologyJsonHelper.ParseBigIntId(displayNamePropertyIdElement);
        }

        if (root.TryGetProperty("entityIdParts", out JsonElement entityIdPartsElement))
        {
            foreach (JsonElement part in entityIdPartsElement.EnumerateArray())
            {
                long? val = OntologyJsonHelper.ParseBigIntId(part);
                if (val.HasValue)
                {
                    entityType.EntityIdParts.Add(val.Value);
                }
            }
        }

        if (root.TryGetProperty("properties", out JsonElement propertiesElement))
        {
            foreach (JsonElement propertyElement in propertiesElement.EnumerateArray())
            {
                entityType.Properties.Add(DeserializeEntityTypeProperty(propertyElement));
            }
        }

        if (root.TryGetProperty("timeseriesProperties", out JsonElement timeseriesPropertiesElement))
        {
            foreach (JsonElement propertyElement in timeseriesPropertiesElement.EnumerateArray())
            {
                entityType.TimeSeriesProperties.Add(DeserializeEntityTypeProperty(propertyElement));
            }
        }

        return entityType;
    }

    private static EntityTypeProperty DeserializeEntityTypeProperty(JsonElement element)
    {
        var prop = new EntityTypeProperty();
        prop.RawJson = element.GetRawText();

        if (element.TryGetProperty("id", out JsonElement idElement))
        {
            long? parsedId = OntologyJsonHelper.ParseBigIntId(idElement);
            if (parsedId.HasValue)
            {
                prop.Id = parsedId.Value;
            }
        }

        if (element.TryGetProperty("name", out JsonElement nameElement))
        {
            prop.Name = nameElement.GetString();
        }

        if (element.TryGetProperty("valueType", out JsonElement valueTypeElement))
        {
            string? valueType = valueTypeElement.GetString();
            if (valueType != null)
            {
                prop.ValueType = new PropertyValueType(valueType);
            }
        }

        if (element.TryGetProperty("redefines", out JsonElement redefinesElement) && redefinesElement.ValueKind != JsonValueKind.Null)
        {
            long? redefinesId = OntologyJsonHelper.ParseBigIntId(redefinesElement);
            if (redefinesId.HasValue)
            {
                prop.Redefines = redefinesId.Value;
            }
        }

        if (element.TryGetProperty("baseTypeNamespaceType", out JsonElement baseTypeNamespaceTypeElement) && baseTypeNamespaceTypeElement.ValueKind != JsonValueKind.Null)
        {
            prop.BaseTypeNamespaceType = baseTypeNamespaceTypeElement.GetString();
        }

        return prop;
    }

    private static DataBinding DeserializeDataBinding(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        var binding = new DataBinding();
        binding.RawJson = json;

        if (root.TryGetProperty("id", out JsonElement idElement))
        {
            string? idStr = idElement.GetString();
            if (idStr != null && Guid.TryParse(idStr, out Guid guid))
            {
                binding.Id = guid;
            }
        }

        if (root.TryGetProperty("dataBindingConfiguration", out JsonElement dataBindingConfigElement))
        {
            binding.ConfigRawJson = dataBindingConfigElement.GetRawText();

            if (dataBindingConfigElement.TryGetProperty("dataBindingType", out JsonElement dataBindingTypeElement))
            {
                string? dataBindingType = dataBindingTypeElement.GetString();
                if (dataBindingType != null)
                {
                    binding.DataBindingType = new DataBindingType(dataBindingType);
                }
            }

            if (dataBindingConfigElement.TryGetProperty("timestampColumnName", out JsonElement timestampColumnNameElement))
            {
                binding.TimestampColumnName = timestampColumnNameElement.GetString();
            }

            if (dataBindingConfigElement.TryGetProperty("propertyBindings", out JsonElement propertyBindingsElement))
            {
                foreach (JsonElement propertyBindingElement in propertyBindingsElement.EnumerateArray())
                {
                    binding.PropertyBindings.Add(DeserializePropertyBinding(propertyBindingElement));
                }
            }

            if (dataBindingConfigElement.TryGetProperty("sourceTableProperties", out JsonElement sourceTablePropertiesElement))
            {
                binding.SourceTableProperties = DeserializeDataSourceProperties(sourceTablePropertiesElement);
            }
        }

        return binding;
    }

    private static RelationshipType DeserializeRelationshipType(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        var relType = new RelationshipType();
        relType.RawJson = json;

        if (root.TryGetProperty("id", out JsonElement idElement))
        {
            long? parsedId = OntologyJsonHelper.ParseBigIntId(idElement);
            if (parsedId.HasValue)
            {
                relType.Id = parsedId.Value;
            }
        }

        if (root.TryGetProperty("name", out JsonElement nameElement))
        {
            relType.Name = nameElement.GetString();
        }

        if (root.TryGetProperty("namespace", out JsonElement namespaceElement))
        {
            relType.Namespace = namespaceElement.GetString() ?? "usertypes";
        }

        if (root.TryGetProperty("namespaceType", out JsonElement namespaceTypeElement))
        {
            relType.NamespaceType = namespaceTypeElement.GetString() ?? "Custom";
        }

        if (root.TryGetProperty("source", out JsonElement sourceEndpointElement) && sourceEndpointElement.ValueKind == JsonValueKind.Object)
        {
            relType.SourceRawJson = sourceEndpointElement.GetRawText();
            if (sourceEndpointElement.TryGetProperty("entityTypeId", out JsonElement entityTypeIdElement))
            {
                relType.SourceEntityTypeId = OntologyJsonHelper.ParseBigIntId(entityTypeIdElement);
            }
        }

        if (root.TryGetProperty("target", out JsonElement targetEndpointElement) && targetEndpointElement.ValueKind == JsonValueKind.Object)
        {
            relType.TargetRawJson = targetEndpointElement.GetRawText();
            if (targetEndpointElement.TryGetProperty("entityTypeId", out JsonElement targetEntityTypeIdElement))
            {
                relType.TargetEntityTypeId = OntologyJsonHelper.ParseBigIntId(targetEntityTypeIdElement);
            }
        }

        return relType;
    }

    private static RelationshipDataBinding DeserializeRelationshipDataBinding(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        var binding = new RelationshipDataBinding();
        binding.RawJson = json;

        if (root.TryGetProperty("id", out JsonElement idElement))
        {
            string? idStr = idElement.GetString();
            if (idStr != null && Guid.TryParse(idStr, out Guid guid))
            {
                binding.Id = guid;
            }
        }

        if (root.TryGetProperty("dataBindingTable", out JsonElement dataBindingTableElement))
        {
            binding.DataSource = DeserializeLakehouseTableProperties(dataBindingTableElement);
        }

        if (root.TryGetProperty("sourceKeyRefBindings", out JsonElement sourceKeyRefBindingsElement))
        {
            foreach (JsonElement propertyBindingElement in sourceKeyRefBindingsElement.EnumerateArray())
            {
                binding.SourceKeyBindings.Add(DeserializePropertyBinding(propertyBindingElement));
            }
        }

        if (root.TryGetProperty("targetKeyRefBindings", out JsonElement targetKeyRefBindingsElement))
        {
            foreach (JsonElement propertyBindingElement in targetKeyRefBindingsElement.EnumerateArray())
            {
                binding.TargetKeyBindings.Add(DeserializePropertyBinding(propertyBindingElement));
            }
        }

        return binding;
    }

    private static PropertyBinding DeserializePropertyBinding(JsonElement element)
    {
        var pb = new PropertyBinding();
        pb.RawJson = element.GetRawText();

        if (element.TryGetProperty("sourceColumnName", out JsonElement sourceColumnNameElement))
        {
            pb.SourceColumnName = sourceColumnNameElement.GetString();
        }

        if (element.TryGetProperty("targetPropertyId", out JsonElement targetPropertyIdElement))
        {
            pb.TargetPropertyId = targetPropertyIdElement.GetString();
        }

        return pb;
    }

    private static DataSourceProperties DeserializeDataSourceProperties(JsonElement element)
    {
        string? sourceType = null;
        if (element.TryGetProperty("sourceType", out JsonElement sourceTypeElement))
        {
            sourceType = sourceTypeElement.GetString();
        }

        if (sourceType == "KustoTable")
        {
            return DeserializeEventhouseTableProperties(element);
        }

        // Default to Lakehouse
        return DeserializeLakehouseTableProperties(element);
    }

    private static LakehouseTableProperties DeserializeLakehouseTableProperties(JsonElement element)
    {
        var props = new LakehouseTableProperties();
        props.RawJson = element.GetRawText();

        if (element.TryGetProperty("workspaceId", out JsonElement workspaceIdElement))
        {
            string? workspaceIdStr = workspaceIdElement.GetString();
            if (workspaceIdStr != null && Guid.TryParse(workspaceIdStr, out Guid parsedGuid))
            {
                props.WorkspaceId = parsedGuid;
            }
        }

        if (element.TryGetProperty("itemId", out JsonElement itemIdElement))
        {
            string? itemIdStr = itemIdElement.GetString();
            if (itemIdStr != null && Guid.TryParse(itemIdStr, out Guid parsedGuid))
            {
                props.ItemId = parsedGuid;
            }
        }

        if (element.TryGetProperty("sourceTableName", out JsonElement sourceTableNameElement))
        {
            props.SourceTableName = sourceTableNameElement.GetString();
        }

        if (element.TryGetProperty("sourceSchema", out JsonElement sourceSchemaElement))
        {
            props.SourceSchema = sourceSchemaElement.GetString();
        }

        return props;
    }

    private static EventhouseTableProperties DeserializeEventhouseTableProperties(JsonElement element)
    {
        var props = new EventhouseTableProperties();
        props.RawJson = element.GetRawText();

        if (element.TryGetProperty("workspaceId", out JsonElement workspaceIdElement))
        {
            string? workspaceIdStr = workspaceIdElement.GetString();
            if (workspaceIdStr != null && Guid.TryParse(workspaceIdStr, out Guid parsedGuid))
            {
                props.WorkspaceId = parsedGuid;
            }
        }

        if (element.TryGetProperty("itemId", out JsonElement itemIdElement))
        {
            string? itemIdStr = itemIdElement.GetString();
            if (itemIdStr != null && Guid.TryParse(itemIdStr, out Guid parsedGuid))
            {
                props.ItemId = parsedGuid;
            }
        }

        if (element.TryGetProperty("sourceTableName", out JsonElement sourceTableNameElement))
        {
            props.SourceTableName = sourceTableNameElement.GetString();
        }

        if (element.TryGetProperty("clusterUri", out JsonElement clusterUriElement))
        {
            props.ClusterUri = clusterUriElement.GetString();
        }

        if (element.TryGetProperty("databaseName", out JsonElement databaseNameElement))
        {
            props.DatabaseName = databaseNameElement.GetString();
        }

        return props;
    }

    // ─── Serialization helpers ────────────────────────────────────────────

    // Sets of known JSON property names for each model type, used to identify
    // which properties are "extra" (service-added) and must be preserved during round-trips.
    private static readonly HashSet<string> _knownEntityTypeDefinitionFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "namespace", "baseEntityTypeId", "name", "entityIdParts",
        "displayNamePropertyId", "namespaceType", "visibility", "properties", "timeseriesProperties"
    };

    private static readonly HashSet<string> _knownEntityTypePropertyFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "name", "redefines", "baseTypeNamespaceType", "valueType"
    };

    private static readonly HashSet<string> _knownDataBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "dataBindingConfiguration"
    };

    private static readonly HashSet<string> _knownDataBindingConfigFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "dataBindingType", "timestampColumnName", "propertyBindings", "sourceTableProperties"
    };

    private static readonly HashSet<string> _knownPropertyBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceColumnName", "targetPropertyId"
    };

    private static readonly HashSet<string> _knownLakehouseTablePropertiesFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceType", "workspaceId", "itemId", "sourceTableName", "sourceSchema"
    };

    private static readonly HashSet<string> _knownEventhouseTablePropertiesFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceType", "workspaceId", "itemId", "sourceTableName", "clusterUri", "databaseName"
    };

    private static readonly HashSet<string> _knownRelationshipTypeDefinitionFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "namespace", "id", "name", "namespaceType", "source", "target"
    };

    private static readonly HashSet<string> _knownRelationshipSourceTargetFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "entityTypeId"
    };

    private static readonly HashSet<string> _knownRelationshipDataBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "dataBindingTable", "sourceKeyRefBindings", "targetKeyRefBindings"
    };

    private static string SerializeEntityTypeDefinition(EntityType entityType)
    {
        JsonElement properties = OntologyJsonHelper.BuildJsonArray(entityType.Properties, SerializeEntityTypeProperty);
        JsonElement timeseriesProperties = OntologyJsonHelper.BuildJsonArray(entityType.TimeSeriesProperties, SerializeEntityTypeProperty);

        var entityIdParts = new List<string>();
        foreach (long id in entityType.EntityIdParts)
        {
            entityIdParts.Add(id.ToString(CultureInfo.InvariantCulture));
        }

        var knownModel = new
        {
            id = entityType.Id.ToString(CultureInfo.InvariantCulture),
            @namespace = entityType.Namespace,
            baseEntityTypeId = entityType.BaseEntityTypeId?.ToString(CultureInfo.InvariantCulture),
            name = entityType.Name,
            entityIdParts,
            displayNamePropertyId = entityType.DisplayNamePropertyId?.ToString(CultureInfo.InvariantCulture),
            namespaceType = entityType.NamespaceType,
            visibility = entityType.Visibility,
            properties,
            timeseriesProperties
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, entityType.RawJson, _knownEntityTypeDefinitionFields);
    }

    private static string SerializeEntityTypeProperty(EntityTypeProperty prop)
    {
        var knownModel = new
        {
            id = prop.Id.ToString(CultureInfo.InvariantCulture),
            name = prop.Name,
            redefines = prop.Redefines?.ToString(CultureInfo.InvariantCulture),
            baseTypeNamespaceType = prop.BaseTypeNamespaceType,
            valueType = prop.ValueType?.ToString()
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, prop.RawJson, _knownEntityTypePropertyFields);
    }

    private static string SerializeDataBinding(DataBinding dataBinding)
    {
        JsonElement propertyBindings = OntologyJsonHelper.BuildJsonArray(dataBinding.PropertyBindings, SerializePropertyBinding);

        object? sourceTablePropertiesEl = null;
        if (dataBinding.SourceTableProperties != null)
        {
            using var stpDoc = JsonDocument.Parse(SerializeDataSourceProperties(dataBinding.SourceTableProperties));
            sourceTablePropertiesEl = stpDoc.RootElement.Clone();
        }

        var configKnownModel = new
        {
            dataBindingType = dataBinding.DataBindingType?.ToString(),
            timestampColumnName = dataBinding.TimestampColumnName,
            propertyBindings,
            sourceTableProperties = sourceTablePropertiesEl
        };

        JsonElement configElement;
        using (var configDoc = JsonDocument.Parse(OntologyJsonHelper.MergeWithRaw(configKnownModel, dataBinding.ConfigRawJson, _knownDataBindingConfigFields)))
        {
            configElement = configDoc.RootElement.Clone();
        }

        var knownModel = new
        {
            id = dataBinding.Id?.ToString("D"),
            dataBindingConfiguration = configElement
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, dataBinding.RawJson, _knownDataBindingFields);
    }

    private static string SerializePropertyBinding(PropertyBinding propertyBinding)
    {
        var knownModel = new
        {
            sourceColumnName = propertyBinding.SourceColumnName,
            targetPropertyId = propertyBinding.TargetPropertyId
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, propertyBinding.RawJson, _knownPropertyBindingFields);
    }

    private static string SerializeDataSourceProperties(DataSourceProperties props)
    {
        switch (props)
        {
            case EventhouseTableProperties eventhouseTableProperties:
                var eventhouseModel = new
                {
                    sourceType = eventhouseTableProperties.SourceType,
                    workspaceId = eventhouseTableProperties.WorkspaceId?.ToString("D"),
                    itemId = eventhouseTableProperties.ItemId?.ToString("D"),
                    clusterUri = eventhouseTableProperties.ClusterUri,
                    databaseName = eventhouseTableProperties.DatabaseName,
                    sourceTableName = eventhouseTableProperties.SourceTableName
                };
                return OntologyJsonHelper.MergeWithRaw(eventhouseModel, props.RawJson, _knownEventhouseTablePropertiesFields);

            case LakehouseTableProperties lakehouseTableProperties:
                var lakehouseModel = new
                {
                    sourceType = lakehouseTableProperties.SourceType,
                    workspaceId = lakehouseTableProperties.WorkspaceId?.ToString("D"),
                    itemId = lakehouseTableProperties.ItemId?.ToString("D"),
                    sourceTableName = lakehouseTableProperties.SourceTableName,
                    sourceSchema = lakehouseTableProperties.SourceSchema
                };
                return OntologyJsonHelper.MergeWithRaw(lakehouseModel, props.RawJson, _knownLakehouseTablePropertiesFields);

            default:
                return "{}";
        }
    }

    private static string SerializeRelationshipTypeDefinition(RelationshipType relationshipType)
    {
        JsonElement sourceElement;
        using (var sourceDoc = JsonDocument.Parse(OntologyJsonHelper.MergeWithRaw(
            new { entityTypeId = relationshipType.SourceEntityTypeId?.ToString(CultureInfo.InvariantCulture) },
            relationshipType.SourceRawJson,
            _knownRelationshipSourceTargetFields)))
        {
            sourceElement = sourceDoc.RootElement.Clone();
        }

        JsonElement targetElement;
        using (var targetDoc = JsonDocument.Parse(OntologyJsonHelper.MergeWithRaw(
            new { entityTypeId = relationshipType.TargetEntityTypeId?.ToString(CultureInfo.InvariantCulture) },
            relationshipType.TargetRawJson,
            _knownRelationshipSourceTargetFields)))
        {
            targetElement = targetDoc.RootElement.Clone();
        }

        var knownModel = new
        {
            @namespace = relationshipType.Namespace,
            id = relationshipType.Id.ToString(CultureInfo.InvariantCulture),
            name = relationshipType.Name,
            namespaceType = relationshipType.NamespaceType,
            source = sourceElement,
            target = targetElement
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, relationshipType.RawJson, _knownRelationshipTypeDefinitionFields);
    }

    private static string SerializeRelationshipDataBinding(RelationshipDataBinding relationshipDataBinding)
    {
        JsonElement sourceKeyRefBindings = OntologyJsonHelper.BuildJsonArray(relationshipDataBinding.SourceKeyBindings, SerializePropertyBinding);
        JsonElement targetKeyRefBindings = OntologyJsonHelper.BuildJsonArray(relationshipDataBinding.TargetKeyBindings, SerializePropertyBinding);

        object? dataBindingTableElement = null;
        if (relationshipDataBinding.DataSource != null)
        {
            var lakehouseModel = new
            {
                workspaceId = relationshipDataBinding.DataSource.WorkspaceId?.ToString("D"),
                itemId = relationshipDataBinding.DataSource.ItemId?.ToString("D"),
                sourceTableName = relationshipDataBinding.DataSource.SourceTableName,
                sourceSchema = relationshipDataBinding.DataSource.SourceSchema,
                sourceType = relationshipDataBinding.DataSource.SourceType
            };
            using var tableDoc = JsonDocument.Parse(OntologyJsonHelper.MergeWithRaw(lakehouseModel, relationshipDataBinding.DataSource.RawJson, _knownLakehouseTablePropertiesFields));
            dataBindingTableElement = tableDoc.RootElement.Clone();
        }

        var knownModel = new
        {
            id = relationshipDataBinding.Id?.ToString("D"),
            dataBindingTable = dataBindingTableElement,
            sourceKeyRefBindings,
            targetKeyRefBindings
        };

        return OntologyJsonHelper.MergeWithRaw(knownModel, relationshipDataBinding.RawJson, _knownRelationshipDataBindingFields);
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

    private static string ExtractIdFromPath(string path, string prefix, string suffix)
    {
        int start = prefix.Length;
        int end = path.IndexOf(suffix, start, StringComparison.Ordinal);
        return end >= 0 ? path.Substring(start, end - start) : string.Empty;
    }

    private static void ValidateRequiredParameter(string value, string paramName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentNullException(paramName);
        }
    }
}
