// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a backing table.
/// </summary>
public class OntologyTable : JsonNodeBackedModel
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
    /// Gets or sets the entity description.
    /// </summary>
    public virtual string? Description
    {
        get => GetString(JsonPropertyNames.Description);
        set => SetString(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets the table columns.
    /// </summary>
    public virtual IList<OntologyColumn> Columns => new JsonNodeList<OntologyColumn>(
        Node,
        JsonPropertyNames.Columns,
        HasProjectableName,
        node => new OntologyColumn((JsonObject)node),
        value => value.Node);

    /// <summary>
    /// Gets the table partitions.
    /// </summary>
    public virtual IList<OntologyPartition> Partitions => new JsonNodeList<OntologyPartition>(
        Node,
        JsonPropertyNames.Partitions,
        HasProjectableName,
        node => new OntologyPartition((JsonObject)node),
        value => value.Node);

    /// <summary>
    /// Adds a column.
    /// </summary>
    public void AddColumn(OntologyColumn column) =>
        Columns.Add(column ?? throw new ArgumentNullException(nameof(column)));

    /// <summary>
    /// Adds a partition.
    /// </summary>
    public void AddPartition(OntologyPartition partition) =>
        Partitions.Add(partition ?? throw new ArgumentNullException(nameof(partition)));
}

/// <summary>
/// Represents a table column.
/// </summary>
public class OntologyColumn : JsonNodeBackedModel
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
public class OntologyPartition : JsonNodeBackedModel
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
        get => GetObject(JsonPropertyNames.Source, node => new PartitionSource(node))?.Type;
        set
        {
            JsonObject source = GetOrCreateSource();
            source[JsonPropertyNames.Type] = value is null ? null : JsonValue.Create(value);
        }
    }

    /// <summary>
    /// Gets or sets the partition source expression.
    /// </summary>
    public virtual string? SourceExpression
    {
        get => GetObject(JsonPropertyNames.Source, node => new PartitionSource(node))?.Expression;
        set
        {
            JsonObject source = GetOrCreateSource();
            source[JsonPropertyNames.Expression] = value is null ? null : JsonValue.Create(value);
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

    private sealed class PartitionSource : JsonNodeBackedModel
    {
        internal PartitionSource(JsonObject node)
            : base(node)
        {
        }

        internal string? Type => GetString(JsonPropertyNames.Type);

        internal string? Expression => GetString(JsonPropertyNames.Expression);
    }
}

/// <summary>
/// Represents a relationship between two table columns.
/// </summary>
public class OntologyTableRelationship : JsonNodeBackedModel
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
public class OntologyEntity : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty entity.
    /// </summary>
    public OntologyEntity()
    {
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
        set => SetString(JsonPropertyNames.Name, value);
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
    /// Gets or sets the display-name property.
    /// </summary>
    public virtual string? DisplayNameProperty
    {
        get => GetString(JsonPropertyNames.DisplayNameProperty);
        set => SetString(JsonPropertyNames.DisplayNameProperty, value);
    }

    /// <summary>
    /// Gets the entity key property names.
    /// </summary>
    public virtual IList<string> KeyProperties => new JsonNodeList<string>(
        Node,
        JsonPropertyNames.KeyProperties,
        node => node is JsonValue value && value.TryGetValue(out string? _),
        node => node.GetValue<string>(),
        value => JsonValue.Create(value)!);

    /// <summary>
    /// Gets the entity properties.
    /// </summary>
    public virtual IList<OntologyEntityProperty> Properties => new JsonNodeList<OntologyEntityProperty>(
        Node,
        JsonPropertyNames.Properties,
        HasProjectableName,
        node => new OntologyEntityProperty((JsonObject)node),
        value => value.Node);

    /// <summary>
    /// Adds an entity property.
    /// </summary>
    public void AddProperty(OntologyEntityProperty property) =>
        Properties.Add(property ?? throw new ArgumentNullException(nameof(property)));
}

/// <summary>
/// Represents an entity property.
/// </summary>
public class OntologyEntityProperty : JsonNodeBackedModel
{
    /// <summary>
    /// Initializes an empty entity property.
    /// </summary>
    public OntologyEntityProperty()
    {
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

    /// <summary>
    /// Gets or sets the backing column reference.
    /// </summary>
    public virtual OntologyColumnReference? BackingColumn
    {
        get => GetObject(JsonPropertyNames.BackingColumn, node => new OntologyColumnReference(node));
        set => SetObject(JsonPropertyNames.BackingColumn, value);
    }
}

/// <summary>
/// Identifies a column by table and column name.
/// </summary>
public class OntologyColumnReference : JsonNodeBackedModel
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
public class OntologyEntityRelationship : JsonNodeBackedModel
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
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>
    /// Gets or sets the source entity name.
    /// </summary>
    public virtual string? FromEntity
    {
        get => GetString(JsonPropertyNames.FromEntity);
        set => SetString(JsonPropertyNames.FromEntity, value);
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
    /// Gets or sets the relationship backing configuration.
    /// </summary>
    public virtual OntologyEntityRelationshipBackingConfiguration? BackingConfiguration
    {
        get => GetObject(
            JsonPropertyNames.BackingConfiguration,
            node => new OntologyEntityRelationshipBackingConfiguration(node));
        set => SetObject(JsonPropertyNames.BackingConfiguration, value);
    }
}

/// <summary>
/// Describes how an entity relationship maps to tabular model objects.
/// </summary>
public class OntologyEntityRelationshipBackingConfiguration : JsonNodeBackedModel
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
    public virtual string? BackingType
    {
        get => GetString(JsonPropertyNames.BackingType);
        set => SetString(JsonPropertyNames.BackingType, value);
    }

    /// <summary>
    /// Gets or sets the backing source name.
    /// </summary>
    public virtual string? BackingSource
    {
        get => GetString(JsonPropertyNames.BackingSource);
        set => SetString(JsonPropertyNames.BackingSource, value);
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
