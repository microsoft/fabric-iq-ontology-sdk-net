// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents a binding configuration that maps an entity type or relationship type
/// to a data source.
/// </summary>
public class Binding
{
    /// <summary>
    /// Gets or sets the unique identifier of the binding.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the binding.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a human-readable description of the binding.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the entity type or relationship type this binding targets.
    /// </summary>
    public virtual string? TargetTypeId { get; set; }

    /// <summary>
    /// Gets or sets the data source identifier (e.g., a lakehouse table, KQL database, etc.).
    /// </summary>
    public virtual string? DataSourceId { get; set; }

    /// <summary>
    /// Gets the collection of property mappings that map source columns to ontology properties.
    /// </summary>
    public virtual IList<PropertyMapping> PropertyMappings { get; } = new List<PropertyMapping>();
}
