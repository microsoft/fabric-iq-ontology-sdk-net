// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a relationship type definition within an ontology.
/// A relationship type defines a typed, directional link between a source and target entity type
/// (e.g., "drives", "contains", "soldIn").
/// </summary>
public class RelationshipType
{
    /// <summary>
    /// Gets or sets the unique identifier of the relationship type.
    /// This is a positive 64-bit integer, unique across the ontology instance.
    /// </summary>
    public virtual long Id { get; set; } = OntologyIdGenerator.NextRelationshipTypeId();

    /// <summary>
    /// Gets or sets the programmatic name of the relationship type.
    /// Must follow the pattern: <c>^[a-zA-Z][a-zA-Z0-9_-]{0,127}$</c>.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the namespace of the relationship type.
    /// Defaults to <c>"usertypes"</c> for custom relationship types.
    /// </summary>
    public virtual string Namespace { get; set; } = "usertypes";

    /// <summary>
    /// Gets or sets the namespace type of the relationship type.
    /// Defaults to <c>"Custom"</c>.
    /// </summary>
    public virtual string NamespaceType { get; set; } = "Custom";

    /// <summary>
    /// Gets or sets the identifier of the source entity type.
    /// </summary>
    public virtual long? SourceEntityTypeId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the target entity type.
    /// </summary>
    public virtual long? TargetEntityTypeId { get; set; }

    /// <summary>
    /// Gets the collection of data bindings for this relationship type.
    /// Each data binding (called a "contextualization" in the backend API) specifies a source table
    /// with columns that identify instances of the source and target entity types.
    /// </summary>
    public virtual IList<RelationshipDataBinding> DataBindings { get; } = new List<RelationshipDataBinding>();

    /// <summary>
    /// Gets or sets the raw JSON of this relationship type definition as received from the service.
    /// Used internally to preserve unknown top-level properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of the <c>source</c> sub-object as received from the service.
    /// Used internally to preserve unknown source-endpoint properties during round-trips.
    /// </summary>
    internal string? SourceRawJson { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of the <c>target</c> sub-object as received from the service.
    /// Used internally to preserve unknown target-endpoint properties during round-trips.
    /// </summary>
    internal string? TargetRawJson { get; set; }

    /// <summary>
    /// Adds a data binding to this relationship type.
    /// </summary>
    /// <param name="dataBinding">The data binding to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataBinding"/> is <c>null</c>.</exception>
    public void AddDataBinding(RelationshipDataBinding dataBinding)
    {
        if (dataBinding is null)
        {
            throw new ArgumentNullException(nameof(dataBinding));
        }

        DataBindings.Add(dataBinding);
    }
}
