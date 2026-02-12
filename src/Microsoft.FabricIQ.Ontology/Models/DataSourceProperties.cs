// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Base class for data source table properties used in data bindings.
/// </summary>
public abstract class DataSourceProperties
{
    /// <summary>
    /// Gets or sets the source type of the data binding (e.g., "LakehouseTable", "KustoTable").
    /// </summary>
    public virtual string? SourceType { get; set; }

    /// <summary>
    /// Gets or sets the ID of the workspace where the data source is located.
    /// </summary>
    public virtual Guid? WorkspaceId { get; set; }

    /// <summary>
    /// Gets or sets the artifact ID of the data source item (lakehouse or eventhouse).
    /// </summary>
    public virtual Guid? ItemId { get; set; }

    /// <summary>
    /// Gets or sets the name of the source table.
    /// </summary>
    public virtual string? SourceTableName { get; set; }
}
