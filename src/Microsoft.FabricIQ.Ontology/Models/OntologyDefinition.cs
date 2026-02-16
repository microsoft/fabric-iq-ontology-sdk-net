// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents a complete ontology definition, containing entity types and relationship types.
/// This is the top-level model returned when loading an ontology and passed when saving changes.
/// </summary>
/// <remarks>
/// <para>
/// The ontology definition uses a mutable in-memory model. You can modify entity types
/// and relationship types by manipulating the collections directly or using
/// the convenience <c>Add*</c> methods. Changes are persisted to the service when
/// update is called on the client.
/// </para>
/// <para>
/// Data bindings are nested under their owning entity type or relationship type,
/// not stored at the top level of the definition. To add a data binding,
/// use <see cref="EntityType.AddDataBinding"/> or <see cref="RelationshipType.AddDataBinding"/>.
/// </para>
/// </remarks>
public class OntologyDefinition
{
    /// <summary>
    /// Gets or sets the unique Fabric item identifier of the ontology.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the ontology (from the .platform metadata).
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a human-readable description of the ontology.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets the collection of entity types in this ontology.
    /// This collection is mutable; add or remove entity types directly,
    /// or use <see cref="AddEntityType"/> for convenience.
    /// </summary>
    public virtual IList<EntityType> EntityTypes { get; } = new List<EntityType>();

    /// <summary>
    /// Gets the collection of relationship types in this ontology.
    /// This collection is mutable; add or remove relationship types directly,
    /// or use <see cref="AddRelationshipType"/> for convenience.
    /// </summary>
    public virtual IList<RelationshipType> RelationshipTypes { get; } = new List<RelationshipType>();

    /// <summary>
    /// Adds an entity type to the ontology definition.
    /// This is a convenience method equivalent to adding directly to <see cref="EntityTypes"/>.
    /// </summary>
    /// <param name="entityType">The entity type to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entityType"/> is <c>null</c>.</exception>
    public void AddEntityType(EntityType entityType)
    {
        if (entityType is null) throw new ArgumentNullException(nameof(entityType));
        EntityTypes.Add(entityType);
    }

    /// <summary>
    /// Adds a relationship type to the ontology definition.
    /// This is a convenience method equivalent to adding directly to <see cref="RelationshipTypes"/>.
    /// </summary>
    /// <param name="relationshipType">The relationship type to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="relationshipType"/> is <c>null</c>.</exception>
    public void AddRelationshipType(RelationshipType relationshipType)
    {
        if (relationshipType is null) throw new ArgumentNullException(nameof(relationshipType));
        RelationshipTypes.Add(relationshipType);
    }
}
