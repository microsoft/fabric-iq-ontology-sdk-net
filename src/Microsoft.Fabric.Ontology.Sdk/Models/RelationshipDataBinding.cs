// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a data binding for a relationship type that defines how entity instances
/// are linked through a source data table. Called "Contextualization" in the backend definition.
/// </summary>
/// <remarks>
/// A relationship data binding specifies a source table that contains columns referencing
/// the key properties of both the source and target entity types, establishing relationship instances.
/// Only Lakehouse table sources are supported for relationship data bindings.
/// </remarks>
public class RelationshipDataBinding
{
    /// <summary>
    /// Gets or sets the unique identifier of the relationship data binding.
    /// </summary>
    public virtual Guid? Id { get; set; }

    /// <summary>
    /// Gets or sets the data source table properties for this data binding.
    /// Only <see cref="LakehouseTableProperties"/> is supported for relationship data bindings.
    /// </summary>
    public virtual LakehouseTableProperties? DataSource { get; set; }

    /// <summary>
    /// Gets the column bindings that identify the source-side entity type instances.
    /// These map columns in the data table to key properties on the source entity type.
    /// </summary>
    public virtual IList<PropertyBinding> SourceKeyBindings { get; } = new List<PropertyBinding>();

    /// <summary>
    /// Gets the column bindings that identify the target-side entity type instances.
    /// These map columns in the data table to key properties on the target entity type.
    /// </summary>
    public virtual IList<PropertyBinding> TargetKeyBindings { get; } = new List<PropertyBinding>();

    /// <summary>
    /// Gets or sets the raw JSON of this relationship data binding as received from the service.
    /// Used internally to preserve unknown top-level properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }
}
