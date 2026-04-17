// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents an entity type definition within an ontology.
/// An entity type describes a category of real-world concept (e.g., Pump, Sensor, Store).
/// It standardizes the name, identifiers, properties, and constraints for that concept
/// so that every team in the business shares the same vocabulary.
/// </summary>
public class EntityType
{
    /// <summary>
    /// Gets or sets the unique identifier of the entity type.
    /// This is a positive 64-bit integer, unique across the ontology instance.
    /// </summary>
    public virtual long Id { get; set; } = OntologyIdGenerator.NextEntityTypeId();

    /// <summary>
    /// Gets or sets the programmatic name of the entity type.
    /// Must follow the pattern: <c>^[a-zA-Z][a-zA-Z0-9_-]{0,127}$</c>.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the namespace of the entity type.
    /// Defaults to <c>"usertypes"</c> for custom entity types.
    /// </summary>
    public virtual string Namespace { get; set; } = "usertypes";

    /// <summary>
    /// Gets or sets the namespace type of the entity type.
    /// Defaults to <c>"Custom"</c>.
    /// </summary>
    public virtual string NamespaceType { get; set; } = "Custom";

    /// <summary>
    /// Gets or sets the visibility of the entity type.
    /// Defaults to <c>"Visible"</c>.
    /// </summary>
    public virtual string? Visibility { get; set; } = "Visible";

    /// <summary>
    /// Gets or sets the identifier of the base entity type, if this entity type uses inheritance.
    /// </summary>
    public virtual long? BaseEntityTypeId { get; set; }

    /// <summary>
    /// Gets the list of property IDs that together uniquely identify an entity instance (the entity type key).
    /// This maps to the "entity type key" concept in the UX.
    /// </summary>
    public virtual IList<long> EntityIdParts { get; } = new List<long>();

    /// <summary>
    /// Gets or sets the ID of the property used as the display name for entity instances.
    /// This maps to the "Instance display name" concept in the UX.
    /// </summary>
    public virtual long? DisplayNamePropertyId { get; set; }

    /// <summary>
    /// Gets the collection of static property definitions for this entity type.
    /// These are descriptive attributes bound to non-time-series data sources.
    /// </summary>
    public virtual IList<EntityTypeProperty> Properties { get; } = new List<EntityTypeProperty>();

    /// <summary>
    /// Gets the collection of time-series property definitions for this entity type.
    /// These are streaming or historical data properties (e.g., sensor readings).
    /// </summary>
    public virtual IList<EntityTypeProperty> TimeSeriesProperties { get; } = new List<EntityTypeProperty>();

    /// <summary>
    /// Gets the collection of data bindings for this entity type.
    /// Each data binding connects the entity type's properties to a data source table.
    /// </summary>
    public virtual IList<DataBinding> DataBindings { get; } = new List<DataBinding>();

    /// <summary>
    /// Adds a static property to this entity type.
    /// </summary>
    /// <param name="property">The property to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <c>null</c>.</exception>
    public void AddProperty(EntityTypeProperty property)
    {
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }

        Properties.Add(property);
    }

    /// <summary>
    /// Adds a time-series property to this entity type.
    /// </summary>
    /// <param name="property">The property to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <c>null</c>.</exception>
    public void AddTimeSeriesProperty(EntityTypeProperty property)
    {
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }

        TimeSeriesProperties.Add(property);
    }

    /// <summary>
    /// Adds a data binding to this entity type.
    /// </summary>
    /// <param name="dataBinding">The data binding to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataBinding"/> is <c>null</c>.</exception>
    public void AddDataBinding(DataBinding dataBinding)
    {
        if (dataBinding is null)
        {
            throw new ArgumentNullException(nameof(dataBinding));
        }

        DataBindings.Add(dataBinding);
    }

    /// <summary>
    /// Gets or sets the raw JSON of the entity type definition as received from the service.
    /// Used internally to preserve unknown properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }

    /// <summary>
    /// Sets the entity type key from the specified property IDs.
    /// </summary>
    /// <param name="propertyIds">One or more property IDs that together uniquely identify an entity instance.</param>
    public void SetEntityKey(params long[] propertyIds)
    {
        if (propertyIds is null)
        {
            throw new ArgumentNullException(nameof(propertyIds));
        }

        ValidateEntityKeyPropertyIds(propertyIds);

        EntityIdParts.Clear();
        foreach (long id in propertyIds)
        {
            EntityIdParts.Add(id);
        }
    }

    /// <summary>
    /// Sets the entity type key from the specified property definitions.
    /// </summary>
    /// <param name="properties">One or more properties that together uniquely identify an entity instance.</param>
    public void SetEntityKey(IEnumerable<EntityTypeProperty> properties)
    {
        if (properties is null)
        {
            throw new ArgumentNullException(nameof(properties));
        }

        var propertyIds = new List<long>();
        foreach (EntityTypeProperty property in properties)
        {
            if (property is null)
            {
                throw new ArgumentException("The properties collection cannot contain null values.", nameof(properties));
            }

            propertyIds.Add(property.Id);
        }

        SetEntityKey(propertyIds.ToArray());
    }

    private void ValidateEntityKeyPropertyIds(IEnumerable<long> propertyIds)
    {
        var availablePropertyIds = new HashSet<long>();

        foreach (EntityTypeProperty property in Properties)
        {
            _ = availablePropertyIds.Add(property.Id);
        }

        foreach (EntityTypeProperty property in TimeSeriesProperties)
        {
            _ = availablePropertyIds.Add(property.Id);
        }

        foreach (long propertyId in propertyIds)
        {
            if (!availablePropertyIds.Contains(propertyId))
            {
                throw new ArgumentException($"Property ID '{propertyId}' does not exist on this entity type.", nameof(propertyIds));
            }
        }
    }
}
