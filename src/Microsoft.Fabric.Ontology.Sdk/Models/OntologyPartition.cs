// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a partition on a backing <see cref="OntologyTable"/> — the query that
/// populates the table (for example a Power Query / M expression).
/// </summary>
public class OntologyPartition
{
    /// <summary>
    /// Gets or sets the partition name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the partition source type. Defaults to <c>"m"</c> (a Power Query / M source).
    /// </summary>
    public virtual string? SourceType { get; set; } = "m";

    /// <summary>
    /// Gets or sets the partition source expression (for example the M query text).
    /// </summary>
    public virtual string? SourceExpression { get; set; }
}
