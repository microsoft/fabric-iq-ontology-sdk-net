// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Base class for typed objects that directly mutate an owned JSON object.
/// </summary>
public abstract class JsonNodeBackedModel
{
    private protected JsonNodeBackedModel()
        : this(new JsonObject())
    {
    }

    private protected JsonNodeBackedModel(JsonObject node)
    {
        Node = node ?? throw new ArgumentNullException(nameof(node));
    }

    internal JsonObject Node { get; }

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

    private protected OntologyQualifiedName? GetQualifiedName()
    {
        string? wireName = GetString(JsonPropertyNames.Name);
        string? @namespace = GetString(JsonPropertyNames.Namespace);
        string? displayName = GetString(JsonPropertyNames.DisplayName);
        if (displayName is not null)
        {
            return new OntologyQualifiedName(
                @namespace ?? OntologyQualifiedName.DefaultNamespace,
                displayName);
        }

        return wireName is null ? null : OntologyQualifiedName.Parse(wireName);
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
        return value is null ? null : OntologyQualifiedName.Parse(value);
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
        return Node[propertyName] is JsonObject value ? factory(value) : null;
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

    internal static bool HasProjectableName(JsonNode? node)
    {
        if (node is not JsonObject value)
        {
            return false;
        }

        return value[JsonPropertyNames.Name] is JsonValue jsonValue
            && jsonValue.TryGetValue(out string? name)
            && name is not null;
    }

    internal static void Attach(JsonObject owner, string propertyName, JsonNode node)
    {
        if (node.Parent is not null)
        {
            node = Clone(node);
        }

        owner[propertyName] = node;
    }

    internal static JsonNode Clone(JsonNode node)
    {
        return JsonNode.Parse(node.ToJsonString())!;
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
    private readonly Action<JsonArray, JsonNode, int?>? _validateWrite;

    internal JsonNodeList(
        JsonObject owner,
        string propertyName,
        Func<JsonNode?, bool> canProject,
        Func<JsonNode, T> project,
        Func<T, JsonNode> getNode,
        Func<JsonNode, T, bool>? matches = null,
        Action<JsonArray, JsonNode, int?>? validateWrite = null)
    {
        _getArray = () => owner[propertyName] as JsonArray;
        _getArrayForWrite = () =>
        {
            if (owner[propertyName] is JsonArray array)
            {
                return array;
            }

            array = new JsonArray();
            owner[propertyName] = array;
            return array;
        };
        _canProject = canProject;
        _project = project;
        _getNode = getNode;
        _matches = matches;
        _validateWrite = validateWrite;
    }

    internal JsonNodeList(
        Func<JsonArray?> getArray,
        Func<JsonArray> getArrayForWrite,
        Func<JsonNode?, bool> canProject,
        Func<JsonNode, T> project,
        Func<T, JsonNode> getNode,
        Func<JsonNode, T, bool>? matches = null,
        Action<JsonArray, JsonNode, int?>? validateWrite = null)
    {
        _getArray = getArray;
        _getArrayForWrite = getArrayForWrite;
        _canProject = canProject;
        _project = project;
        _getNode = getNode;
        _matches = matches;
        _validateWrite = validateWrite;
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
            if (Matches(existing[rawIndex]!, value))
            {
                return;
            }

            JsonNode candidate = _getNode(value);
            _validateWrite?.Invoke(existing, candidate, rawIndex);
            JsonArray array = GetArrayForWrite();
            JsonNode node = PrepareNodeForInsert(array, candidate, ref rawIndex);
            array[rawIndex] = node;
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
        _validateWrite?.Invoke(GetArray() ?? new JsonArray(), candidate, null);
        JsonArray array = GetArrayForWrite();
        int ignored = array.Count;
        array.Add(PrepareNodeForInsert(array, candidate, ref ignored));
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

        JsonArray? existing = GetArray();
        JsonNode candidate = _getNode(item);
        _validateWrite?.Invoke(existing ?? new JsonArray(), candidate, null);
        JsonArray array = GetArrayForWrite();
        int rawIndex = index == Count ? array.Count : GetRawIndex(array, index);
        JsonNode node = PrepareNodeForInsert(array, candidate, ref rawIndex);
        array.Insert(rawIndex, node);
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
    internal const string Column = "column";
    internal const string Columns = "columns";
    internal const string CompatibilityLevel = "compatibilityLevel";
    internal const string DataType = "dataType";
    internal const string DisplayName = "displayName";
    internal const string DisplayNameProperty = "displayNameProperty";
    internal const string Description = "description";
    internal const string Entities = "entities";
    internal const string EntityRelationships = "entityRelationships";
    internal const string Expression = "expression";
    internal const string FromColumn = "fromColumn";
    internal const string FromEntity = "fromEntity";
    internal const string FromRelationship = "fromRelationship";
    internal const string FromTable = "fromTable";
    internal const string KeyProperties = "keyProperties";
    internal const string LineageTag = "lineageTag";
    internal const string Model = "model";
    internal const string Name = "name";
    internal const string Namespace = "namespace";
    internal const string Partitions = "partitions";
    internal const string Properties = "properties";
    internal const string Relationship = "relationship";
    internal const string Relationships = "relationships";
    internal const string Source = "source";
    internal const string Synonyms = "synonyms";
    internal const string Table = "table";
    internal const string Tables = "tables";
    internal const string ToColumn = "toColumn";
    internal const string ToEntity = "toEntity";
    internal const string ToRelationship = "toRelationship";
    internal const string ToTable = "toTable";
    internal const string Type = "type";
    internal const string Value = "value";
    internal const string ValueColumn = "valueColumn";
}
