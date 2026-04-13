// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Data source properties for a Lakehouse table binding.
/// </summary>
public class LakehouseTableProperties : DataSourceProperties
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LakehouseTableProperties"/> class.
    /// </summary>
    public LakehouseTableProperties()
    {
        SourceType = "LakehouseTable";
    }

    /// <summary>
    /// Gets or sets the name of the source table.
    /// </summary>
    public virtual string? SourceTableName { get; set; }

    /// <summary>
    /// Gets or sets the schema of the data table (e.g., "dbo").
    /// </summary>
    public virtual string? SourceSchema { get; set; }
}
