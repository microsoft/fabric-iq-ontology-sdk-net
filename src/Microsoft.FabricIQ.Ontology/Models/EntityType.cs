// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents an entity type definition within an ontology.
/// An entity type describes a category of real-world concept (e.g., Pump, Valve, Building).
/// </summary>
public class EntityType
{
    /// <summary>
    /// Gets or sets the unique identifier of the entity type.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the entity type.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a human-readable description of the entity type.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets the collection of property definitions for this entity type.
    /// This collection is mutable; add or remove properties directly.
    /// </summary>
    public virtual IList<PropertyDefinition> Properties { get; } = new List<PropertyDefinition>();

    /// <summary>
    /// Gets or sets the identifier of the parent entity type, if this entity type uses inheritance.
    /// </summary>
    public virtual string? ExtendsEntityTypeId { get; set; }
}
