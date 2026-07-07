// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// A reference to a column on a backing table, identified by table and column name.
/// This is how a TMSL++ entity property points at the column that backs it.
/// </summary>
public class OntologyColumnReference
{
    /// <summary>
    /// Gets or sets the name of the backing table.
    /// </summary>
    public virtual string? Table { get; set; }

    /// <summary>
    /// Gets or sets the name of the backing column within <see cref="Table"/>.
    /// </summary>
    public virtual string? Column { get; set; }
}
