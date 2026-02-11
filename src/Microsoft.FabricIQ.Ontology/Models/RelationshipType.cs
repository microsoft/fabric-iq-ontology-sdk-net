// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents a relationship type definition within an ontology.
/// A relationship type defines a directed association between a source and target entity type.
/// </summary>
public class RelationshipType
{
    /// <summary>
    /// Gets or sets the unique identifier of the relationship type.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the relationship type.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a human-readable description of the relationship type.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the source entity type.
    /// </summary>
    public virtual string? SourceEntityTypeId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the target entity type.
    /// </summary>
    public virtual string? TargetEntityTypeId { get; set; }

    /// <summary>
    /// Gets the collection of property definitions for this relationship type.
    /// This collection is mutable; add or remove properties directly.
    /// </summary>
    public virtual IList<PropertyDefinition> Properties { get; } = new List<PropertyDefinition>();
}
