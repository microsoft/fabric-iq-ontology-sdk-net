// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Base class for typed objects that directly mutate an owned JSON object.
/// </summary>
/// <remarks>
/// An unowned object is adopted on assignment or insertion; an already owned object is copied.
/// Collection entries are compared by owned-node identity, not by value. Reading an absent collection
/// does not create it. Clearing an absent collection is a no-op. Clearing an existing collection removes
/// its typed object or string entries, while retaining opaque entries. Unknown object variants are
/// visible typed entries and are removed by an explicit clear of their collection.
/// Ordinary nullable setters write JSON null; qualified-name reference setters remove the field on null.
/// Names and references do not cascade. Fabric owns semantic validation and composition.
/// Qualified-name projection getters return null for malformed names; qualified-name collection
/// views return the default value for malformed string entries. Raw string/JSON values remain intact.
/// </remarks>
public abstract class JsonNodeBackedModel
{
    internal static readonly JsonSerializerOptions JsonOptions = new() { MaxDepth = 256 };
    internal static readonly JsonDocumentOptions DocumentOptions = new() { MaxDepth = 256 };

    private protected JsonNodeBackedModel()
        : this(new JsonObject())
    {
    }

    private protected JsonNodeBackedModel(JsonObject node)
    {
        Node = node ?? throw new ArgumentNullException(nameof(node));
    }

    internal JsonObject Node { get; private set; }

    internal void ReplaceNode(JsonObject node) => Node = node;

    /// <summary>
    /// Gets whether the object is a read-only view. Current model wrappers are editable and return false;
    /// individual service-derived members may still have getter-only APIs.
    /// </summary>
    public virtual bool IsReadOnly => false;

    /// <summary>
    /// Returns an independent JSON copy, including unknown properties and explicit nulls.
    /// Changes to the returned object do not change this model.
    /// This is an inspection snapshot of the current editing state. Neither this method nor the
    /// general serializer validates a backend authoring contract.
    /// </summary>
    /// <returns>An owned copy of this object's complete JSON.</returns>
    public JsonObject ToJsonObject() => (JsonObject)Clone(Node);

    private protected string? GetString(string propertyName)
    {
        return Node[propertyName] is JsonValue value && value.TryGetValue(out string? result)
            ? result
            : null;
    }

    private protected int? GetInt32(string propertyName)
    {
        return Node[propertyName] is JsonValue value && value.TryGetValue(out int result)
            ? result
            : null;
    }

    private protected void SetString(string propertyName, string? value)
    {
        Node[propertyName] = value is null ? null : JsonValue.Create(value);
    }

    private protected void SetInt32(string propertyName, int? value)
    {
        Node[propertyName] = value.HasValue ? JsonValue.Create(value.Value) : null;
    }

    private protected bool? GetBoolean(string propertyName) =>
        Node[propertyName] is JsonValue value && value.TryGetValue(out bool result) ? result : null;

    private protected void SetBoolean(string propertyName, bool? value)
    {
        Node[propertyName] = value.HasValue ? JsonValue.Create(value.Value) : null;
    }

    private protected Guid? GetGuid(string propertyName) =>
        Guid.TryParse(GetString(propertyName), out Guid value) ? value : null;

    private protected void SetGuid(string propertyName, Guid? value) =>
        SetString(propertyName, value?.ToString("D"));

    private protected string? GetText(string propertyName)
    {
        if (Node[propertyName] is not JsonArray lines)
        {
            return GetString(propertyName);
        }

        return lines.All(IsString)
            ? string.Join("\n", lines.Select(line => line!.GetValue<string>()))
            : null;
    }

    private protected void SetText(string propertyName, string? value)
    {
        if (value is not null && Node[propertyName] is JsonArray)
        {
            Node[propertyName] = new JsonArray(value.Replace("\r\n", "\n")
                .Split('\n').Select(line => (JsonNode?)JsonValue.Create(line)).ToArray());
        }
        else
        {
            SetString(propertyName, value);
        }
    }

    private protected OntologyQualifiedName? GetQualifiedName()
    {
        string? wireName = GetString(JsonPropertyNames.Name);
        string? @namespace = GetString(JsonPropertyNames.Namespace);
        string? displayName = GetString(JsonPropertyNames.DisplayName);
        if (!string.IsNullOrEmpty(displayName))
        {
            return new OntologyQualifiedName(
                string.IsNullOrEmpty(@namespace) ? OntologyQualifiedName.DefaultNamespace : @namespace!,
                displayName!);
        }

        return OntologyQualifiedName.TryParse(wireName, out OntologyQualifiedName name) ? name : null;
    }

    private protected void SetQualifiedName(OntologyQualifiedName? value)
    {
        if (!value.HasValue)
        {
            Node.Remove(JsonPropertyNames.Name);
            Node.Remove(JsonPropertyNames.Namespace);
            Node.Remove(JsonPropertyNames.DisplayName);
            return;
        }

        SetString(JsonPropertyNames.Name, value.Value.ToString());
        Node.Remove(JsonPropertyNames.Namespace);
        Node.Remove(JsonPropertyNames.DisplayName);
    }

    private protected void SetWireName(string? value)
    {
        SetString(JsonPropertyNames.Name, value);
        Node.Remove(JsonPropertyNames.Namespace);
        Node.Remove(JsonPropertyNames.DisplayName);
    }

    private protected OntologyQualifiedName? GetQualifiedName(string propertyName)
    {
        string? value = GetString(propertyName);
        return OntologyQualifiedName.TryParse(value, out OntologyQualifiedName name) ? name : null;
    }

    private protected void SetQualifiedName(string propertyName, OntologyQualifiedName? value)
    {
        if (value.HasValue)
        {
            SetString(propertyName, value.Value.ToString());
        }
        else
        {
            Node.Remove(propertyName);
        }
    }

    private protected TModel? GetObject<TModel>(string propertyName, Func<JsonObject, TModel> factory)
        where TModel : JsonNodeBackedModel
    {
        if (Node[propertyName] is not JsonObject value)
        {
            return null;
        }

        return factory(value);
    }

    private protected void SetObject(string propertyName, JsonNodeBackedModel? value)
    {
        if (value is null)
        {
            Node[propertyName] = null;
            return;
        }

        Attach(Node, propertyName, value.Node);
    }

    private protected IList<T> CreateObjectList<T>(string propertyName, Func<JsonObject, T> factory)
        where T : JsonNodeBackedModel =>
        new JsonNodeList<T>(
            Node,
            propertyName,
            node => node is JsonObject,
            node => factory((JsonObject)node),
            value => value.Node);

    private protected IList<string> CreateStringList(string propertyName) =>
        new JsonNodeList<string>(
            Node, propertyName, IsString,
            node => node.GetValue<string>(),
            value => JsonValue.Create(value)!,
            (node, value) => string.Equals(node.GetValue<string>(), value, StringComparison.Ordinal));

    private protected IList<OntologyQualifiedName> CreateQualifiedNameList(string propertyName) =>
        new JsonNodeList<OntologyQualifiedName>(
            Node, propertyName, IsString,
            node => OntologyQualifiedName.TryParse(node.GetValue<string>(), out var name) ? name : default,
            value => JsonValue.Create(value.ToString())!,
            (node, value) => (OntologyQualifiedName.TryParse(node.GetValue<string>(), out var name) ? name : default) == value);

    private protected void RevertMetadataOverrideCore(string fieldName)
    {
        if (fieldName is null)
        {
            throw new ArgumentNullException(nameof(fieldName));
        }
        if (fieldName is not (JsonPropertyNames.Description or JsonPropertyNames.Annotations or JsonPropertyNames.Synonyms))
        {
            throw new ArgumentException("Expected description, annotations, or synonyms.", nameof(fieldName));
        }

        IList<string> markers = CreateStringList(JsonPropertyNames.OverriddenMetadataFields);
        while (markers.Remove(fieldName))
        {
        }
        Node.Remove(fieldName);
    }

    private protected void OverrideDescriptionCore(string description)
    {
        if (description is null)
        {
            throw new ArgumentNullException(nameof(description));
        }

        SetText(JsonPropertyNames.Description, description);
        AddOverrideMarker(JsonPropertyNames.Description);
    }

    private protected void OverrideAnnotationsCore(IEnumerable<OntologyAnnotation> annotations)
    {
        if (annotations is null)
        {
            throw new ArgumentNullException(nameof(annotations));
        }

        var array = new JsonArray();
        foreach (OntologyAnnotation annotation in annotations)
        {
            if (annotation is null)
            {
                throw new ArgumentException("An annotation cannot be null.", nameof(annotations));
            }
            array.Add(Clone(annotation.Node));
        }

        Node[JsonPropertyNames.Annotations] = array;
        AddOverrideMarker(JsonPropertyNames.Annotations);
    }

    private protected void OverrideSynonymsCore(IEnumerable<string> synonyms)
    {
        if (synonyms is null)
        {
            throw new ArgumentNullException(nameof(synonyms));
        }

        var array = new JsonArray();
        foreach (string synonym in synonyms)
        {
            if (synonym is null)
            {
                throw new ArgumentException("A synonym cannot be null.", nameof(synonyms));
            }
            array.Add(JsonValue.Create(synonym));
        }

        Node[JsonPropertyNames.Synonyms] = array;
        AddOverrideMarker(JsonPropertyNames.Synonyms);
    }

    private void AddOverrideMarker(string fieldName)
    {
        IList<string> markers = CreateStringList(JsonPropertyNames.OverriddenMetadataFields);
        if (!markers.Contains(fieldName))
        {
            markers.Add(fieldName);
        }
    }

    internal static bool IsString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) && text is not null;

    internal static void Attach(JsonObject owner, string propertyName, JsonNode node)
    {
        if (ReferenceEquals(owner[propertyName], node))
        {
            return;
        }

        if (node.Parent is not null)
        {
            node = Clone(node);
        }

        owner[propertyName] = node;
    }

    internal static JsonNode Clone(JsonNode node)
    {
        return JsonNode.Parse(node.ToJsonString(JsonOptions), documentOptions: DocumentOptions)!;
    }
}

internal sealed class JsonNodeList<T> : IList<T>
{
    private readonly Func<JsonArray?> _getArray;
    private readonly Func<JsonArray> _getArrayForWrite;
    private readonly Func<JsonNode?, bool> _canProject;
    private readonly Func<JsonNode, T> _project;
    private readonly Func<T, JsonNode> _getNode;
    private readonly Func<JsonNode, T, bool>? _matches;
    private readonly Action<T>? _onItemAdded;

    internal JsonNodeList(
        JsonObject owner,
        string propertyName,
        Func<JsonNode?, bool> canProject,
        Func<JsonNode, T> project,
        Func<T, JsonNode> getNode,
        Func<JsonNode, T, bool>? matches = null,
        Action<T>? onItemAdded = null)
    {
        _getArray = () => owner[propertyName] as JsonArray;
        _getArrayForWrite = () =>
        {
            if (owner[propertyName] is JsonArray array)
            {
                return array;
            }

            if (owner[propertyName] is not null)
            {
                throw new InvalidOperationException($"'{propertyName}' must be an array before it can be edited.");
            }

            array = new JsonArray();
            owner[propertyName] = array;
            return array;
        };
        _canProject = canProject;
        _project = project;
        _getNode = getNode;
        _matches = matches;
        _onItemAdded = onItemAdded;
    }

    internal JsonNodeList(
        Func<JsonArray?> getArray,
        Func<JsonArray> getArrayForWrite,
        Func<JsonNode?, bool> canProject,
        Func<JsonNode, T> project,
        Func<T, JsonNode> getNode,
        Func<JsonNode, T, bool>? matches = null,
        Action<T>? onItemAdded = null)
    {
        _getArray = getArray;
        _getArrayForWrite = getArrayForWrite;
        _canProject = canProject;
        _project = project;
        _getNode = getNode;
        _matches = matches;
        _onItemAdded = onItemAdded;
    }

    public T this[int index]
    {
        get => _project(GetProjectedNode(index));
        set
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            JsonArray? existing = GetArray();
            if (existing is null)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            int rawIndex = GetRawIndex(existing, index);
            JsonNode candidate = _getNode(value);
            if (Matches(existing[rawIndex]!, value))
            {
                return;
            }

            JsonArray array = GetArrayForWrite();
            JsonNode node = PrepareNodeForInsert(array, candidate, ref rawIndex);
            array[rawIndex] = node;
            _onItemAdded?.Invoke(value);
        }
    }

    public int Count => GetArray()?.Count(_canProject) ?? 0;

    public bool IsReadOnly => false;

    public void Add(T item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        JsonNode candidate = _getNode(item);
        JsonArray array = GetArrayForWrite();
        int ignored = array.Count;
        array.Add(PrepareNodeForInsert(array, candidate, ref ignored));
        _onItemAdded?.Invoke(item);
    }

    public void Clear()
    {
        JsonArray? existing = GetArray();
        if (existing is null || !existing.Any(_canProject))
        {
            return;
        }

        JsonArray array = GetArrayForWrite();
        for (int i = array.Count - 1; i >= 0; i--)
        {
            if (_canProject(array[i]))
            {
                array.RemoveAt(i);
            }
        }
    }

    public bool Contains(T item) => IndexOf(item) >= 0;

    public void CopyTo(T[] array, int arrayIndex)
    {
        if (array is null)
        {
            throw new ArgumentNullException(nameof(array));
        }
        if (arrayIndex < 0 || arrayIndex > array.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(arrayIndex));
        }
        if (Count > array.Length - arrayIndex)
        {
            throw new ArgumentException("The destination array has insufficient space.", nameof(array));
        }

        foreach (T item in this)
        {
            array[arrayIndex++] = item;
        }
    }

    public IEnumerator<T> GetEnumerator()
    {
        JsonArray? array = GetArray();
        if (array is null)
        {
            yield break;
        }

        foreach (JsonNode? node in array)
        {
            if (_canProject(node))
            {
                yield return _project(node!);
            }
        }
    }

    public int IndexOf(T item)
    {
        if (item is null)
        {
            return -1;
        }

        int projectedIndex = 0;
        JsonArray? array = GetArray();
        if (array is null)
        {
            return -1;
        }

        foreach (JsonNode? node in array)
        {
            if (!_canProject(node))
            {
                continue;
            }

            if (Matches(node!, item))
            {
                return projectedIndex;
            }

            projectedIndex++;
        }

        return -1;
    }

    public void Insert(int index, T item)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }
        if (index < 0 || index > Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        JsonNode candidate = _getNode(item);
        JsonArray array = GetArrayForWrite();
        int rawIndex = index == Count ? array.Count : GetRawIndex(array, index);
        JsonNode node = PrepareNodeForInsert(array, candidate, ref rawIndex);
        array.Insert(rawIndex, node);
        _onItemAdded?.Invoke(item);
    }

    public bool Remove(T item)
    {
        int index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    public void RemoveAt(int index)
    {
        JsonArray? existing = GetArray();
        if (existing is null)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        int rawIndex = GetRawIndex(existing, index);
        JsonArray array = GetArrayForWrite();
        array.RemoveAt(rawIndex);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private JsonArray? GetArray() => _getArray();

    private JsonArray GetArrayForWrite() => _getArrayForWrite();

    private bool Matches(JsonNode node, T item) =>
        _matches?.Invoke(node, item) ?? ReferenceEquals(node, _getNode(item));

    private JsonNode GetProjectedNode(int index)
    {
        JsonArray? array = GetArray();
        if (array is null)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return array[GetRawIndex(array, index)]!;
    }

    private int GetRawIndex(JsonArray array, int projectedIndex)
    {
        if (projectedIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(projectedIndex));
        }

        int current = 0;
        for (int i = 0; i < array.Count; i++)
        {
            if (!_canProject(array[i]))
            {
                continue;
            }

            if (current == projectedIndex)
            {
                return i;
            }

            current++;
        }

        throw new ArgumentOutOfRangeException(nameof(projectedIndex));
    }

    private static JsonNode PrepareNodeForInsert(JsonArray array, JsonNode node, ref int rawIndex)
    {
        if (ReferenceEquals(node.Parent, array))
        {
            return JsonNodeBackedModel.Clone(node);
        }

        return node.Parent is null ? node : JsonNodeBackedModel.Clone(node);
    }
}

internal static class JsonPropertyNames
{
    internal const string AdditionalBackingTables = "additionalBackingTables";
    internal const string Annotations = "annotations";
    internal const string BackingColumn = "backingColumn";
    internal const string BackingConfiguration = "backingConfiguration";
    internal const string BackingSource = "backingSource";
    internal const string BackingType = "backingType";
    internal const string BackingTable = "backingTable";
    internal const string BackingMeasure = "backingMeasure";
    internal const string BaseEntityType = "baseEntityType";
    internal const string Column = "column";
    internal const string Columns = "columns";
    internal const string CompatibilityLevel = "compatibilityLevel";
    internal const string ComplexDataType = "complexDataType";
    internal const string CrossFilteringBehavior = "crossFilteringBehavior";
    internal const string DataCategory = "dataCategory";
    internal const string DataType = "dataType";
    internal const string DisplayName = "displayName";
    internal const string DisplayNameProperty = "displayNameProperty";
    internal const string DisplayFolder = "displayFolder";
    internal const string Description = "description";
    internal const string Entities = "entities";
    internal const string EntityRelationships = "entityRelationships";
    internal const string Entity = "entity";
    internal const string EntityName = "entityName";
    internal const string ElementType = "elementType";
    internal const string Expression = "expression";
    internal const string Expressions = "expressions";
    internal const string ExpressionSource = "expressionSource";
    internal const string Fields = "fields";
    internal const string FormatString = "formatString";
    internal const string FormatStringDefinition = "formatStringDefinition";
    internal const string FromCardinality = "fromCardinality";
    internal const string FromColumn = "fromColumn";
    internal const string FromColumns = "fromColumns";
    internal const string FromEntity = "fromEntity";
    internal const string FromRelationship = "fromRelationship";
    internal const string FromTable = "fromTable";
    internal const string KeyProperties = "keyProperties";
    internal const string Kind = "kind";
    internal const string IsActive = "isActive";
    internal const string IsHidden = "isHidden";
    internal const string IsKey = "isKey";
    internal const string IsNullable = "isNullable";
    internal const string IsUnique = "isUnique";
    internal const string Item = "item";
    internal const string ItemId = "itemId";
    internal const string Label = "label";
    internal const string LineageTag = "lineageTag";
    internal const string Model = "model";
    internal const string Mode = "mode";
    internal const string Measure = "measure";
    internal const string Measures = "measures";
    internal const string Metrics = "metrics";
    internal const string Name = "name";
    internal const string Namespace = "namespace";
    internal const string Namespaces = "namespaces";
    internal const string OrderingColumn = "orderingColumn";
    internal const string OverriddenMetadataFields = "overriddenMetadataFields";
    internal const string Partitions = "partitions";
    internal const string Properties = "properties";
    internal const string Property = "property";
    internal const string PropertyScope = "propertyScope";
    internal const string Redefines = "redefines";
    internal const string ReferencedEntities = "referencedEntities";
    internal const string ReferencedRelationships = "referencedRelationships";
    internal const string ResourceLinks = "resourceLinks";
    internal const string ReusableProperties = "reusableProperties";
    internal const string ReusableProperty = "reusableProperty";
    internal const string Relationship = "relationship";
    internal const string Relationships = "relationships";
    internal const string Rules = "rules";
    internal const string SchemaName = "schemaName";
    internal const string Source = "source";
    internal const string SourceColumn = "sourceColumn";
    internal const string SourceLineageTag = "sourceLineageTag";
    internal const string Statement = "statement";
    internal const string Synonyms = "synonyms";
    internal const string Table = "table";
    internal const string Tables = "tables";
    internal const string TargetScopes = "targetScopes";
    internal const string ToCardinality = "toCardinality";
    internal const string ToColumn = "toColumn";
    internal const string ToColumns = "toColumns";
    internal const string ToEntity = "toEntity";
    internal const string ToRelationship = "toRelationship";
    internal const string ToTable = "toTable";
    internal const string Type = "type";
    internal const string Value = "value";
    internal const string ValueColumn = "valueColumn";
    internal const string ValueBackingConfiguration = "valueBackingConfiguration";
    internal const string VariableReference = "variableReference";
    internal const string WorkspaceId = "workspaceId";
    internal const string Dialect = "dialect";
}
