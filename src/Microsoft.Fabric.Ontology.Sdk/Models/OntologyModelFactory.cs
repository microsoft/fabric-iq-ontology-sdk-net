// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Provides factory methods for creating model type instances for use in tests and mocks.
/// </summary>
/// <remarks>
/// Model types in this SDK do not expose public constructors that set all properties.
/// Use this factory to create fully-populated instances when writing unit tests or
/// setting up mock return values.
/// </remarks>
public static class OntologyModelFactory
{
    /// <summary>
    /// Creates a new <see cref="Models.EntityTypeProperty"/> instance with the specified property values.
    /// </summary>
    public static EntityTypeProperty EntityTypeProperty(
        long? id = null,
        string? name = null,
        PropertyValueType? valueType = null,
        long? redefines = null,
        string? baseTypeNamespaceType = null)
    {
        var entityTypeProperty = new EntityTypeProperty
        {
            Name = name,
            ValueType = valueType,
            Redefines = redefines,
            BaseTypeNamespaceType = baseTypeNamespaceType
        };

        if (id.HasValue)
        {
            entityTypeProperty.Id = id.Value;
        }

        return entityTypeProperty;
    }

    /// <summary>
    /// Creates a new <see cref="Models.PropertyBinding"/> instance with the specified property values.
    /// </summary>
    public static PropertyBinding PropertyBinding(
        string? sourceColumnName = null,
        string? targetPropertyId = null)
    {
        return new PropertyBinding
        {
            SourceColumnName = sourceColumnName,
            TargetPropertyId = targetPropertyId
        };
    }

    /// <summary>
    /// Creates a new <see cref="Models.LakehouseTableProperties"/> instance with the specified property values.
    /// </summary>
    public static LakehouseTableProperties LakehouseTableProperties(
        Guid? workspaceId = null,
        Guid? itemId = null,
        string? sourceTableName = null,
        string? sourceSchema = null)
    {
        return new LakehouseTableProperties
        {
            WorkspaceId = workspaceId,
            ItemId = itemId,
            SourceTableName = sourceTableName,
            SourceSchema = sourceSchema
        };
    }

    /// <summary>
    /// Creates a new <see cref="Models.EventhouseTableProperties"/> instance with the specified property values.
    /// </summary>
    public static EventhouseTableProperties EventhouseTableProperties(
        Guid? workspaceId = null,
        Guid? itemId = null,
        string? sourceTableName = null,
        string? clusterUri = null,
        string? databaseName = null)
    {
        return new EventhouseTableProperties
        {
            WorkspaceId = workspaceId,
            ItemId = itemId,
            SourceTableName = sourceTableName,
            ClusterUri = clusterUri,
            DatabaseName = databaseName
        };
    }

    /// <summary>
    /// Creates a new <see cref="Models.DataBinding"/> instance with the specified property values.
    /// </summary>
    public static DataBinding DataBinding(
        Guid? id = null,
        DataBindingType? dataBindingType = null,
        string? timestampColumnName = null,
        DataSourceProperties? sourceTableProperties = null,
        IEnumerable<PropertyBinding>? propertyBindings = null)
    {
        var binding = new DataBinding
        {
            Id = id,
            DataBindingType = dataBindingType,
            TimestampColumnName = timestampColumnName,
            SourceTableProperties = sourceTableProperties
        };

        if (propertyBindings != null)
        {
            foreach (PropertyBinding pb in propertyBindings)
            {
                binding.PropertyBindings.Add(pb);
            }
        }

        return binding;
    }

    /// <summary>
    /// Creates a new <see cref="Models.RelationshipDataBinding"/> instance with the specified property values.
    /// </summary>
    public static RelationshipDataBinding RelationshipDataBinding(
        Guid? id = null,
        LakehouseTableProperties? dataSource = null,
        IEnumerable<PropertyBinding>? sourceKeyBindings = null,
        IEnumerable<PropertyBinding>? targetKeyBindings = null)
    {
        var binding = new RelationshipDataBinding
        {
            Id = id,
            DataSource = dataSource
        };

        if (sourceKeyBindings != null)
        {
            foreach (PropertyBinding pb in sourceKeyBindings)
            {
                binding.SourceKeyBindings.Add(pb);
            }
        }

        if (targetKeyBindings != null)
        {
            foreach (PropertyBinding pb in targetKeyBindings)
            {
                binding.TargetKeyBindings.Add(pb);
            }
        }

        return binding;
    }

    /// <summary>
    /// Creates a new <see cref="Models.EntityType"/> instance with the specified property values.
    /// </summary>
    public static EntityType EntityType(
        long? id = null,
        string? name = null,
        string? @namespace = null,
        string? namespaceType = null,
        string? visibility = null,
        long? baseEntityTypeId = null,
        long? displayNamePropertyId = null,
        IEnumerable<long>? entityIdParts = null,
        IEnumerable<EntityTypeProperty>? properties = null,
        IEnumerable<EntityTypeProperty>? timeSeriesProperties = null,
        IEnumerable<DataBinding>? dataBindings = null)
    {
        var entityType = new EntityType
        {
            Name = name,
            BaseEntityTypeId = baseEntityTypeId,
            DisplayNamePropertyId = displayNamePropertyId
        };

        if (id.HasValue)
        {
            entityType.Id = id.Value;
        }

        if (@namespace != null)
        {
            entityType.Namespace = @namespace;
        }

        if (namespaceType != null)
        {
            entityType.NamespaceType = namespaceType;
        }

        if (visibility != null)
        {
            entityType.Visibility = visibility;
        }

        if (entityIdParts != null)
        {
            foreach (long part in entityIdParts)
            {
                entityType.EntityIdParts.Add(part);
            }
        }

        if (properties != null)
        {
            foreach (EntityTypeProperty prop in properties)
            {
                entityType.Properties.Add(prop);
            }
        }

        if (timeSeriesProperties != null)
        {
            foreach (EntityTypeProperty prop in timeSeriesProperties)
            {
                entityType.TimeSeriesProperties.Add(prop);
            }
        }

        if (dataBindings != null)
        {
            foreach (DataBinding db in dataBindings)
            {
                entityType.DataBindings.Add(db);
            }
        }

        return entityType;
    }

    /// <summary>
    /// Creates a new <see cref="Models.RelationshipType"/> instance with the specified property values.
    /// </summary>
    public static RelationshipType RelationshipType(
        long? id = null,
        string? name = null,
        string? @namespace = null,
        string? namespaceType = null,
        long? sourceEntityTypeId = null,
        long? targetEntityTypeId = null,
        IEnumerable<RelationshipDataBinding>? dataBindings = null)
    {
        var relationshipType = new RelationshipType
        {
            Name = name,
            SourceEntityTypeId = sourceEntityTypeId,
            TargetEntityTypeId = targetEntityTypeId
        };

        if (id.HasValue)
        {
            relationshipType.Id = id.Value;
        }

        if (@namespace != null)
        {
            relationshipType.Namespace = @namespace;
        }

        if (namespaceType != null)
        {
            relationshipType.NamespaceType = namespaceType;
        }

        if (dataBindings != null)
        {
            foreach (RelationshipDataBinding db in dataBindings)
            {
                relationshipType.DataBindings.Add(db);
            }
        }

        return relationshipType;
    }

    /// <summary>
    /// Creates a new <see cref="Models.Ontology"/> instance with the specified property values.
    /// </summary>
    public static Ontology Ontology(
        string? id = null,
        string? displayName = null,
        string? description = null,
        IEnumerable<EntityType>? entityTypes = null,
        IEnumerable<RelationshipType>? relationshipTypes = null)
    {
        var ontology = new Ontology
        {
            Id = id,
            DisplayName = displayName,
            Description = description
        };

        if (entityTypes != null)
        {
            foreach (EntityType et in entityTypes)
            {
                ontology.EntityTypes.Add(et);
            }
        }

        if (relationshipTypes != null)
        {
            foreach (RelationshipType rt in relationshipTypes)
            {
                ontology.RelationshipTypes.Add(rt);
            }
        }

        return ontology;
    }

    /// <summary>
    /// Creates a new <see cref="Models.OntologyReference"/> instance with the specified property values.
    /// </summary>
    public static OntologyReference OntologyReference(
        string? id = null,
        string? displayName = null,
        string? description = null,
        string? workspaceId = null,
        string? folderId = null)
    {
        return new OntologyReference
        {
            Id = id,
            DisplayName = displayName,
            Description = description,
            WorkspaceId = workspaceId,
            FolderId = folderId
        };
    }
}
