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
/// The <see cref="OntologyClient"/> provides methods to load and update ontology definitions,
/// which include entity types, relationship types, and their data bindings. The SDK uses a mutable
/// in-memory model: load an ontology, mutate it via normal C# operations, then call
/// <see cref="UpdateOntologyAsync"/> to persist the updated definition.
/// </para>
/// <para>
/// All persistence operations use upsert semantics — the entire ontology definition is
/// replaced on update. The operation is idempotent when no in-memory changes have been made.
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
/// ontology.AddEntityType(new EntityType { Name = "Sensor" });
/// await client.UpdateOntologyAsync(workspaceId, itemId, ontology);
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
    /// <param name="definition">The ontology definition to update.</param>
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
    public virtual async Task<Response> UpdateOntologyAsync(
        string workspaceId,
        string itemId,
        OntologyDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (definition is null) throw new ArgumentNullException(nameof(definition));

        using HttpMessage message = CreateUpdateRequest(workspaceId, itemId, definition);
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
    /// <param name="definition">The ontology definition to update.</param>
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
    public virtual Response UpdateOntology(
        string workspaceId,
        string itemId,
        OntologyDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ValidateRequiredParameter(workspaceId, nameof(workspaceId));
        ValidateRequiredParameter(itemId, nameof(itemId));
        if (definition is null) throw new ArgumentNullException(nameof(definition));

        using HttpMessage message = CreateUpdateRequest(workspaceId, itemId, definition);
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

    private HttpMessage CreateUpdateRequest(string workspaceId, string itemId, OntologyDefinition definition)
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

        string json = SerializeDefinitionParts(definition);
        request.Content = RequestContent.Create(Encoding.UTF8.GetBytes(json));

        return message;
    }

    // ─── Deserialization: definition parts → object model ─────────────────────

    private static async Task<OntologyDefinition> DeserializeResponseAsync(
        Response response,
        CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(response.ContentStream!, cancellationToken: cancellationToken).ConfigureAwait(false);
        return DeserializeDefinitionParts(document.RootElement);
    }

    private static OntologyDefinition DeserializeResponse(Response response)
    {
        using var document = JsonDocument.Parse(response.ContentStream!);
        return DeserializeDefinitionParts(document.RootElement);
    }

    /// <summary>
    /// Deserializes the Fabric Item Definition response (array of base64-encoded parts) into an <see cref="OntologyDefinition"/>.
    /// </summary>
    internal static OntologyDefinition DeserializeDefinitionParts(JsonElement root)
    {
        var definition = new OntologyDefinition();

        // Temporary dictionaries to build nested structure
        var entityTypesById = new Dictionary<string, EntityType>();
        var relationshipTypesById = new Dictionary<string, RelationshipType>();

        if (!root.TryGetProperty("definition", out JsonElement defElement))
        {
            // Fallback: root might be the definition directly
            if (!root.TryGetProperty("parts", out _))
                return definition;
            defElement = root;
        }

        if (!defElement.TryGetProperty("parts", out JsonElement partsElement))
            return definition;

        foreach (JsonElement part in partsElement.EnumerateArray())
        {
            if (!part.TryGetProperty("path", out JsonElement pathElement))
                continue;

            string path = pathElement.GetString() ?? string.Empty;

            if (!part.TryGetProperty("payload", out JsonElement payloadElement))
                continue;

            string? payload = payloadElement.GetString();
            if (string.IsNullOrEmpty(payload))
                continue;

            string json = DecodeBase64(payload!);

            if (path == ".platform")
            {
                DeserializePlatform(json, definition);
            }
            else if (path.StartsWith("EntityTypes/") && path.EndsWith("/definition.json"))
            {
                // EntityTypes/{ID}/definition.json
                string entityTypeIdStr = ExtractIdFromPath(path, "EntityTypes/", "/definition.json");
                var entityType = DeserializeEntityType(json);
                entityTypesById[entityTypeIdStr] = entityType;
                definition.EntityTypes.Add(entityType);
            }
            else if (path.StartsWith("EntityTypes/") && path.Contains("/DataBindings/"))
            {
                // EntityTypes/{ID}/DataBindings/{GUID}.json
                string entityTypeIdStr = ExtractIdFromPath(path, "EntityTypes/", "/DataBindings/");
                var dataBinding = DeserializeDataBinding(json);

                if (entityTypesById.TryGetValue(entityTypeIdStr, out EntityType? ownerET))
                {
                    ownerET.DataBindings.Add(dataBinding);
                }
            }
            else if (path.StartsWith("RelationshipTypes/") && path.EndsWith("/definition.json"))
            {
                // RelationshipTypes/{ID}/definition.json
                string relTypeIdStr = ExtractIdFromPath(path, "RelationshipTypes/", "/definition.json");
                var relType = DeserializeRelationshipType(json);
                relationshipTypesById[relTypeIdStr] = relType;
                definition.RelationshipTypes.Add(relType);
            }
            else if (path.StartsWith("RelationshipTypes/") && path.Contains("/Contextualizations/"))
            {
                // RelationshipTypes/{ID}/Contextualizations/{GUID}.json
                string relTypeIdStr = ExtractIdFromPath(path, "RelationshipTypes/", "/Contextualizations/");
                var relDataBinding = DeserializeRelationshipDataBinding(json);

                if (relationshipTypesById.TryGetValue(relTypeIdStr, out RelationshipType? ownerRT))
                {
                    ownerRT.DataBindings.Add(relDataBinding);
                }
            }
        }

        return definition;
    }

    private static void DeserializePlatform(string json, OntologyDefinition definition)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        if (root.TryGetProperty("metadata", out JsonElement metadata))
        {
            if (metadata.TryGetProperty("displayName", out JsonElement dn))
                definition.DisplayName = dn.GetString();
        }
    }

    private static EntityType DeserializeEntityType(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement e = doc.RootElement;

        var entityType = new EntityType();

        if (e.TryGetProperty("id", out JsonElement idEl))
            entityType.Id = ParseBigIntId(idEl);

        if (e.TryGetProperty("name", out JsonElement nameEl))
            entityType.Name = nameEl.GetString();

        if (e.TryGetProperty("namespace", out JsonElement nsEl))
            entityType.Namespace = nsEl.GetString() ?? "usertypes";

        if (e.TryGetProperty("namespaceType", out JsonElement nstEl))
            entityType.NamespaceType = nstEl.GetString() ?? "Custom";

        if (e.TryGetProperty("visibility", out JsonElement visEl))
            entityType.Visibility = visEl.GetString();

        if (e.TryGetProperty("baseEntityTypeId", out JsonElement baseEl) && baseEl.ValueKind != JsonValueKind.Null)
            entityType.BaseEntityTypeId = ParseBigIntId(baseEl);

        if (e.TryGetProperty("displayNamePropertyId", out JsonElement dnpEl))
            entityType.DisplayNamePropertyId = ParseBigIntId(dnpEl);

        if (e.TryGetProperty("entityIdParts", out JsonElement eipEl))
        {
            foreach (JsonElement part in eipEl.EnumerateArray())
            {
                long? val = ParseBigIntId(part);
                if (val.HasValue)
                    entityType.EntityIdParts.Add(val.Value);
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
            prop.Id = ParseBigIntId(idEl);

        if (e.TryGetProperty("name", out JsonElement nameEl))
            prop.Name = nameEl.GetString();

        if (e.TryGetProperty("valueType", out JsonElement vtEl))
        {
            string? vt = vtEl.GetString();
            if (vt != null)
                prop.ValueType = new PropertyValueType(vt);
        }

        if (e.TryGetProperty("redefines", out JsonElement redEl) && redEl.ValueKind != JsonValueKind.Null)
            prop.Redefines = redEl.GetString();

        if (e.TryGetProperty("baseTypeNamespaceType", out JsonElement btnstEl) && btnstEl.ValueKind != JsonValueKind.Null)
            prop.BaseTypeNamespaceType = btnstEl.GetString();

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
                binding.Id = guid;
        }

        if (e.TryGetProperty("dataBindingConfiguration", out JsonElement configEl))
        {
            if (configEl.TryGetProperty("dataBindingType", out JsonElement dbtEl))
            {
                string? dbt = dbtEl.GetString();
                if (dbt != null)
                    binding.DataBindingType = new DataBindingType(dbt);
            }

            if (configEl.TryGetProperty("timestampColumnName", out JsonElement tscnEl))
                binding.TimestampColumnName = tscnEl.GetString();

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
            relType.Id = ParseBigIntId(idEl);

        if (e.TryGetProperty("name", out JsonElement nameEl))
            relType.Name = nameEl.GetString();

        if (e.TryGetProperty("namespace", out JsonElement nsEl))
            relType.Namespace = nsEl.GetString() ?? "usertypes";

        if (e.TryGetProperty("namespaceType", out JsonElement nstEl))
            relType.NamespaceType = nstEl.GetString() ?? "Custom";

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
                binding.Id = guid;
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
            pb.SourceColumnName = scnEl.GetString();

        if (e.TryGetProperty("targetPropertyId", out JsonElement tpiEl))
            pb.TargetPropertyId = tpiEl.GetString();

        return pb;
    }

    private static DataSourceProperties DeserializeDataSourceProperties(JsonElement e)
    {
        string? sourceType = null;
        if (e.TryGetProperty("sourceType", out JsonElement stEl))
            sourceType = stEl.GetString();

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
                props.WorkspaceId = g;
        }

        if (e.TryGetProperty("itemId", out JsonElement iEl))
        {
            string? id = iEl.GetString();
            if (id != null && Guid.TryParse(id, out Guid g))
                props.ItemId = g;
        }

        if (e.TryGetProperty("sourceTableName", out JsonElement stnEl))
            props.SourceTableName = stnEl.GetString();

        if (e.TryGetProperty("sourceSchema", out JsonElement ssEl))
            props.SourceSchema = ssEl.GetString();

        return props;
    }

    private static EventhouseTableProperties DeserializeEventhouseTableProperties(JsonElement e)
    {
        var props = new EventhouseTableProperties();

        if (e.TryGetProperty("workspaceId", out JsonElement wsEl))
        {
            string? ws = wsEl.GetString();
            if (ws != null && Guid.TryParse(ws, out Guid g))
                props.WorkspaceId = g;
        }

        if (e.TryGetProperty("itemId", out JsonElement iEl))
        {
            string? id = iEl.GetString();
            if (id != null && Guid.TryParse(id, out Guid g))
                props.ItemId = g;
        }

        if (e.TryGetProperty("sourceTableName", out JsonElement stnEl))
            props.SourceTableName = stnEl.GetString();

        if (e.TryGetProperty("clusterUri", out JsonElement cuEl))
            props.ClusterUri = cuEl.GetString();

        if (e.TryGetProperty("databaseName", out JsonElement dnEl))
            props.DatabaseName = dnEl.GetString();

        return props;
    }

    // ─── Serialization: object model → definition parts ─────────────────────

    /// <summary>
    /// Serializes an <see cref="OntologyDefinition"/> into the Fabric Item Definition parts format.
    /// </summary>
    internal static string SerializeDefinitionParts(OntologyDefinition definition)
    {
        var parts = new List<object>();

        // .platform
        var platformObj = new { metadata = new { type = "Ontology", displayName = definition.DisplayName ?? string.Empty } };
        parts.Add(CreatePart(".platform", platformObj));

        // definition.json (empty)
        parts.Add(CreatePart("definition.json", new object()));

        // Entity types
        foreach (EntityType et in definition.EntityTypes)
        {
            if (et.Id == null) continue;

            string etIdStr = et.Id.Value.ToString();

            // EntityTypes/{ID}/definition.json
            var etObj = SerializeEntityTypeDefinition(et);
            parts.Add(CreatePart($"EntityTypes/{etIdStr}/definition.json", etObj));

            // EntityTypes/{ID}/DataBindings/{GUID}.json
            foreach (DataBinding db in et.DataBindings)
            {
                string dbId = db.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                var dbObj = SerializeDataBinding(db);
                parts.Add(CreatePart($"EntityTypes/{etIdStr}/DataBindings/{dbId}.json", dbObj));
            }
        }

        // Relationship types
        foreach (RelationshipType rt in definition.RelationshipTypes)
        {
            if (rt.Id == null) continue;

            string rtIdStr = rt.Id.Value.ToString();

            // RelationshipTypes/{ID}/definition.json
            var rtObj = SerializeRelationshipTypeDefinition(rt);
            parts.Add(CreatePart($"RelationshipTypes/{rtIdStr}/definition.json", rtObj));

            // RelationshipTypes/{ID}/Contextualizations/{GUID}.json
            foreach (RelationshipDataBinding rdb in rt.DataBindings)
            {
                string rdbId = rdb.Id?.ToString("D") ?? Guid.NewGuid().ToString("D");
                var rdbObj = SerializeRelationshipDataBinding(rdb);
                parts.Add(CreatePart($"RelationshipTypes/{rtIdStr}/Contextualizations/{rdbId}.json", rdbObj));
            }
        }

        var envelope = new { definition = new { parts } };
        return JsonSerializer.Serialize(envelope, s_jsonOptions);
    }

    private static object CreatePart(string path, object payload)
    {
        string json = JsonSerializer.Serialize(payload, s_jsonOptions);
        string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return new { path, payload = base64, payloadType = "InlineBase64" };
    }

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
            entityIdParts.Add(id.ToString());
        }

        return new
        {
            id = et.Id?.ToString(),
            @namespace = et.Namespace,
            baseEntityTypeId = et.BaseEntityTypeId?.ToString(),
            name = et.Name,
            entityIdParts,
            displayNamePropertyId = et.DisplayNamePropertyId?.ToString(),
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
            id = prop.Id?.ToString(),
            name = prop.Name,
            redefines = prop.Redefines,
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
            } as object,
            LakehouseTableProperties lh => new
            {
                sourceType = lh.SourceType,
                workspaceId = lh.WorkspaceId?.ToString("D"),
                itemId = lh.ItemId?.ToString("D"),
                sourceTableName = lh.SourceTableName,
                sourceSchema = lh.SourceSchema
            } as object,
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
            id = rt.Id?.ToString(),
            name = rt.Name,
            namespaceType = rt.NamespaceType,
            source = new { entityTypeId = rt.SourceEntityTypeId?.ToString() },
            target = new { entityTypeId = rt.TargetEntityTypeId?.ToString() }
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
                return val;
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
