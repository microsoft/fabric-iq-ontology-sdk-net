// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Globalization;
using System.IO;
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

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="OntologyClient"/> class.
    /// </summary>
    /// <param name="endpoint">The Fabric API endpoint URI (e.g., <c>https://api.fabric.microsoft.com</c>).</param>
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

        _fabricClient = new FabricItemsClient(credential, endpoint, CreateFabricClientOptions(_options));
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
        fabricParts.Add(CreateFabricPart(".platform", JsonSerializer.Serialize(platformObj, _jsonOptions)));

        // definition.json (empty)
        fabricParts.Add(CreateFabricPart("definition.json", JsonSerializer.Serialize(new object(), _jsonOptions)));

        // Entity types
        foreach (EntityType et in definition.EntityTypes)
        {
            string etIdStr = et.Id.ToString(CultureInfo.InvariantCulture);

            fabricParts.Add(CreateFabricPart($"EntityTypes/{etIdStr}/definition.json", SerializeEntityTypeDefinition(et)));

            foreach (DataBinding db in et.DataBindings)
            {
                string dbId = db.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                fabricParts.Add(CreateFabricPart($"EntityTypes/{etIdStr}/DataBindings/{dbId}.json", SerializeDataBinding(db)));
            }
        }

        // Relationship types
        foreach (RelationshipType rt in definition.RelationshipTypes)
        {
            string rtIdStr = rt.Id.ToString(CultureInfo.InvariantCulture);

            fabricParts.Add(CreateFabricPart($"RelationshipTypes/{rtIdStr}/definition.json", SerializeRelationshipTypeDefinition(rt)));

            foreach (RelationshipDataBinding rdb in rt.DataBindings)
            {
                string rdbId = rdb.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                fabricParts.Add(CreateFabricPart($"RelationshipTypes/{rtIdStr}/Contextualizations/{rdbId}.json", SerializeRelationshipDataBinding(rdb)));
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

        if (root.TryGetProperty("metadata", out JsonElement metadata))
        {
            if (metadata.TryGetProperty("displayName", out JsonElement dn))
            {
                definition.DisplayName = dn.GetString();
            }
        }
    }

    private static EntityType DeserializeEntityType(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var entityType = new EntityType();
        entityType.RawJson = json;

        if (e.TryGetProperty("id", out JsonElement idEl))
        {
            long? parsedId = ParseBigIntId(idEl);
            if (parsedId.HasValue)
            {
                entityType.Id = parsedId.Value;
            }
        }

        if (e.TryGetProperty("name", out JsonElement nameEl))
        {
            entityType.Name = nameEl.GetString();
        }

        if (e.TryGetProperty("namespace", out JsonElement nsEl))
        {
            entityType.Namespace = nsEl.GetString() ?? "usertypes";
        }

        if (e.TryGetProperty("namespaceType", out JsonElement nstEl))
        {
            entityType.NamespaceType = nstEl.GetString() ?? "Custom";
        }

        if (e.TryGetProperty("visibility", out JsonElement visEl))
        {
            entityType.Visibility = visEl.GetString();
        }

        if (e.TryGetProperty("baseEntityTypeId", out JsonElement baseEl) && baseEl.ValueKind != JsonValueKind.Null)
        {
            entityType.BaseEntityTypeId = ParseBigIntId(baseEl);
        }

        if (e.TryGetProperty("displayNamePropertyId", out JsonElement dnpEl))
        {
            entityType.DisplayNamePropertyId = ParseBigIntId(dnpEl);
        }

        if (e.TryGetProperty("entityIdParts", out JsonElement eipEl))
        {
            foreach (JsonElement part in eipEl.EnumerateArray())
            {
                long? val = ParseBigIntId(part);
                if (val.HasValue)
                {
                    entityType.EntityIdParts.Add(val.Value);
                }
            }
        }

        if (e.TryGetProperty("properties", out JsonElement propsEl))
        {
            foreach (JsonElement propEl in propsEl.EnumerateArray())
            {
                entityType.Properties.Add(DeserializeEntityTypeProperty(propEl));
            }
        }

        if (e.TryGetProperty("timeseriesProperties", out JsonElement tsPropsEl))
        {
            foreach (JsonElement propEl in tsPropsEl.EnumerateArray())
            {
                entityType.TimeSeriesProperties.Add(DeserializeEntityTypeProperty(propEl));
            }
        }

        return entityType;
    }

    private static EntityTypeProperty DeserializeEntityTypeProperty(JsonElement e)
    {
        var prop = new EntityTypeProperty();
        prop.RawJson = e.GetRawText();

        if (e.TryGetProperty("id", out JsonElement idEl))
        {
            long? parsedId = ParseBigIntId(idEl);
            if (parsedId.HasValue)
            {
                prop.Id = parsedId.Value;
            }
        }

        if (e.TryGetProperty("name", out JsonElement nameEl))
        {
            prop.Name = nameEl.GetString();
        }

        if (e.TryGetProperty("valueType", out JsonElement vtEl))
        {
            string? vt = vtEl.GetString();
            if (vt != null)
            {
                prop.ValueType = new PropertyValueType(vt);
            }
        }

        if (e.TryGetProperty("redefines", out JsonElement redEl) && redEl.ValueKind != JsonValueKind.Null)
        {
            long? redefinesId = ParseBigIntId(redEl);
            if (redefinesId.HasValue)
            {
                prop.Redefines = redefinesId.Value;
            }
        }

        if (e.TryGetProperty("baseTypeNamespaceType", out JsonElement btnstEl) && btnstEl.ValueKind != JsonValueKind.Null)
        {
            prop.BaseTypeNamespaceType = btnstEl.GetString();
        }

        return prop;
    }

    private static DataBinding DeserializeDataBinding(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var binding = new DataBinding();
        binding.RawJson = json;

        if (e.TryGetProperty("id", out JsonElement idEl))
        {
            string? idStr = idEl.GetString();
            if (idStr != null && Guid.TryParse(idStr, out Guid guid))
            {
                binding.Id = guid;
            }
        }

        if (e.TryGetProperty("dataBindingConfiguration", out JsonElement configEl))
        {
            binding.ConfigRawJson = configEl.GetRawText();

            if (configEl.TryGetProperty("dataBindingType", out JsonElement dbtEl))
            {
                string? dbt = dbtEl.GetString();
                if (dbt != null)
                {
                    binding.DataBindingType = new DataBindingType(dbt);
                }
            }

            if (configEl.TryGetProperty("timestampColumnName", out JsonElement tscnEl))
            {
                binding.TimestampColumnName = tscnEl.GetString();
            }

            if (configEl.TryGetProperty("propertyBindings", out JsonElement pbsEl))
            {
                foreach (JsonElement pbEl in pbsEl.EnumerateArray())
                {
                    binding.PropertyBindings.Add(DeserializePropertyBinding(pbEl));
                }
            }

            if (configEl.TryGetProperty("sourceTableProperties", out JsonElement stpEl))
            {
                binding.SourceTableProperties = DeserializeDataSourceProperties(stpEl);
            }
        }

        return binding;
    }

    private static RelationshipType DeserializeRelationshipType(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var relType = new RelationshipType();
        relType.RawJson = json;

        if (e.TryGetProperty("id", out JsonElement idEl))
        {
            long? parsedId = ParseBigIntId(idEl);
            if (parsedId.HasValue)
            {
                relType.Id = parsedId.Value;
            }
        }

        if (e.TryGetProperty("name", out JsonElement nameEl))
        {
            relType.Name = nameEl.GetString();
        }

        if (e.TryGetProperty("namespace", out JsonElement nsEl))
        {
            relType.Namespace = nsEl.GetString() ?? "usertypes";
        }

        if (e.TryGetProperty("namespaceType", out JsonElement nstEl))
        {
            relType.NamespaceType = nstEl.GetString() ?? "Custom";
        }

        if (e.TryGetProperty("source", out JsonElement srcEl) && srcEl.ValueKind == JsonValueKind.Object)
        {
            relType.SourceRawJson = srcEl.GetRawText();
            if (srcEl.TryGetProperty("entityTypeId", out JsonElement srcIdEl))
            {
                relType.SourceEntityTypeId = ParseBigIntId(srcIdEl);
            }
        }

        if (e.TryGetProperty("target", out JsonElement tgtEl) && tgtEl.ValueKind == JsonValueKind.Object)
        {
            relType.TargetRawJson = tgtEl.GetRawText();
            if (tgtEl.TryGetProperty("entityTypeId", out JsonElement tgtIdEl))
            {
                relType.TargetEntityTypeId = ParseBigIntId(tgtIdEl);
            }
        }

        return relType;
    }

    private static RelationshipDataBinding DeserializeRelationshipDataBinding(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var binding = new RelationshipDataBinding();
        binding.RawJson = json;

        if (e.TryGetProperty("id", out JsonElement idEl))
        {
            string? idStr = idEl.GetString();
            if (idStr != null && Guid.TryParse(idStr, out Guid guid))
            {
                binding.Id = guid;
            }
        }

        if (e.TryGetProperty("dataBindingTable", out JsonElement dbtEl))
        {
            binding.DataSource = DeserializeLakehouseTableProperties(dbtEl);
        }

        if (e.TryGetProperty("sourceKeyRefBindings", out JsonElement skrbEl))
        {
            foreach (JsonElement pbEl in skrbEl.EnumerateArray())
            {
                binding.SourceKeyBindings.Add(DeserializePropertyBinding(pbEl));
            }
        }

        if (e.TryGetProperty("targetKeyRefBindings", out JsonElement tkrbEl))
        {
            foreach (JsonElement pbEl in tkrbEl.EnumerateArray())
            {
                binding.TargetKeyBindings.Add(DeserializePropertyBinding(pbEl));
            }
        }

        return binding;
    }

    private static PropertyBinding DeserializePropertyBinding(JsonElement e)
    {
        var pb = new PropertyBinding();
        pb.RawJson = e.GetRawText();

        if (e.TryGetProperty("sourceColumnName", out JsonElement scnEl))
        {
            pb.SourceColumnName = scnEl.GetString();
        }

        if (e.TryGetProperty("targetPropertyId", out JsonElement tpiEl))
        {
            pb.TargetPropertyId = tpiEl.GetString();
        }

        return pb;
    }

    private static DataSourceProperties DeserializeDataSourceProperties(JsonElement e)
    {
        string? sourceType = null;
        if (e.TryGetProperty("sourceType", out JsonElement stEl))
        {
            sourceType = stEl.GetString();
        }

        if (sourceType == "KustoTable")
        {
            return DeserializeEventhouseTableProperties(e);
        }

        // Default to Lakehouse
        return DeserializeLakehouseTableProperties(e);
    }

    private static LakehouseTableProperties DeserializeLakehouseTableProperties(JsonElement e)
    {
        var props = new LakehouseTableProperties();
        props.RawJson = e.GetRawText();

        if (e.TryGetProperty("workspaceId", out JsonElement wsEl))
        {
            string? ws = wsEl.GetString();
            if (ws != null && Guid.TryParse(ws, out Guid g))
            {
                props.WorkspaceId = g;
            }
        }

        if (e.TryGetProperty("itemId", out JsonElement iEl))
        {
            string? id = iEl.GetString();
            if (id != null && Guid.TryParse(id, out Guid g))
            {
                props.ItemId = g;
            }
        }

        if (e.TryGetProperty("sourceTableName", out JsonElement stnEl))
        {
            props.SourceTableName = stnEl.GetString();
        }

        if (e.TryGetProperty("sourceSchema", out JsonElement ssEl))
        {
            props.SourceSchema = ssEl.GetString();
        }

        return props;
    }

    private static EventhouseTableProperties DeserializeEventhouseTableProperties(JsonElement e)
    {
        var props = new EventhouseTableProperties();
        props.RawJson = e.GetRawText();

        if (e.TryGetProperty("workspaceId", out JsonElement wsEl))
        {
            string? ws = wsEl.GetString();
            if (ws != null && Guid.TryParse(ws, out Guid g))
            {
                props.WorkspaceId = g;
            }
        }

        if (e.TryGetProperty("itemId", out JsonElement iEl))
        {
            string? id = iEl.GetString();
            if (id != null && Guid.TryParse(id, out Guid g))
            {
                props.ItemId = g;
            }
        }

        if (e.TryGetProperty("sourceTableName", out JsonElement stnEl))
        {
            props.SourceTableName = stnEl.GetString();
        }

        if (e.TryGetProperty("clusterUri", out JsonElement cuEl))
        {
            props.ClusterUri = cuEl.GetString();
        }

        if (e.TryGetProperty("databaseName", out JsonElement dnEl))
        {
            props.DatabaseName = dnEl.GetString();
        }

        return props;
    }

    // ─── Serialization helpers ────────────────────────────────────────────

    // Sets of known JSON property names for each model type, used to identify
    // which properties are "extra" (service-added) and must be preserved during round-trips.
    private static readonly HashSet<string> s_knownEntityTypeDefinitionFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "namespace", "baseEntityTypeId", "name", "entityIdParts",
        "displayNamePropertyId", "namespaceType", "visibility", "properties", "timeseriesProperties"
    };

    private static readonly HashSet<string> s_knownEntityTypePropertyFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "name", "redefines", "baseTypeNamespaceType", "valueType"
    };

    private static readonly HashSet<string> s_knownDataBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "dataBindingConfiguration"
    };

    private static readonly HashSet<string> s_knownDataBindingConfigFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "dataBindingType", "timestampColumnName", "propertyBindings", "sourceTableProperties"
    };

    private static readonly HashSet<string> s_knownPropertyBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceColumnName", "targetPropertyId"
    };

    private static readonly HashSet<string> s_knownLakehouseTablePropertiesFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceType", "workspaceId", "itemId", "sourceTableName", "sourceSchema"
    };

    private static readonly HashSet<string> s_knownEventhouseTablePropertiesFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "sourceType", "workspaceId", "itemId", "sourceTableName", "clusterUri", "databaseName"
    };

    private static readonly HashSet<string> s_knownRelationshipTypeDefinitionFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "namespace", "id", "name", "namespaceType", "source", "target"
    };

    private static readonly HashSet<string> s_knownRelationshipSourceTargetFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "entityTypeId"
    };

    private static readonly HashSet<string> s_knownRelationshipDataBindingFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "id", "dataBindingTable", "sourceKeyRefBindings", "targetKeyRefBindings"
    };

    private static string SerializeEntityTypeDefinition(EntityType et)
    {
        var ms = new MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();
        writer.WriteString("id", et.Id.ToString(CultureInfo.InvariantCulture));
        writer.WriteString("namespace", et.Namespace);
        if (et.BaseEntityTypeId.HasValue)
        {
            writer.WriteString("baseEntityTypeId", et.BaseEntityTypeId.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (et.Name != null)
        {
            writer.WriteString("name", et.Name);
        }

        writer.WriteStartArray("entityIdParts");
        foreach (long id in et.EntityIdParts)
        {
            writer.WriteStringValue(id.ToString(CultureInfo.InvariantCulture));
        }

        writer.WriteEndArray();

        if (et.DisplayNamePropertyId.HasValue)
        {
            writer.WriteString("displayNamePropertyId", et.DisplayNamePropertyId.Value.ToString(CultureInfo.InvariantCulture));
        }

        writer.WriteString("namespaceType", et.NamespaceType);
        if (et.Visibility != null)
        {
            writer.WriteString("visibility", et.Visibility);
        }

        writer.WriteStartArray("properties");
        foreach (EntityTypeProperty prop in et.Properties)
        {
            WriteEntityTypePropertyToWriter(writer, prop);
        }

        writer.WriteEndArray();

        writer.WriteStartArray("timeseriesProperties");
        foreach (EntityTypeProperty prop in et.TimeSeriesProperties)
        {
            WriteEntityTypePropertyToWriter(writer, prop);
        }

        writer.WriteEndArray();

        WriteUnknownPropertiesToWriter(writer, et.RawJson, s_knownEntityTypeDefinitionFields);

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void WriteEntityTypePropertyToWriter(Utf8JsonWriter writer, EntityTypeProperty prop)
    {
        writer.WriteStartObject();
        writer.WriteString("id", prop.Id.ToString(CultureInfo.InvariantCulture));
        if (prop.Name != null)
        {
            writer.WriteString("name", prop.Name);
        }

        if (prop.Redefines.HasValue)
        {
            writer.WriteString("redefines", prop.Redefines.Value.ToString(CultureInfo.InvariantCulture));
        }

        if (prop.BaseTypeNamespaceType != null)
        {
            writer.WriteString("baseTypeNamespaceType", prop.BaseTypeNamespaceType);
        }

        if (prop.ValueType != null)
        {
            writer.WriteString("valueType", prop.ValueType.ToString());
        }

        WriteUnknownPropertiesToWriter(writer, prop.RawJson, s_knownEntityTypePropertyFields);
        writer.WriteEndObject();
    }

    private static string SerializeDataBinding(DataBinding db)
    {
        var ms = new MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();
        if (db.Id.HasValue)
        {
            writer.WriteString("id", db.Id.Value.ToString("D"));
        }

        writer.WritePropertyName("dataBindingConfiguration");
        WriteDataBindingConfigToWriter(writer, db);

        WriteUnknownPropertiesToWriter(writer, db.RawJson, s_knownDataBindingFields);

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static void WriteDataBindingConfigToWriter(Utf8JsonWriter writer, DataBinding db)
    {
        writer.WriteStartObject();
        if (db.DataBindingType != null)
        {
            writer.WriteString("dataBindingType", db.DataBindingType.ToString());
        }

        if (db.TimestampColumnName != null)
        {
            writer.WriteString("timestampColumnName", db.TimestampColumnName);
        }

        writer.WriteStartArray("propertyBindings");
        foreach (PropertyBinding pb in db.PropertyBindings)
        {
            WritePropertyBindingToWriter(writer, pb);
        }

        writer.WriteEndArray();

        if (db.SourceTableProperties != null)
        {
            writer.WritePropertyName("sourceTableProperties");
            WriteDataSourcePropertiesToWriter(writer, db.SourceTableProperties);
        }

        WriteUnknownPropertiesToWriter(writer, db.ConfigRawJson, s_knownDataBindingConfigFields);
        writer.WriteEndObject();
    }

    private static void WritePropertyBindingToWriter(Utf8JsonWriter writer, PropertyBinding pb)
    {
        writer.WriteStartObject();
        if (pb.SourceColumnName != null)
        {
            writer.WriteString("sourceColumnName", pb.SourceColumnName);
        }

        if (pb.TargetPropertyId != null)
        {
            writer.WriteString("targetPropertyId", pb.TargetPropertyId);
        }

        WriteUnknownPropertiesToWriter(writer, pb.RawJson, s_knownPropertyBindingFields);
        writer.WriteEndObject();
    }

    private static void WriteDataSourcePropertiesToWriter(Utf8JsonWriter writer, DataSourceProperties props)
    {
        writer.WriteStartObject();
        switch (props)
        {
            case EventhouseTableProperties eh:
                if (eh.SourceType != null)
                {
                    writer.WriteString("sourceType", eh.SourceType);
                }

                if (eh.WorkspaceId.HasValue)
                {
                    writer.WriteString("workspaceId", eh.WorkspaceId.Value.ToString("D"));
                }

                if (eh.ItemId.HasValue)
                {
                    writer.WriteString("itemId", eh.ItemId.Value.ToString("D"));
                }

                if (eh.ClusterUri != null)
                {
                    writer.WriteString("clusterUri", eh.ClusterUri);
                }

                if (eh.DatabaseName != null)
                {
                    writer.WriteString("databaseName", eh.DatabaseName);
                }

                if (eh.SourceTableName != null)
                {
                    writer.WriteString("sourceTableName", eh.SourceTableName);
                }

                WriteUnknownPropertiesToWriter(writer, props.RawJson, s_knownEventhouseTablePropertiesFields);
                break;

            case LakehouseTableProperties lh:
                if (lh.SourceType != null)
                {
                    writer.WriteString("sourceType", lh.SourceType);
                }

                if (lh.WorkspaceId.HasValue)
                {
                    writer.WriteString("workspaceId", lh.WorkspaceId.Value.ToString("D"));
                }

                if (lh.ItemId.HasValue)
                {
                    writer.WriteString("itemId", lh.ItemId.Value.ToString("D"));
                }

                if (lh.SourceTableName != null)
                {
                    writer.WriteString("sourceTableName", lh.SourceTableName);
                }

                if (lh.SourceSchema != null)
                {
                    writer.WriteString("sourceSchema", lh.SourceSchema);
                }

                WriteUnknownPropertiesToWriter(writer, props.RawJson, s_knownLakehouseTablePropertiesFields);
                break;
        }

        writer.WriteEndObject();
    }

    private static string SerializeRelationshipTypeDefinition(RelationshipType rt)
    {
        var ms = new MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();
        writer.WriteString("namespace", rt.Namespace);
        writer.WriteString("id", rt.Id.ToString(CultureInfo.InvariantCulture));
        if (rt.Name != null)
        {
            writer.WriteString("name", rt.Name);
        }

        writer.WriteString("namespaceType", rt.NamespaceType);

        writer.WritePropertyName("source");
        writer.WriteStartObject();
        if (rt.SourceEntityTypeId.HasValue)
        {
            writer.WriteString("entityTypeId", rt.SourceEntityTypeId.Value.ToString(CultureInfo.InvariantCulture));
        }

        WriteUnknownPropertiesToWriter(writer, rt.SourceRawJson, s_knownRelationshipSourceTargetFields);
        writer.WriteEndObject();

        writer.WritePropertyName("target");
        writer.WriteStartObject();
        if (rt.TargetEntityTypeId.HasValue)
        {
            writer.WriteString("entityTypeId", rt.TargetEntityTypeId.Value.ToString(CultureInfo.InvariantCulture));
        }

        WriteUnknownPropertiesToWriter(writer, rt.TargetRawJson, s_knownRelationshipSourceTargetFields);
        writer.WriteEndObject();

        WriteUnknownPropertiesToWriter(writer, rt.RawJson, s_knownRelationshipTypeDefinitionFields);

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static string SerializeRelationshipDataBinding(RelationshipDataBinding rdb)
    {
        var ms = new MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();
        if (rdb.Id.HasValue)
        {
            writer.WriteString("id", rdb.Id.Value.ToString("D"));
        }

        if (rdb.DataSource != null)
        {
            writer.WritePropertyName("dataBindingTable");
            writer.WriteStartObject();
            if (rdb.DataSource.WorkspaceId.HasValue)
            {
                writer.WriteString("workspaceId", rdb.DataSource.WorkspaceId.Value.ToString("D"));
            }

            if (rdb.DataSource.ItemId.HasValue)
            {
                writer.WriteString("itemId", rdb.DataSource.ItemId.Value.ToString("D"));
            }

            if (rdb.DataSource.SourceTableName != null)
            {
                writer.WriteString("sourceTableName", rdb.DataSource.SourceTableName);
            }

            if (rdb.DataSource.SourceSchema != null)
            {
                writer.WriteString("sourceSchema", rdb.DataSource.SourceSchema);
            }

            if (rdb.DataSource.SourceType != null)
            {
                writer.WriteString("sourceType", rdb.DataSource.SourceType);
            }

            WriteUnknownPropertiesToWriter(writer, rdb.DataSource.RawJson, s_knownLakehouseTablePropertiesFields);
            writer.WriteEndObject();
        }

        writer.WriteStartArray("sourceKeyRefBindings");
        foreach (PropertyBinding pb in rdb.SourceKeyBindings)
        {
            WritePropertyBindingToWriter(writer, pb);
        }

        writer.WriteEndArray();

        writer.WriteStartArray("targetKeyRefBindings");
        foreach (PropertyBinding pb in rdb.TargetKeyBindings)
        {
            WritePropertyBindingToWriter(writer, pb);
        }

        writer.WriteEndArray();

        WriteUnknownPropertiesToWriter(writer, rdb.RawJson, s_knownRelationshipDataBindingFields);

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>
    /// Writes all properties from <paramref name="rawJson"/> whose names are NOT in
    /// <paramref name="knownFields"/> to <paramref name="writer"/>. This preserves
    /// service-added unknown properties during round-trips (prevents property shearing).
    /// </summary>
    private static void WriteUnknownPropertiesToWriter(Utf8JsonWriter writer, string? rawJson, HashSet<string> knownFields)
    {
        if (rawJson == null)
        {
            return;
        }

        using var doc = JsonDocument.Parse(rawJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            if (!knownFields.Contains(prop.Name))
            {
                prop.WriteTo(writer);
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

    private static string ExtractIdFromPath(string path, string prefix, string suffix)
    {
        int start = prefix.Length;
        int end = path.IndexOf(suffix, start, StringComparison.Ordinal);
        return end >= 0 ? path.Substring(start, end - start) : string.Empty;
    }

    /// <summary>
    /// Parse a BigInt ID from a JSON element that might be a string or a number.
    /// </summary>
    private static long? ParseBigIntId(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetInt64();
        }
        if (element.ValueKind == JsonValueKind.String)
        {
            string? str = element.GetString();
            if (str != null && long.TryParse(str, out long val))
            {
                return val;
            }
        }
        return null;
    }

    private static void ValidateRequiredParameter(string value, string paramName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentNullException(paramName);
        }
    }
}
