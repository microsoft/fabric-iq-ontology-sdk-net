// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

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
        : this(new JsonObject())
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
        set => _root[JsonPropertyNames.CompatibilityLevel] = value.HasValue ? JsonValue.Create(value.Value) : null;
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
    public void AddTable(OntologyTable table) => Tables.Add(table ?? throw new ArgumentNullException(nameof(table)));

    /// <summary>
    /// Adds a table relationship.
    /// </summary>
    public void AddRelationship(OntologyTableRelationship relationship) =>
        Relationships.Add(relationship ?? throw new ArgumentNullException(nameof(relationship)));

    /// <summary>
    /// Adds an ontology entity.
    /// </summary>
    public void AddEntity(OntologyEntity entity) =>
        Entities.Add(entity ?? throw new ArgumentNullException(nameof(entity)));

    /// <summary>
    /// Adds an ontology entity relationship.
    /// </summary>
    public void AddEntityRelationship(OntologyEntityRelationship relationship) =>
        EntityRelationships.Add(relationship ?? throw new ArgumentNullException(nameof(relationship)));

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
            value => value.Node);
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
