// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Microsoft.FabricIQ.Ontology.Models;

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
    /// Creates a new <see cref="EntityType"/> instance with the specified property values.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="description">A description of the entity type.</param>
    /// <param name="extendsEntityTypeId">The parent entity type identifier, if any.</param>
    /// <param name="properties">The property definitions, if any.</param>
    /// <returns>A new <see cref="EntityType"/> instance.</returns>
    public static EntityType EntityType(
        string? id = null,
        string? displayName = null,
        string? description = null,
        string? extendsEntityTypeId = null,
        IEnumerable<PropertyDefinition>? properties = null)
    {
        var entityType = new EntityType
        {
            Id = id,
            DisplayName = displayName,
            Description = description,
            ExtendsEntityTypeId = extendsEntityTypeId
        };

        if (properties != null)
        {
            foreach (PropertyDefinition prop in properties)
            {
                entityType.Properties.Add(prop);
            }
        }

        return entityType;
    }

    /// <summary>
    /// Creates a new <see cref="RelationshipType"/> instance with the specified property values.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="description">A description of the relationship type.</param>
    /// <param name="sourceEntityTypeId">The source entity type identifier.</param>
    /// <param name="targetEntityTypeId">The target entity type identifier.</param>
    /// <param name="properties">The property definitions, if any.</param>
    /// <returns>A new <see cref="RelationshipType"/> instance.</returns>
    public static RelationshipType RelationshipType(
        string? id = null,
        string? displayName = null,
        string? description = null,
        string? sourceEntityTypeId = null,
        string? targetEntityTypeId = null,
        IEnumerable<PropertyDefinition>? properties = null)
    {
        var relationshipType = new RelationshipType
        {
            Id = id,
            DisplayName = displayName,
            Description = description,
            SourceEntityTypeId = sourceEntityTypeId,
            TargetEntityTypeId = targetEntityTypeId
        };

        if (properties != null)
        {
            foreach (PropertyDefinition prop in properties)
            {
                relationshipType.Properties.Add(prop);
            }
        }

        return relationshipType;
    }

    /// <summary>
    /// Creates a new <see cref="Binding"/> instance with the specified property values.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="description">A description of the binding.</param>
    /// <param name="targetTypeId">The target type identifier.</param>
    /// <param name="dataSourceId">The data source identifier.</param>
    /// <param name="propertyMappings">The property mappings, if any.</param>
    /// <returns>A new <see cref="Binding"/> instance.</returns>
    public static Binding Binding(
        string? id = null,
        string? displayName = null,
        string? description = null,
        string? targetTypeId = null,
        string? dataSourceId = null,
        IEnumerable<PropertyMapping>? propertyMappings = null)
    {
        var binding = new Binding
        {
            Id = id,
            DisplayName = displayName,
            Description = description,
            TargetTypeId = targetTypeId,
            DataSourceId = dataSourceId
        };

        if (propertyMappings != null)
        {
            foreach (PropertyMapping mapping in propertyMappings)
            {
                binding.PropertyMappings.Add(mapping);
            }
        }

        return binding;
    }

    /// <summary>
    /// Creates a new <see cref="PropertyDefinition"/> instance with the specified property values.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="description">A description of the property.</param>
    /// <param name="dataType">The data type of the property.</param>
    /// <param name="isRequired">Whether the property is required.</param>
    /// <returns>A new <see cref="PropertyDefinition"/> instance.</returns>
    public static PropertyDefinition PropertyDefinition(
        string? name = null,
        string? displayName = null,
        string? description = null,
        string? dataType = null,
        bool isRequired = false)
    {
        return new PropertyDefinition
        {
            Name = name,
            DisplayName = displayName,
            Description = description,
            DataType = dataType,
            IsRequired = isRequired
        };
    }

    /// <summary>
    /// Creates a new <see cref="PropertyMapping"/> instance with the specified property values.
    /// </summary>
    /// <param name="propertyName">The ontology property name.</param>
    /// <param name="sourceColumnName">The data source column name.</param>
    /// <returns>A new <see cref="PropertyMapping"/> instance.</returns>
    public static PropertyMapping PropertyMapping(
        string? propertyName = null,
        string? sourceColumnName = null)
    {
        return new PropertyMapping
        {
            PropertyName = propertyName,
            SourceColumnName = sourceColumnName
        };
    }

    /// <summary>
    /// Creates a new <see cref="OntologyDefinition"/> instance with the specified property values.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="description">A description of the ontology.</param>
    /// <param name="entityTypes">The entity types, if any.</param>
    /// <param name="relationshipTypes">The relationship types, if any.</param>
    /// <param name="bindings">The bindings, if any.</param>
    /// <returns>A new <see cref="OntologyDefinition"/> instance.</returns>
    public static OntologyDefinition OntologyDefinition(
        string? id = null,
        string? displayName = null,
        string? description = null,
        IEnumerable<EntityType>? entityTypes = null,
        IEnumerable<RelationshipType>? relationshipTypes = null,
        IEnumerable<Binding>? bindings = null)
    {
        var definition = new OntologyDefinition
        {
            Id = id,
            DisplayName = displayName,
            Description = description
        };

        if (entityTypes != null)
        {
            foreach (EntityType et in entityTypes)
            {
                definition.EntityTypes.Add(et);
            }
        }

        if (relationshipTypes != null)
        {
            foreach (RelationshipType rt in relationshipTypes)
            {
                definition.RelationshipTypes.Add(rt);
            }
        }

        if (bindings != null)
        {
            foreach (Binding b in bindings)
            {
                definition.Bindings.Add(b);
            }
        }

        return definition;
    }
}
