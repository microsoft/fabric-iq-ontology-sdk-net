// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents a mapping between a data source column and an ontology property within a binding.
/// </summary>
public class PropertyMapping
{
    /// <summary>
    /// Gets or sets the name of the ontology property being mapped.
    /// </summary>
    public virtual string? PropertyName { get; set; }

    /// <summary>
    /// Gets or sets the name of the source column in the data source.
    /// </summary>
    public virtual string? SourceColumnName { get; set; }
}
