// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents an editable ontology definition backed by its authoritative TMSL++ JSON document.
/// </summary>
public class OntologyModel : JsonNodeBackedModel
{
    private JsonObject _root;

    /// <summary>
    /// Initializes an empty ontology model.
    /// </summary>
    public OntologyModel()
        : this(new JsonObject
        {
            [JsonPropertyNames.CompatibilityLevel] =
                JsonValue.Create(OntologyModelSerializer.OntologyPreviewCompatibilityLevel)
        })
    {
    }

    internal OntologyModel(JsonObject root)
        : base(root)
    {
        _root = root;
    }

    internal JsonObject Root => _root;

    /// <summary>
    /// Gets or sets the TMSL++ document name.
    /// </summary>
    public virtual string? Name
    {
        get => GetRootString(JsonPropertyNames.Name);
        set => _root[JsonPropertyNames.Name] = value is null ? null : JsonValue.Create(value);
    }

    /// <summary>
    /// Gets or sets the TMSL++ document description.
    /// </summary>
    public virtual string? Description
    {
        get => GetRootString(JsonPropertyNames.Description);
        set => _root[JsonPropertyNames.Description] = value is null ? null : JsonValue.Create(value);
    }

    /// <summary>
    /// Gets or sets the TMSL++ compatibility level.
    /// </summary>
    public virtual int? CompatibilityLevel
    {
        get => GetRootInt32(JsonPropertyNames.CompatibilityLevel);
        set
        {
            if (!value.HasValue)
            {
                _root.Remove(JsonPropertyNames.CompatibilityLevel);
                return;
            }

            if (value.Value < OntologyModelSerializer.MinimumSupportedCompatibilityLevel)
            {
                throw new NotSupportedException(
                    $"Compatibility level {value.Value} is not supported. "
                    + $"The minimum supported compatibility level is "
                    + $"{OntologyModelSerializer.MinimumSupportedCompatibilityLevel}.");
            }

            _root[JsonPropertyNames.CompatibilityLevel] = JsonValue.Create(value.Value);
        }
    }

    /// <summary>
    /// Gets the backing tables.
    /// </summary>
    public virtual IList<OntologyTable> Tables => CreateObjectList(JsonPropertyNames.Tables, node => new OntologyTable(node));

    /// <summary>
    /// Gets the table relationships.
    /// </summary>
    public virtual IList<OntologyTableRelationship> Relationships =>
        CreateObjectList(JsonPropertyNames.Relationships, node => new OntologyTableRelationship(node));

    /// <summary>
    /// Gets the ontology entities.
    /// </summary>
    public virtual IList<OntologyEntity> Entities => CreateObjectList(JsonPropertyNames.Entities, node => new OntologyEntity(node));

    /// <summary>
    /// Gets the ontology entity relationships.
    /// </summary>
    public virtual IList<OntologyEntityRelationship> EntityRelationships =>
        CreateObjectList(JsonPropertyNames.EntityRelationships, node => new OntologyEntityRelationship(node));

    /// <summary>
    /// Adds a backing table.
    /// </summary>
    /// <param name="table">The table to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    public void AddTable(OntologyTable table) => Tables.Add(table ?? throw new ArgumentNullException(nameof(table)));

    /// <summary>
    /// Adds a table relationship.
    /// </summary>
    /// <param name="relationship">The table relationship to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="relationship"/> is <see langword="null"/>.</exception>
    public void AddRelationship(OntologyTableRelationship relationship) =>
        Relationships.Add(relationship ?? throw new ArgumentNullException(nameof(relationship)));

    /// <summary>
    /// Adds an ontology entity.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The entity has no valid name or another entity has the same canonical qualified name.
    /// </exception>
    public void AddEntity(OntologyEntity entity) =>
        Entities.Add(entity ?? throw new ArgumentNullException(nameof(entity)));

    /// <summary>
    /// Adds an ontology entity relationship.
    /// </summary>
    /// <param name="relationship">The entity relationship to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="relationship"/> is <see langword="null"/>.</exception>
    public void AddEntityRelationship(OntologyEntityRelationship relationship) =>
        EntityRelationships.Add(relationship ?? throw new ArgumentNullException(nameof(relationship)));

    /// <summary>
    /// Creates an independent copy of the entire TMSL++ document.
    /// </summary>
    /// <returns>A model backed by an independent copy of the complete JSON document.</returns>
    public OntologyModel DeepClone() =>
        new OntologyModel((JsonObject)Clone(_root));

    /// <summary>
    /// Determines whether this model and another model have the same normalized JSON structure.
    /// Object property order is ignored. Array order, number representation, explicit nulls,
    /// and unknown content remain significant.
    /// </summary>
    /// <param name="other">The model to compare with this model.</param>
    /// <returns>
    /// <see langword="true"/> when the normalized JSON structures are equal; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    public bool JsonStructurallyEquals(OntologyModel? other)
    {
        if (other is null)
        {
            return false;
        }

        byte[] left = OntologyModelSerializer.SerializeNormalizedToUtf8Bytes(this);
        byte[] right = OntologyModelSerializer.SerializeNormalizedToUtf8Bytes(other);
        return left.SequenceEqual(right);
    }

    internal void Refresh(JsonObject root)
    {
        _root = root;
    }

    private JsonNodeList<T> CreateObjectList<T>(string propertyName, Func<JsonObject, T> factory)
        where T : JsonNodeBackedModel
    {
        return new JsonNodeList<T>(
            () => (_root[JsonPropertyNames.Model] as JsonObject)?[propertyName] as JsonArray,
            () =>
            {
                JsonObject model = GetModelObject(_root, create: true)!;
                if (propertyName == JsonPropertyNames.Entities
                    || propertyName == JsonPropertyNames.EntityRelationships)
                {
                    EnsureOntologyCompatibilityLevel();
                }

                if (model[propertyName] is JsonArray array)
                {
                    return array;
                }

                array = new JsonArray();
                model[propertyName] = array;
                return array;
            },
            HasProjectableName,
            node => factory((JsonObject)node),
            value => value.Node,
            validateWrite: propertyName == JsonPropertyNames.Entities
                ? OntologyEntityNameValidator.ValidateCollectionWrite
                : null);
    }

    private void EnsureOntologyCompatibilityLevel()
    {
        int? compatibilityLevel = GetRootInt32(JsonPropertyNames.CompatibilityLevel);
        if (!compatibilityLevel.HasValue
            || compatibilityLevel.Value < OntologyModelSerializer.OntologyPreviewCompatibilityLevel)
        {
            _root[JsonPropertyNames.CompatibilityLevel] =
                JsonValue.Create(OntologyModelSerializer.OntologyPreviewCompatibilityLevel);
        }
    }

    private int? GetRootInt32(string propertyName)
    {
        return _root[propertyName] is JsonValue value && value.TryGetValue(out int result)
            ? result
            : null;
    }

    private string? GetRootString(string propertyName)
    {
        return _root[propertyName] is JsonValue value && value.TryGetValue(out string? result)
            ? result
            : null;
    }

    private static JsonObject? GetModelObject(JsonObject root, bool create)
    {
        if (root[JsonPropertyNames.Model] is JsonObject model)
        {
            return model;
        }

        if (!create)
        {
            return null;
        }

        model = new JsonObject();
        root[JsonPropertyNames.Model] = model;
        return model;
    }
}

internal static class OntologyEntityNameValidator
{
    internal static void ValidateDeserializedModel(JsonObject root)
    {
        ValidateModel(root, message => new JsonException(message));
    }

    internal static void ValidateSerializedModel(JsonObject root)
    {
        ValidateModel(root, message => new InvalidOperationException(message));
    }

    internal static void ValidateCollectionWrite(
        JsonArray entities,
        JsonNode candidate,
        int? replacedRawIndex)
    {
        Func<string, Exception> createException =
            message => new ArgumentException(message);
        string name = GetRequiredName(
            candidate,
            createException);
        string identity = GetIdentity(name, createException);

        for (int index = 0; index < entities.Count; index++)
        {
            if (index == replacedRawIndex || entities[index] is not JsonObject entity)
            {
                continue;
            }

            string existingName = GetRequiredName(
                entity,
                createException);
            if (string.Equals(
                identity,
                GetIdentity(existingName, createException),
                StringComparison.Ordinal))
            {
                throw new ArgumentException($"An entity named '{name}' already exists.");
            }
        }
    }

    private static void ValidateModel(
        JsonObject root,
        Func<string, Exception> createException)
    {
        if (root[JsonPropertyNames.Model] is not JsonObject model
            || model[JsonPropertyNames.Entities] is not JsonArray entities)
        {
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? node in entities)
        {
            if (node is not JsonObject)
            {
                continue;
            }

            string name = GetRequiredName(node, createException);
            if (!names.Add(GetIdentity(name, createException)))
            {
                throw createException($"The ontology contains duplicate entity name '{name}'.");
            }
        }
    }

    private static string GetRequiredName(
        JsonNode node,
        Func<string, Exception> createException)
    {
        if (node is not JsonObject entity
            || entity[JsonPropertyNames.Name] is not JsonValue value
            || !value.TryGetValue(out string? name)
            || string.IsNullOrEmpty(name))
        {
            throw createException("An ontology entity must have a non-empty string name.");
        }

        return name;
    }

    private static string GetIdentity(
        string name,
        Func<string, Exception> createException)
    {
        if (!OntologyQualifiedName.TryParse(name, out OntologyQualifiedName qualifiedName))
        {
            throw createException(
                $"Entity name '{name}' is not a canonical ontology qualified name.");
        }

        return qualifiedName.ToString();
    }
}
