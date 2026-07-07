// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a relationship between two backing tables in the ontology model
/// (a TMSL++/TOM table relationship joining a column on one table to a column on another).
/// </summary>
public class OntologyRelationship
{
    /// <summary>
    /// Gets or sets the relationship name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the name of the table on the "from" side of the relationship.
    /// </summary>
    public virtual string? FromTable { get; set; }

    /// <summary>
    /// Gets or sets the name of the column on the "from" side of the relationship.
    /// </summary>
    public virtual string? FromColumn { get; set; }

    /// <summary>
    /// Gets or sets the name of the table on the "to" side of the relationship.
    /// </summary>
    public virtual string? ToTable { get; set; }

    /// <summary>
    /// Gets or sets the name of the column on the "to" side of the relationship.
    /// </summary>
    public virtual string? ToColumn { get; set; }
}
