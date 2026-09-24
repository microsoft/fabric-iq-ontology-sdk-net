// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Identifies an ontology object by namespace and display name.
/// </summary>
public readonly struct OntologyQualifiedName : IEquatable<OntologyQualifiedName>
{
    private readonly string? _namespace;
    private readonly string? _displayName;

    /// <summary>
    /// The namespace used when the wire name has no namespace prefix.
    /// </summary>
    public const string DefaultNamespace = "default";

    /// <summary>
    /// Initializes a qualified name.
    /// </summary>
    /// <param name="namespace">The unencoded namespace.</param>
    /// <param name="displayName">The unencoded display name.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="namespace"/> or <paramref name="displayName"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="namespace"/> or <paramref name="displayName"/> is empty.
    /// </exception>
    public OntologyQualifiedName(string @namespace, string displayName)
    {
        if (@namespace is null)
        {
            throw new ArgumentNullException(nameof(@namespace));
        }

        if (@namespace.Length == 0)
        {
            throw new ArgumentException("The namespace cannot be empty.", nameof(@namespace));
        }

        if (displayName is null)
        {
            throw new ArgumentNullException(nameof(displayName));
        }

        if (displayName.Length == 0)
        {
            throw new ArgumentException("The display name cannot be empty.", nameof(displayName));
        }

        _namespace = @namespace;
        _displayName = displayName;
    }

    /// <summary>
    /// Gets the unencoded namespace.
    /// </summary>
    public string Namespace => _namespace ?? DefaultNamespace;

    /// <summary>
    /// Gets the unencoded display name.
    /// </summary>
    public string DisplayName => _displayName ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether this is an uninitialized value.
    /// </summary>
    public bool IsEmpty => _displayName is null;

    /// <summary>
    /// Parses a canonical wire name.
    /// </summary>
    /// <param name="name">The encoded wire name to parse.</param>
    /// <returns>The parsed qualified name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="name"/> is not a canonical qualified name.</exception>
    public static OntologyQualifiedName Parse(string name)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        if (!TryParse(name, out OntologyQualifiedName result))
        {
            throw new FormatException($"'{name}' is not a canonical ontology qualified name.");
        }

        return result;
    }

    /// <summary>
    /// Attempts to parse a canonical wire name.
    /// </summary>
    /// <param name="name">The encoded wire name to parse.</param>
    /// <param name="result">
    /// The parsed qualified name when this method returns <see langword="true"/>; otherwise,
    /// the default value.
    /// </param>
    /// <returns><see langword="true"/> when the name was parsed; otherwise, <see langword="false"/>.</returns>
    public static bool TryParse(string? name, out OntologyQualifiedName result)
    {
        result = default;
        if (name is null || name.Length == 0)
        {
            return false;
        }

        int separator = name.IndexOf('#');
        if (separator >= 0 && name.IndexOf('#', separator + 1) >= 0)
        {
            return false;
        }

        string encodedNamespace = separator < 0 ? DefaultNamespace : name.Substring(0, separator);
        string encodedDisplayName = separator < 0 ? name : name.Substring(separator + 1);
        if (!TryDecode(encodedNamespace, out string @namespace)
            || !TryDecode(encodedDisplayName, out string displayName)
            || @namespace.Length == 0
            || displayName.Length == 0)
        {
            return false;
        }

        result = new OntologyQualifiedName(@namespace, displayName);
        return true;
    }

    /// <inheritdoc />
    public bool Equals(OntologyQualifiedName other)
    {
        return string.Equals(Namespace, other.Namespace, StringComparison.Ordinal)
            && string.Equals(DisplayName, other.DisplayName, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is OntologyQualifiedName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            return (StringComparer.Ordinal.GetHashCode(Namespace) * 397)
                ^ StringComparer.Ordinal.GetHashCode(DisplayName);
        }
    }

    /// <summary>Returns the canonical wire name, or an empty string for the default value.</summary>
    /// <returns>The encoded wire name, or an empty string when <see cref="IsEmpty"/> is true.</returns>
    public override string ToString()
    {
        if (IsEmpty)
        {
            return string.Empty;
        }

        string encodedDisplayName = Encode(DisplayName);
        return Namespace == DefaultNamespace
            ? encodedDisplayName
            : $"{Encode(Namespace)}#{encodedDisplayName}";
    }

    /// <summary>
    /// Compares two qualified names.
    /// </summary>
    /// <param name="left">The left qualified name.</param>
    /// <param name="right">The right qualified name.</param>
    /// <returns><see langword="true"/> when the names are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(OntologyQualifiedName left, OntologyQualifiedName right) =>
        left.Equals(right);

    /// <summary>
    /// Compares two qualified names.
    /// </summary>
    /// <param name="left">The left qualified name.</param>
    /// <param name="right">The right qualified name.</param>
    /// <returns><see langword="true"/> when the names differ; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(OntologyQualifiedName left, OntologyQualifiedName right) =>
        !left.Equals(right);

    private static string Encode(string value) =>
        value.Replace("%", "%25").Replace("#", "%23");

    private static bool TryDecode(string value, out string result)
    {
        var decoded = new StringBuilder(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            char character = value[index];
            if (character != '%')
            {
                decoded.Append(character);
                continue;
            }

            if (index + 2 >= value.Length)
            {
                result = string.Empty;
                return false;
            }

            string escape = value.Substring(index, 3);
            if (escape == "%23")
            {
                decoded.Append('#');
            }
            else if (escape == "%25")
            {
                decoded.Append('%');
            }
            else
            {
                result = string.Empty;
                return false;
            }

            index += 2;
        }

        result = decoded.ToString();
        return true;
    }
}

/// <summary>
/// Represents a backing table.
/// </summary>
public partial class OntologyTable : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty table.
    /// </summary>
    public OntologyTable()
    {
    }

    internal OntologyTable(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the table description, retaining an existing string-line array representation.
    /// </summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets the table columns.
    /// </summary>
    public virtual IList<OntologyColumn> Columns =>
        CreateObjectList(JsonPropertyNames.Columns, OntologyColumn.Create);

    /// <summary>
    /// Gets the table partitions.
    /// </summary>
    public virtual IList<OntologyPartition> Partitions =>
        CreateObjectList(JsonPropertyNames.Partitions, node => new OntologyPartition(node));

    /// <summary>
    /// Adds a column.
    /// </summary>
    /// <param name="column">The column to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is <see langword="null"/>.</exception>
    public void AddColumn(OntologyColumn column) =>
        Columns.Add(column ?? throw new ArgumentNullException(nameof(column)));

    /// <summary>
    /// Adds a partition.
    /// </summary>
    /// <param name="partition">The partition to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="partition"/> is <see langword="null"/>.</exception>
    public void AddPartition(OntologyPartition partition) =>
        Partitions.Add(partition ?? throw new ArgumentNullException(nameof(partition)));
}

/// <summary>
/// Represents a table column.
/// </summary>
public partial class OntologyColumn : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty column.
    /// </summary>
    public OntologyColumn()
    {
    }

    internal OntologyColumn(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the column name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the service-defined data type.
    /// </summary>
    public virtual string? DataType
    {
        get => GetString(JsonPropertyNames.DataType);
        set => SetString(JsonPropertyNames.DataType, value);
    }
}

/// <summary>
/// Represents a table partition.
/// </summary>
public partial class OntologyPartition : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty partition.
    /// </summary>
    public OntologyPartition()
    {
    }

    internal OntologyPartition(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the partition name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the service-defined partition source type.
    /// </summary>
    public virtual string? SourceType
    {
        get => Source?.Type;
        set
        {
            JsonObject source = GetOrCreateSource();
            OntologyPartitionSource currentSource = OntologyPartitionSource.Create(source);
            bool migrateInlineExpression = currentSource.Type is null;
            string? inlineExpression = migrateInlineExpression
                ? currentSource.ReadExpression()
                : null;
            source[JsonPropertyNames.Type] = value is null ? null : JsonValue.Create(value);
            if (value == "entity" && migrateInlineExpression)
            {
                var entitySource = new OntologyEntityPartitionSource(source);
                entitySource.ExpressionSource ??= inlineExpression;
                source.Remove(JsonPropertyNames.Expression);
            }
        }
    }

    /// <summary>
    /// Gets or sets the inline M expression or shared expression name for the partition source.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The setter was used with an unrecognized partition source type.
    /// </exception>
    public virtual string? SourceExpression
    {
        get
        {
            OntologyPartitionSource? source = Source;
            return source switch
            {
                OntologyEntityPartitionSource entitySource => entitySource.ExpressionSource,
                OntologyMPartitionSource mSource => mSource.Expression ?? mSource.ExpressionSource,
                OntologyUnknownPartitionSource when source.Type is null => source.ReadExpression(),
                _ => null
            };
        }

        set
        {
            JsonObject source = GetOrCreateSource();
            OntologyPartitionSource partitionSource = OntologyPartitionSource.Create(source);
            switch (partitionSource)
            {
                case OntologyEntityPartitionSource entitySource:
                    entitySource.ExpressionSource = value;
                    break;
                case OntologyMPartitionSource mSource
                    when !source.ContainsKey(JsonPropertyNames.Expression)
                        && source.ContainsKey(JsonPropertyNames.ExpressionSource):
                    mSource.ExpressionSource = value;
                    break;
                case OntologyMPartitionSource:
                case OntologyUnknownPartitionSource when partitionSource.Type is null:
                    partitionSource.WriteExpression(value);
                    break;
                default:
                    throw new NotSupportedException(
                        "SourceExpression cannot edit an unrecognized partition source type.");
            }
        }
    }

    private JsonObject GetOrCreateSource()
    {
        if (Node[JsonPropertyNames.Source] is JsonObject source)
        {
            return source;
        }

        source = new JsonObject();
        Node[JsonPropertyNames.Source] = source;
        return source;
    }

}

/// <summary>
/// Represents a relationship between two table columns.
/// </summary>
public partial class OntologyTableRelationship : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty table relationship.
    /// </summary>
    public OntologyTableRelationship()
    {
    }

    internal OntologyTableRelationship(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the relationship name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the source table name.
    /// </summary>
    public virtual string? FromTable
    {
        get => GetString(JsonPropertyNames.FromTable);
        set => SetString(JsonPropertyNames.FromTable, value);
    }

    /// <summary>
    /// Gets or sets the source column name.
    /// </summary>
    public virtual string? FromColumn
    {
        get => GetString(JsonPropertyNames.FromColumn);
        set => SetString(JsonPropertyNames.FromColumn, value);
    }

    /// <summary>
    /// Gets or sets the target table name.
    /// </summary>
    public virtual string? ToTable
    {
        get => GetString(JsonPropertyNames.ToTable);
        set => SetString(JsonPropertyNames.ToTable, value);
    }

    /// <summary>
    /// Gets or sets the target column name.
    /// </summary>
    public virtual string? ToColumn
    {
        get => GetString(JsonPropertyNames.ToColumn);
        set => SetString(JsonPropertyNames.ToColumn, value);
    }
}

/// <summary>
/// Represents an ontology entity.
/// </summary>
public partial class OntologyEntity : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty entity.
    /// </summary>
    public OntologyEntity()
    {
        SetString(JsonPropertyNames.LineageTag, Guid.NewGuid().ToString("D"));
    }

    internal OntologyEntity(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the entity name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetWireName(value);
    }

    /// <summary>
    /// Gets the server-derived entity namespace.
    /// </summary>
    public virtual string? Namespace => GetQualifiedName()?.Namespace;

    /// <summary>
    /// Gets the server-derived entity display name.
    /// </summary>
    public virtual string? DisplayName => GetQualifiedName()?.DisplayName;

    /// <summary>
    /// Gets or sets the entity lineage tag.
    /// </summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>
    /// Gets or sets the entity qualified name.
    /// </summary>
    public virtual OntologyQualifiedName? QualifiedName
    {
        get => GetQualifiedName();
        set => SetQualifiedName(value);
    }

    /// <summary>
    /// Gets or sets the backing table name.
    /// </summary>
    public virtual string? BackingTable
    {
        get => GetString(JsonPropertyNames.BackingTable);
        set => SetString(JsonPropertyNames.BackingTable, value);
    }

    /// <summary>
    /// Gets or sets the entity description.
    /// </summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets the entity annotations.
    /// </summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>
    /// Gets the entity synonyms.
    /// </summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    /// <summary>
    /// Gets the entity's additional backing tables.
    /// </summary>
    public virtual IList<OntologyAdditionalBackingTable> AdditionalBackingTables =>
        CreateObjectList(JsonPropertyNames.AdditionalBackingTables, node => new OntologyAdditionalBackingTable(node));

    /// <summary>
    /// Gets or sets the display-name property.
    /// </summary>
    public virtual string? DisplayNameProperty
    {
        get => GetString(JsonPropertyNames.DisplayNameProperty);
        set => SetString(JsonPropertyNames.DisplayNameProperty, value);
    }

    /// <summary>
    /// Gets or sets the qualified display-name property reference.
    /// </summary>
    public virtual OntologyQualifiedName? DisplayNamePropertyQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.DisplayNameProperty);
        set => SetQualifiedName(JsonPropertyNames.DisplayNameProperty, value);
    }

    /// <summary>
    /// Gets the entity key property names.
    /// </summary>
    public virtual IList<string> KeyProperties => CreateStringList(JsonPropertyNames.KeyProperties);

    /// <summary>
    /// Gets the entity properties.
    /// </summary>
    public virtual IList<OntologyEntityProperty> Properties =>
        CreateObjectList(JsonPropertyNames.Properties, node => new OntologyEntityProperty(node));

    /// <summary>
    /// Adds an entity property.
    /// </summary>
    /// <param name="property">The entity property to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <see langword="null"/>.</exception>
    public void AddProperty(OntologyEntityProperty property) =>
        Properties.Add(property ?? throw new ArgumentNullException(nameof(property)));
}

/// <summary>
/// Represents an entity property.
/// </summary>
public partial class OntologyEntityProperty : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty entity property.
    /// </summary>
    public OntologyEntityProperty()
    {
        SetString(JsonPropertyNames.LineageTag, Guid.NewGuid().ToString("D"));
    }

    internal OntologyEntityProperty(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the property name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetWireName(value);
    }

    /// <summary>
    /// Gets the property namespace derived from its qualified name.
    /// </summary>
    public virtual string? Namespace => GetQualifiedName()?.Namespace;

    /// <summary>
    /// Gets the property display name derived from its qualified name.
    /// </summary>
    public virtual string? DisplayName => GetQualifiedName()?.DisplayName;

    /// <summary>
    /// Gets or sets the property lineage tag.
    /// </summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>
    /// Gets or sets the property qualified name.
    /// </summary>
    public virtual OntologyQualifiedName? QualifiedName
    {
        get => GetQualifiedName();
        set => SetQualifiedName(value);
    }

    /// <summary>
    /// Gets or sets the service-defined data type.
    /// </summary>
    public virtual string? DataType
    {
        get => GetString(JsonPropertyNames.DataType);
        set => SetString(JsonPropertyNames.DataType, value);
    }

    /// <summary>
    /// Gets or sets the property description.
    /// </summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets the property annotations.
    /// </summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>
    /// Gets the property synonyms.
    /// </summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    /// <summary>
    /// Gets or sets the property backing configuration.
    /// </summary>
    public virtual OntologyEntityPropertyBackingConfiguration? BackingConfiguration
    {
        get => GetObject(
            JsonPropertyNames.BackingConfiguration,
            OntologyEntityPropertyBackingConfiguration.Create);
        set => SetObject(JsonPropertyNames.BackingConfiguration, value);
    }

    /// <summary>
    /// Gets or sets the backing value column.
    /// </summary>
    public virtual OntologyColumnReference? BackingColumn
    {
        get => BackingConfiguration?.ValueColumn
            ?? GetObject(JsonPropertyNames.BackingColumn, node => new OntologyColumnReference(node));
        set
        {
            Node.Remove(JsonPropertyNames.BackingColumn);
            if (value is null)
            {
                SetObject(JsonPropertyNames.BackingConfiguration, null);
                return;
            }

            OntologyEntityPropertyBackingConfiguration configuration =
                BackingConfiguration ?? new OntologyEntityPropertyBackingConfiguration();
            configuration.Type ??= "default";
            configuration.ValueColumn = value;
            SetObject(JsonPropertyNames.BackingConfiguration, configuration);
        }
    }
}

/// <summary>
/// Base model for property bindings. Known subclasses describe default, time-series and struct
/// bindings; unknown variants retain their original JSON.
/// </summary>
/// <remarks>
/// The concrete base constructor and mutable Type/ValueColumn members remain available for source
/// compatibility. Prefer the named variant constructors for new authoring. Changing Type does not
/// delete other fields or convert a binding. General codecs and collections do not enforce binding
/// requirements; Fabric owns authoring-shape and type/reference validation.
/// </remarks>
public partial class OntologyEntityPropertyBackingConfiguration : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty property backing configuration.
    /// </summary>
    public OntologyEntityPropertyBackingConfiguration()
    {
    }

    internal OntologyEntityPropertyBackingConfiguration(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the service-defined backing configuration type.
    /// </summary>
    public virtual string? Type
    {
        get => GetString(JsonPropertyNames.Type);
        set => SetString(JsonPropertyNames.Type, value);
    }

    /// <summary>
    /// Gets or sets the backing value column.
    /// </summary>
    public virtual OntologyColumnReference? ValueColumn
    {
        get => GetObject(JsonPropertyNames.ValueColumn, node => new OntologyColumnReference(node));
        set => SetObject(JsonPropertyNames.ValueColumn, value);
    }
}

/// <summary>
/// Identifies a column by table and column name.
/// </summary>
public partial class OntologyColumnReference : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty column reference.
    /// </summary>
    public OntologyColumnReference()
    {
    }

    internal OntologyColumnReference(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public virtual string? Table
    {
        get => GetString(JsonPropertyNames.Table);
        set => SetString(JsonPropertyNames.Table, value);
    }

    /// <summary>
    /// Gets or sets the column name.
    /// </summary>
    public virtual string? Column
    {
        get => GetString(JsonPropertyNames.Column);
        set => SetString(JsonPropertyNames.Column, value);
    }
}

/// <summary>
/// Represents a typed relationship between two ontology entities.
/// </summary>
public partial class OntologyEntityRelationship : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty entity relationship.
    /// </summary>
    public OntologyEntityRelationship()
    {
    }

    internal OntologyEntityRelationship(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the relationship name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetWireName(value);
    }

    /// <summary>
    /// Gets the server-derived relationship namespace.
    /// </summary>
    public virtual string? Namespace => GetQualifiedName()?.Namespace;

    /// <summary>
    /// Gets the server-derived relationship display name.
    /// </summary>
    public virtual string? DisplayName => GetQualifiedName()?.DisplayName;

    /// <summary>
    /// Gets or sets the relationship lineage tag.
    /// </summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>
    /// Gets or sets the relationship qualified name.
    /// </summary>
    public virtual OntologyQualifiedName? QualifiedName
    {
        get => GetQualifiedName();
        set => SetQualifiedName(value);
    }

    /// <summary>
    /// Gets or sets the relationship description.
    /// </summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets the relationship annotations.
    /// </summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>
    /// Gets the relationship synonyms.
    /// </summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    /// <summary>
    /// Gets or sets the source entity name.
    /// </summary>
    public virtual string? FromEntity
    {
        get => GetString(JsonPropertyNames.FromEntity);
        set => SetString(JsonPropertyNames.FromEntity, value);
    }

    /// <summary>
    /// Gets or sets the qualified source entity reference.
    /// </summary>
    public virtual OntologyQualifiedName? FromEntityQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.FromEntity);
        set => SetQualifiedName(JsonPropertyNames.FromEntity, value);
    }

    /// <summary>
    /// Gets or sets the target entity name.
    /// </summary>
    public virtual string? ToEntity
    {
        get => GetString(JsonPropertyNames.ToEntity);
        set => SetString(JsonPropertyNames.ToEntity, value);
    }

    /// <summary>
    /// Gets or sets the qualified target entity reference.
    /// </summary>
    public virtual OntologyQualifiedName? ToEntityQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.ToEntity);
        set => SetQualifiedName(JsonPropertyNames.ToEntity, value);
    }

    /// <summary>
    /// Gets or sets the relationship backing configuration.
    /// </summary>
    public virtual OntologyEntityRelationshipBackingConfiguration? BackingConfiguration
    {
        get => GetObject(
            JsonPropertyNames.BackingConfiguration,
            OntologyEntityRelationshipBackingConfiguration.Create);
        set => SetObject(JsonPropertyNames.BackingConfiguration, value);
    }
}

/// <summary>
/// Represents a semantic annotation.
/// </summary>
public class OntologyAnnotation : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty annotation.
    /// </summary>
    public OntologyAnnotation()
    {
    }

    internal OntologyAnnotation(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the annotation name.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the annotation value.
    /// </summary>
    public virtual string? Value
    {
        get => GetString(JsonPropertyNames.Value);
        set => SetString(JsonPropertyNames.Value, value);
    }
}

/// <summary>
/// Identifies an additional table and relationship that back an entity.
/// </summary>
public partial class OntologyAdditionalBackingTable : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty additional backing table.
    /// </summary>
    public OntologyAdditionalBackingTable()
    {
    }

    internal OntologyAdditionalBackingTable(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the backing table name.
    /// </summary>
    public virtual string? Table
    {
        get => GetString(JsonPropertyNames.Table);
        set => SetString(JsonPropertyNames.Table, value);
    }

    /// <summary>
    /// Gets or sets the backing relationship name.
    /// </summary>
    public virtual string? Relationship
    {
        get => GetString(JsonPropertyNames.Relationship);
        set => SetString(JsonPropertyNames.Relationship, value);
    }
}

/// <summary>
/// Describes how an entity relationship maps to tabular model objects. Known variants use a
/// physical relationship or a junction table; other variants remain lossless.
/// </summary>
public partial class OntologyEntityRelationshipBackingConfiguration : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty backing configuration.
    /// </summary>
    public OntologyEntityRelationshipBackingConfiguration()
    {
    }

    internal OntologyEntityRelationshipBackingConfiguration(JsonObject node)
        : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the service-defined backing type.
    /// </summary>
    public virtual string? Type
    {
        get => GetString(JsonPropertyNames.Type) ?? GetString(JsonPropertyNames.BackingType);
        set
        {
            SetString(JsonPropertyNames.Type, value);
            Node.Remove(JsonPropertyNames.BackingType);
        }
    }

    /// <summary>
    /// Gets or sets the backing table relationship name.
    /// </summary>
    public virtual string? Relationship
    {
        get => GetString(JsonPropertyNames.Relationship) ?? GetString(JsonPropertyNames.BackingSource);
        set
        {
            SetString(JsonPropertyNames.Relationship, value);
            Node.Remove(JsonPropertyNames.BackingSource);
        }
    }

    /// <summary>
    /// Gets or sets the service-defined backing type.
    /// </summary>
    public virtual string? BackingType
    {
        get => Type;
        set => Type = value;
    }

    /// <summary>
    /// Gets or sets the backing source name.
    /// </summary>
    public virtual string? BackingSource
    {
        get => Relationship;
        set => Relationship = value;
    }

    /// <summary>
    /// Gets or sets the source table relationship name.
    /// </summary>
    public virtual string? FromRelationship
    {
        get => GetString(JsonPropertyNames.FromRelationship);
        set => SetString(JsonPropertyNames.FromRelationship, value);
    }

    /// <summary>
    /// Gets or sets the target table relationship name.
    /// </summary>
    public virtual string? ToRelationship
    {
        get => GetString(JsonPropertyNames.ToRelationship);
        set => SetString(JsonPropertyNames.ToRelationship, value);
    }
}
