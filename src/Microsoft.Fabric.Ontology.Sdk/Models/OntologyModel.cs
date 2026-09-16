// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents an editable ontology definition backed by its authoritative TMSL++ JSON document.
/// </summary>
public partial class OntologyModel : JsonNodeBackedModel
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
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets or sets the TMSL++ compatibility level. Incoming non-integer values read as null but
    /// remain in the owned JSON until edited. Outgoing updates, not general serialization, check compatibility.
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

            _root[JsonPropertyNames.CompatibilityLevel] = JsonValue.Create(value.Value);
        }
    }

    /// <summary>
    /// Gets the backing tables.
    /// </summary>
    public virtual IList<OntologyTable> Tables => CreateModelList(JsonPropertyNames.Tables, node => new OntologyTable(node));

    /// <summary>
    /// Gets the table relationships.
    /// </summary>
    public virtual IList<OntologyTableRelationship> Relationships =>
        CreateModelList(JsonPropertyNames.Relationships, OntologyTableRelationship.Create);

    /// <summary>
    /// Gets every entity JSON object, including objects with absent or malformed names.
    /// Names are nullable while editing; required and unique canonical names are checked only before update.
    /// </summary>
    public virtual IList<OntologyEntity> Entities => CreateModelList(JsonPropertyNames.Entities, node => new OntologyEntity(node));

    /// <summary>
    /// Gets the ontology entity relationships.
    /// </summary>
    public virtual IList<OntologyEntityRelationship> EntityRelationships =>
        CreateModelList(JsonPropertyNames.EntityRelationships, node => new OntologyEntityRelationship(node));

    /// <summary>Gets namespace declarations. Reading an absent collection does not create JSON.</summary>
    public virtual IList<OntologyNamespace> Namespaces =>
        CreateModelList(JsonPropertyNames.Namespaces, node => new OntologyNamespace(node));

    /// <summary>Gets global reusable-property metadata declarations.</summary>
    public virtual IList<OntologyReusableProperty> ReusableProperties =>
        CreateModelList(JsonPropertyNames.ReusableProperties, node => new OntologyReusableProperty(node));

    /// <summary>Gets natural-language business rules and their concept references.</summary>
    public virtual IList<OntologyRule> Rules =>
        CreateModelList(JsonPropertyNames.Rules, node => new OntologyRule(node));

    /// <summary>
    /// Gets all metric variants, including nameless enrichments and unknown variants.
    /// Projected metrics are editable in the current REST contract; Fabric checks their agreement
    /// with the source measure. No automatic projection or reference rewriting occurs.
    /// </summary>
    public virtual IList<OntologyMetric> Metrics => CreateModelList(JsonPropertyNames.Metrics, OntologyMetric.Create);

    /// <summary>Gets shared named expressions used by table partition sources.</summary>
    public virtual IList<OntologyNamedExpression> Expressions =>
        CreateModelList(JsonPropertyNames.Expressions, node => new OntologyNamedExpression(node));

    /// <summary>Gets annotations on the model body, not the document envelope.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateModelList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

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
        ReplaceNode(root);
    }

    private JsonNodeList<T> CreateModelList<T>(string propertyName, Func<JsonObject, T> factory)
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

                if (model[propertyName] is not null)
                {
                    throw new InvalidOperationException($"'{propertyName}' must be an array before it can be edited.");
                }

                array = new JsonArray();
                model[propertyName] = array;
                return array;
            },
            node => node is JsonObject,
            node => factory((JsonObject)node),
            value => value.Node,
            onItemAdded: value =>
            {
                if (IsOntologyCollection(propertyName)
                    || propertyName == JsonPropertyNames.Relationships
                        && Discriminator.Read(value.Node, JsonPropertyNames.Type) == "multiColumn")
                {
                    EnsureOntologyCompatibilityLevel();
                }
            });
    }

    internal static bool IsOntologyCollection(string propertyName) =>
        propertyName == JsonPropertyNames.Entities
        || propertyName == JsonPropertyNames.EntityRelationships
        || propertyName == JsonPropertyNames.Namespaces
        || propertyName == JsonPropertyNames.ReusableProperties
        || propertyName == JsonPropertyNames.Rules
        || propertyName == JsonPropertyNames.Metrics;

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

        if (root[JsonPropertyNames.Model] is not null)
        {
            throw new InvalidOperationException("The model must be a JSON object before a collection can be edited.");
        }

        model = new JsonObject();
        root[JsonPropertyNames.Model] = model;
        return model;
    }
}
