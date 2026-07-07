// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents an entity in the ontology (a TMSL++/TOM <c>Entity</c>). An entity describes a
/// category of real-world concept (for example Pump, Sensor, Store) and is backed by a table.
/// Its properties, key, and display name reference other members by name.
/// </summary>
public class OntologyEntity
{
    /// <summary>
    /// Gets or sets the entity name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the name of the table that backs this entity.
    /// </summary>
    public virtual string? BackingTable { get; set; }

    /// <summary>
    /// Gets or sets the name of the property used as the display name for instances of this entity.
    /// </summary>
    public virtual string? DisplayNameProperty { get; set; }

    /// <summary>
    /// Gets the names of the properties that together uniquely identify an instance of this entity
    /// (the entity key).
    /// </summary>
    public virtual IList<string> KeyProperties { get; } = new List<string>();

    /// <summary>
    /// Gets the properties defined on this entity.
    /// </summary>
    public virtual IList<OntologyEntityProperty> Properties { get; } = new List<OntologyEntityProperty>();

    /// <summary>
    /// Adds a property to this entity.
    /// </summary>
    /// <param name="property">The property to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="property"/> is <c>null</c>.</exception>
    public void AddProperty(OntologyEntityProperty property)
    {
        if (property is null)
        {
            throw new ArgumentNullException(nameof(property));
        }

        Properties.Add(property);
    }
}
