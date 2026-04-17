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

    // Derive the API version path segment from Microsoft.Fabric.Api's own
    // OntologyClientOptions so this stays in sync when the underlying package
    // introduces a new ServiceVersion.
    //
    // OntologyClientOptions.Version is an internal property that returns the
    // string path segment (e.g. "v1") for whichever ServiceVersion is the
    // current default (LatestVersion). We read it via reflection so we do not
    // need to hard-code the literal "v1" here; when the package updates its
    // LatestVersion to V2 the derived string will become "v2" automatically.
    // A safe fallback of "v1" is used if reflection is unavailable.
    private static readonly string _fabricApiVersion = ResolveFabricApiVersion();

    internal static string ResolveFabricApiVersion()
    {
        try
        {
            var optType = typeof(Microsoft.Fabric.Api.Ontology.OntologyClientOptions);
            var versionProp = optType.GetProperty(
                "Version",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (versionProp?.GetValue(new Microsoft.Fabric.Api.Ontology.OntologyClientOptions()) is string v
                && !string.IsNullOrEmpty(v))
            {
                return v;
            }
        }
        catch (Exception)
        {
            // Deliberately broad: this runs during static class initialization and must
            // never propagate. If the internal Version property is renamed or removed in
            // a future Microsoft.Fabric.Api release, the fallback below ensures the SDK
            // keeps working; the version constant will simply need to be bumped manually.
        }

        return "v1"; // Matches OntologyClientOptions.ServiceVersion.V1
    }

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
        return new Uri($"{baseString}/{_fabricApiVersion}");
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
        fabricParts.Add(CreateFabricPart(".platform", platformObj));

        // definition.json (empty)
        fabricParts.Add(CreateFabricPart("definition.json", new object()));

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

    private static FabricOntologyDefinitionPart CreateFabricPart(string path, object payload)
    {
        string json = JsonSerializer.Serialize(payload, _jsonOptions);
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

        if (e.TryGetProperty("source", out JsonElement srcEl)
            && srcEl.TryGetProperty("entityTypeId", out JsonElement srcIdEl))
        {
            relType.SourceEntityTypeId = ParseBigIntId(srcIdEl);
        }

        if (e.TryGetProperty("target", out JsonElement tgtEl)
            && tgtEl.TryGetProperty("entityTypeId", out JsonElement tgtIdEl))
        {
            relType.TargetEntityTypeId = ParseBigIntId(tgtIdEl);
        }

        return relType;
    }

    private static RelationshipDataBinding DeserializeRelationshipDataBinding(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var binding = new RelationshipDataBinding();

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

    private static object SerializeEntityTypeDefinition(EntityType et)
    {
        var properties = new List<object>();
        foreach (EntityTypeProperty prop in et.Properties)
        {
            properties.Add(SerializeProperty(prop));
        }

        var timeseriesProperties = new List<object>();
        foreach (EntityTypeProperty prop in et.TimeSeriesProperties)
        {
            timeseriesProperties.Add(SerializeProperty(prop));
        }

        var entityIdParts = new List<string>();
        foreach (long id in et.EntityIdParts)
        {
            entityIdParts.Add(id.ToString(CultureInfo.InvariantCulture));
        }

        return new
        {
            id = et.Id.ToString(CultureInfo.InvariantCulture),
            @namespace = et.Namespace,
            baseEntityTypeId = et.BaseEntityTypeId?.ToString(CultureInfo.InvariantCulture),
            name = et.Name,
            entityIdParts,
            displayNamePropertyId = et.DisplayNamePropertyId?.ToString(CultureInfo.InvariantCulture),
            namespaceType = et.NamespaceType,
            visibility = et.Visibility,
            properties,
            timeseriesProperties
        };
    }

    private static object SerializeProperty(EntityTypeProperty prop)
    {
        return new
        {
            id = prop.Id.ToString(CultureInfo.InvariantCulture),
            name = prop.Name,
            redefines = prop.Redefines?.ToString(CultureInfo.InvariantCulture),
            baseTypeNamespaceType = prop.BaseTypeNamespaceType,
            valueType = prop.ValueType?.ToString()
        };
    }

    private static object SerializeDataBinding(DataBinding db)
    {
        var propertyBindings = new List<object>();
        foreach (PropertyBinding pb in db.PropertyBindings)
        {
            propertyBindings.Add(new { sourceColumnName = pb.SourceColumnName, targetPropertyId = pb.TargetPropertyId });
        }

        object? sourceTableProps = db.SourceTableProperties switch
        {
            EventhouseTableProperties eh => new
            {
                sourceType = eh.SourceType,
                workspaceId = eh.WorkspaceId?.ToString("D"),
                itemId = eh.ItemId?.ToString("D"),
                clusterUri = eh.ClusterUri,
                databaseName = eh.DatabaseName,
                sourceTableName = eh.SourceTableName
            },
            LakehouseTableProperties lh => new
            {
                sourceType = lh.SourceType,
                workspaceId = lh.WorkspaceId?.ToString("D"),
                itemId = lh.ItemId?.ToString("D"),
                sourceTableName = lh.SourceTableName,
                sourceSchema = lh.SourceSchema
            },
            _ => null
        };

        return new
        {
            id = db.Id?.ToString("D"),
            dataBindingConfiguration = new
            {
                dataBindingType = db.DataBindingType?.ToString(),
                timestampColumnName = db.TimestampColumnName,
                propertyBindings,
                sourceTableProperties = sourceTableProps
            }
        };
    }

    private static object SerializeRelationshipTypeDefinition(RelationshipType rt)
    {
        return new
        {
            @namespace = rt.Namespace,
            id = rt.Id.ToString(CultureInfo.InvariantCulture),
            name = rt.Name,
            namespaceType = rt.NamespaceType,
            source = new { entityTypeId = rt.SourceEntityTypeId?.ToString(CultureInfo.InvariantCulture) },
            target = new { entityTypeId = rt.TargetEntityTypeId?.ToString(CultureInfo.InvariantCulture) }
        };
    }

    private static object SerializeRelationshipDataBinding(RelationshipDataBinding rdb)
    {
        var sourceKeyRefBindings = new List<object>();
        foreach (PropertyBinding pb in rdb.SourceKeyBindings)
        {
            sourceKeyRefBindings.Add(new { sourceColumnName = pb.SourceColumnName, targetPropertyId = pb.TargetPropertyId });
        }

        var targetKeyRefBindings = new List<object>();
        foreach (PropertyBinding pb in rdb.TargetKeyBindings)
        {
            targetKeyRefBindings.Add(new { sourceColumnName = pb.SourceColumnName, targetPropertyId = pb.TargetPropertyId });
        }

        object? dataBindingTable = rdb.DataSource != null
            ? new
            {
                workspaceId = rdb.DataSource.WorkspaceId?.ToString("D"),
                itemId = rdb.DataSource.ItemId?.ToString("D"),
                sourceTableName = rdb.DataSource.SourceTableName,
                sourceSchema = rdb.DataSource.SourceSchema,
                sourceType = rdb.DataSource.SourceType
            } as object
            : null;

        return new
        {
            id = rdb.Id?.ToString("D"),
            dataBindingTable,
            sourceKeyRefBindings,
            targetKeyRefBindings
        };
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
