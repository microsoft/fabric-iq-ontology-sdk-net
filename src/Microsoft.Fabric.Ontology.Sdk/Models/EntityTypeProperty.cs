// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a property definition on an entity type.
/// Properties are named facts about an entity with a declared value type.
/// </summary>
public class EntityTypeProperty
{
    /// <summary>
    /// Gets or sets the unique identifier of the property.
    /// This is a positive 64-bit integer, unique across the ontology instance.
    /// </summary>
    public virtual long Id { get; set; } = OntologyIdGenerator.NextPropertyId();

    /// <summary>
    /// Gets or sets the programmatic name of the property.
    /// Must follow the pattern: <c>^[a-zA-Z][a-zA-Z0-9_-]{0,127}$</c>.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the value type of the property.
    /// </summary>
    /// <seealso cref="PropertyValueType"/>
    public virtual PropertyValueType? ValueType { get; set; }

    /// <summary>
    /// Gets or sets the ID of an inherited property that this property redefines.
    /// Only applicable when the owning entity type extends a base entity type.
    /// </summary>
    public virtual long? Redefines { get; set; }

    /// <summary>
    /// Gets or sets the namespace of the base entity type whose property is being redefined.
    /// Only applicable when <see cref="Redefines"/> is set.
    /// </summary>
    public virtual string? BaseTypeNamespaceType { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of this property element as received from the service.
    /// Used internally to preserve unknown properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }
}
