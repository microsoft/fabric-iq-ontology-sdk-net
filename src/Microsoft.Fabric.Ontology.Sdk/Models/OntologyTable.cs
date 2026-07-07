// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a backing table in the ontology model — a TMSL++/TOM table with columns
/// and partitions. Entity properties bind to columns on these tables.
/// </summary>
public class OntologyTable
{
    /// <summary>
    /// Gets or sets the table name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets the columns defined on this table.
    /// </summary>
    public virtual IList<OntologyColumn> Columns { get; } = new List<OntologyColumn>();

    /// <summary>
    /// Gets the partitions defined on this table.
    /// </summary>
    public virtual IList<OntologyPartition> Partitions { get; } = new List<OntologyPartition>();

    /// <summary>
    /// Adds a column to this table.
    /// </summary>
    /// <param name="column">The column to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is <c>null</c>.</exception>
    public void AddColumn(OntologyColumn column)
    {
        if (column is null)
        {
            throw new ArgumentNullException(nameof(column));
        }

        Columns.Add(column);
    }

    /// <summary>
    /// Adds a partition to this table.
    /// </summary>
    /// <param name="partition">The partition to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="partition"/> is <c>null</c>.</exception>
    public void AddPartition(OntologyPartition partition)
    {
        if (partition is null)
        {
            throw new ArgumentNullException(nameof(partition));
        }

        Partitions.Add(partition);
    }
}
