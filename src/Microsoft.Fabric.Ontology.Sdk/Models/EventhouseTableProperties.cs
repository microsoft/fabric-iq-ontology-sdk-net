// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Data source properties for an Eventhouse (Kusto) table binding.
/// Eventhouse bindings can only be used with time-series data bindings.
/// </summary>
public class EventhouseTableProperties : DataSourceProperties
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EventhouseTableProperties"/> class.
    /// </summary>
    public EventhouseTableProperties()
    {
        SourceType = "KustoTable";
    }

    /// <summary>
    /// Gets or sets the name of the source table.
    /// </summary>
    public virtual string? SourceTableName { get; set; }

    /// <summary>
    /// Gets or sets the URL to the Kusto cluster.
    /// </summary>
    public virtual string? ClusterUri { get; set; }

    /// <summary>
    /// Gets or sets the name of the database in the Kusto cluster.
    /// </summary>
    public virtual string? DatabaseName { get; set; }
}
