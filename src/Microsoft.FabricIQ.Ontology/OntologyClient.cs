// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.FabricIQ.Ontology.Models;

namespace Microsoft.FabricIQ.Ontology;

/// <summary>
/// Client for managing ontology definitions in Microsoft Fabric.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="OntologyClient"/> provides methods to load and save ontology definitions,
/// which include entity types, relationship types, and bindings. The SDK uses a mutable
/// in-memory model: load an ontology, mutate it via normal C# operations, then call
/// <see cref="SaveChangesAsync"/> to persist the updated definition.
/// </para>
/// <para>
/// All persistence operations use upsert semantics — the entire ontology definition is
/// replaced on save. The operation is idempotent when no in-memory changes have been made.
/// </para>
/// <para>
/// The client accepts an <see cref="Azure.Core.TokenCredential"/> for authentication,
/// compatible with <c>DefaultAzureCredential</c> and other Azure.Identity credential types.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var credential = new DefaultAzureCredential();
/// var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);
///
/// var ontology = await client.GetOntologyAsync(workspaceId, itemId);
/// ontology.AddEntityType(new EntityType { DisplayName = "Pump" });
/// await client.SaveChangesAsync(workspaceId, itemId, ontology);
/// </code>
/// </example>
public class OntologyClient
{
    private readonly Uri _endpoint;
    private readonly TokenCredential _credential;
    private readonly OntologyClientOptions _options;
    private readonly HttpPipeline _pipeline;

    private static readonly JsonSerializerOptions s_jsonOptions = new()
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

        _pipeline = HttpPipelineBuilder.Build(
            _options,
            new BearerTokenAuthenticationPolicy(_credential, "https://api.fabric.microsoft.com/.default"));
    }

    /// <summary>
    /// Protected parameterless constructor for mocking.
    /// </summary>
    protected OntologyClient()
    {
        _endpoint = null!;
        _credential = null!;
        _options = null!;
        _pipeline = null!;
    }

    /// <summary>
    /// Gets the endpoint URI used by this client.
    /// </summary>
    public virtual Uri Endpoint => _endpoint;

    /// <summary>
    /// Retrieves the ontology definition for the specified workspace and item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response{T}"/> containing the <see cref="OntologyDefinition"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    public virtual async Task<Response<OntologyDefinition>> GetOntologyAsync(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        using HttpMessage message = CreateGetRequest(workspaceId, itemId);
        await _pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);

        switch (message.Response.Status)
        {
            case 200:
                OntologyDefinition definition = await DeserializeResponseAsync(message.Response, cancellationToken).ConfigureAwait(false);
                return Response.FromValue(definition, message.Response);
            default:
                throw new RequestFailedException(message.Response);
        }
    }

    /// <summary>
    /// Retrieves the ontology definition for the specified workspace and item.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response{T}"/> containing the <see cref="OntologyDefinition"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/> or <paramref name="itemId"/> is <c>null</c> or empty.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    public virtual Response<OntologyDefinition> GetOntology(
        string workspaceId,
        string itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));

        using HttpMessage message = CreateGetRequest(workspaceId, itemId);
        _pipeline.Send(message, cancellationToken);

        switch (message.Response.Status)
        {
            case 200:
                OntologyDefinition definition = DeserializeResponse(message.Response);
                return Response.FromValue(definition, message.Response);
            default:
                throw new RequestFailedException(message.Response);
        }
    }

    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="definition">The ontology definition to save.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/>, <paramref name="itemId"/>, or <paramref name="definition"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    /// <remarks>
    /// This method uses upsert semantics — the entire ontology definition is replaced.
    /// The operation is idempotent when no in-memory changes have been made.
    /// Validation is performed server-side; invalid definitions will result in a <see cref="RequestFailedException"/>.
    /// </remarks>
    public virtual async Task<Response> SaveChangesAsync(
        string workspaceId,
        string itemId,
        OntologyDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (definition is null) throw new ArgumentNullException(nameof(definition));

        using HttpMessage message = CreateSaveRequest(workspaceId, itemId, definition);
        await _pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);

        switch (message.Response.Status)
        {
            case 200:
            case 201:
            case 204:
                return message.Response;
            default:
                throw new RequestFailedException(message.Response);
        }
    }

    /// <summary>
    /// Persists the ontology definition to the service, replacing the current definition.
    /// </summary>
    /// <param name="workspaceId">The workspace identifier.</param>
    /// <param name="itemId">The ontology item identifier.</param>
    /// <param name="definition">The ontology definition to save.</param>
    /// <param name="cancellationToken">A cancellation token to cancel the operation.</param>
    /// <returns>A <see cref="Response"/> indicating the result of the operation.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="workspaceId"/>, <paramref name="itemId"/>, or <paramref name="definition"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="RequestFailedException">The service returned a non-success status code.</exception>
    /// <remarks>
    /// This method uses upsert semantics — the entire ontology definition is replaced.
    /// The operation is idempotent when no in-memory changes have been made.
    /// Validation is performed server-side; invalid definitions will result in a <see cref="RequestFailedException"/>.
    /// </remarks>
    public virtual Response SaveChanges(
        string workspaceId,
        string itemId,
        OntologyDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (definition is null) throw new ArgumentNullException(nameof(definition));

        using HttpMessage message = CreateSaveRequest(workspaceId, itemId, definition);
        _pipeline.Send(message, cancellationToken);

        switch (message.Response.Status)
        {
            case 200:
            case 201:
            case 204:
                return message.Response;
            default:
                throw new RequestFailedException(message.Response);
        }
    }

    private HttpMessage CreateGetRequest(string workspaceId, string itemId)
    {
        HttpMessage message = _pipeline.CreateMessage();
        Request request = message.Request;
        request.Method = RequestMethod.Get;

        var uri = new RequestUriBuilder();
        uri.Reset(_endpoint);
        uri.AppendPath("/v1/workspaces/", false);
        uri.AppendPath(workspaceId, true);
        uri.AppendPath("/items/", false);
        uri.AppendPath(itemId, true);
        uri.AppendPath("/getDefinition", false);
        request.Uri = uri;

        request.Headers.Add("Accept", "application/json");

        return message;
    }

    private HttpMessage CreateSaveRequest(string workspaceId, string itemId, OntologyDefinition definition)
    {
        HttpMessage message = _pipeline.CreateMessage();
        Request request = message.Request;
        request.Method = RequestMethod.Post;

        var uri = new RequestUriBuilder();
        uri.Reset(_endpoint);
        uri.AppendPath("/v1/workspaces/", false);
        uri.AppendPath(workspaceId, true);
        uri.AppendPath("/items/", false);
        uri.AppendPath(itemId, true);
        uri.AppendPath("/updateDefinition", false);
        request.Uri = uri;

        request.Headers.Add("Accept", "application/json");
        request.Headers.Add("Content-Type", "application/json");

        string json = JsonSerializer.Serialize(definition, s_jsonOptions);
        request.Content = RequestContent.Create(Encoding.UTF8.GetBytes(json));

        return message;
    }

    private static async Task<OntologyDefinition> DeserializeResponseAsync(
        Response response,
        CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(response.ContentStream!, cancellationToken: cancellationToken).ConfigureAwait(false);
        return DeserializeOntologyDefinition(document.RootElement);
    }

    private static OntologyDefinition DeserializeResponse(Response response)
    {
        using var document = JsonDocument.Parse(response.ContentStream!);
        return DeserializeOntologyDefinition(document.RootElement);
    }

    private static OntologyDefinition DeserializeOntologyDefinition(JsonElement element)
    {
        var definition = new OntologyDefinition();

        if (element.TryGetProperty("id", out JsonElement idElement))
            definition.Id = idElement.GetString();

        if (element.TryGetProperty("displayName", out JsonElement displayNameElement))
            definition.DisplayName = displayNameElement.GetString();

        if (element.TryGetProperty("description", out JsonElement descriptionElement))
            definition.Description = descriptionElement.GetString();

        if (element.TryGetProperty("entityTypes", out JsonElement entityTypesElement))
        {
            foreach (JsonElement etElement in entityTypesElement.EnumerateArray())
            {
                definition.EntityTypes.Add(DeserializeEntityType(etElement));
            }
        }

        if (element.TryGetProperty("relationshipTypes", out JsonElement relationshipTypesElement))
        {
            foreach (JsonElement rtElement in relationshipTypesElement.EnumerateArray())
            {
                definition.RelationshipTypes.Add(DeserializeRelationshipType(rtElement));
            }
        }

        if (element.TryGetProperty("bindings", out JsonElement bindingsElement))
        {
            foreach (JsonElement bElement in bindingsElement.EnumerateArray())
            {
                definition.Bindings.Add(DeserializeBinding(bElement));
            }
        }

        return definition;
    }

    private static EntityType DeserializeEntityType(JsonElement element)
    {
        var entityType = new EntityType();

        if (element.TryGetProperty("id", out JsonElement idElement))
            entityType.Id = idElement.GetString();

        if (element.TryGetProperty("displayName", out JsonElement displayNameElement))
            entityType.DisplayName = displayNameElement.GetString();

        if (element.TryGetProperty("description", out JsonElement descriptionElement))
            entityType.Description = descriptionElement.GetString();

        if (element.TryGetProperty("extendsEntityTypeId", out JsonElement extendsElement))
            entityType.ExtendsEntityTypeId = extendsElement.GetString();

        if (element.TryGetProperty("properties", out JsonElement propertiesElement))
        {
            foreach (JsonElement propElement in propertiesElement.EnumerateArray())
            {
                entityType.Properties.Add(DeserializePropertyDefinition(propElement));
            }
        }

        return entityType;
    }

    private static RelationshipType DeserializeRelationshipType(JsonElement element)
    {
        var relationshipType = new RelationshipType();

        if (element.TryGetProperty("id", out JsonElement idElement))
            relationshipType.Id = idElement.GetString();

        if (element.TryGetProperty("displayName", out JsonElement displayNameElement))
            relationshipType.DisplayName = displayNameElement.GetString();

        if (element.TryGetProperty("description", out JsonElement descriptionElement))
            relationshipType.Description = descriptionElement.GetString();

        if (element.TryGetProperty("sourceEntityTypeId", out JsonElement sourceElement))
            relationshipType.SourceEntityTypeId = sourceElement.GetString();

        if (element.TryGetProperty("targetEntityTypeId", out JsonElement targetElement))
            relationshipType.TargetEntityTypeId = targetElement.GetString();

        if (element.TryGetProperty("properties", out JsonElement propertiesElement))
        {
            foreach (JsonElement propElement in propertiesElement.EnumerateArray())
            {
                relationshipType.Properties.Add(DeserializePropertyDefinition(propElement));
            }
        }

        return relationshipType;
    }

    private static Binding DeserializeBinding(JsonElement element)
    {
        var binding = new Binding();

        if (element.TryGetProperty("id", out JsonElement idElement))
            binding.Id = idElement.GetString();

        if (element.TryGetProperty("displayName", out JsonElement displayNameElement))
            binding.DisplayName = displayNameElement.GetString();

        if (element.TryGetProperty("description", out JsonElement descriptionElement))
            binding.Description = descriptionElement.GetString();

        if (element.TryGetProperty("targetTypeId", out JsonElement targetTypeIdElement))
            binding.TargetTypeId = targetTypeIdElement.GetString();

        if (element.TryGetProperty("dataSourceId", out JsonElement dataSourceIdElement))
            binding.DataSourceId = dataSourceIdElement.GetString();

        if (element.TryGetProperty("propertyMappings", out JsonElement mappingsElement))
        {
            foreach (JsonElement mappingElement in mappingsElement.EnumerateArray())
            {
                binding.PropertyMappings.Add(DeserializePropertyMapping(mappingElement));
            }
        }

        return binding;
    }

    private static PropertyDefinition DeserializePropertyDefinition(JsonElement element)
    {
        var prop = new PropertyDefinition();

        if (element.TryGetProperty("name", out JsonElement nameElement))
            prop.Name = nameElement.GetString();

        if (element.TryGetProperty("displayName", out JsonElement displayNameElement))
            prop.DisplayName = displayNameElement.GetString();

        if (element.TryGetProperty("description", out JsonElement descriptionElement))
            prop.Description = descriptionElement.GetString();

        if (element.TryGetProperty("dataType", out JsonElement dataTypeElement))
            prop.DataType = dataTypeElement.GetString();

        if (element.TryGetProperty("isRequired", out JsonElement isRequiredElement))
            prop.IsRequired = isRequiredElement.GetBoolean();

        return prop;
    }

    private static PropertyMapping DeserializePropertyMapping(JsonElement element)
    {
        var mapping = new PropertyMapping();

        if (element.TryGetProperty("propertyName", out JsonElement propertyNameElement))
            mapping.PropertyName = propertyNameElement.GetString();

        if (element.TryGetProperty("sourceColumnName", out JsonElement sourceColumnNameElement))
            mapping.SourceColumnName = sourceColumnNameElement.GetString();

        return mapping;
    }

    private static void ValidateRequiredParameter(string value, string paramName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentNullException(paramName);
        }
    }
}
