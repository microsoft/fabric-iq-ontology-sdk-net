// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a data binding that connects an entity type's properties to a data source table.
/// Each entity type can have multiple data bindings — one static (non-time-series) binding
/// and one or more time-series bindings.
/// </summary>
/// <remarks>
/// A data binding maps columns in a source table to properties on the entity type.
/// Static bindings populate entity instances with descriptive attributes (e.g., location, name).
/// Time-series bindings connect streaming or historical data (e.g., sensor readings).
/// </remarks>
public class DataBinding
{
    /// <summary>
    /// Gets or sets the unique identifier of the data binding.
    /// </summary>
    public virtual Guid? Id { get; set; }

    /// <summary>
    /// Gets or sets the type of data binding.
    /// </summary>
    /// <seealso cref="Models.DataBindingType"/>
    public virtual DataBindingType? DataBindingType { get; set; }

    /// <summary>
    /// Gets or sets the name of the timestamp column from the data table.
    /// Only required when <see cref="DataBindingType"/> is <see cref="DataBindingType.TimeSeries"/>.
    /// </summary>
    public virtual string? TimestampColumnName { get; set; }

    /// <summary>
    /// Gets the collection of property bindings that map source columns to entity type properties.
    /// </summary>
    public virtual IList<PropertyBinding> PropertyBindings { get; } = new List<PropertyBinding>();

    /// <summary>
    /// Gets or sets the data source table properties for this binding.
    /// Can be a <see cref="LakehouseTableProperties"/> or <see cref="EventhouseTableProperties"/>.
    /// Eventhouse sources can only be used with <see cref="DataBindingType.TimeSeries"/> bindings.
    /// </summary>
    public virtual DataSourceProperties? SourceTableProperties { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of this data binding as received from the service.
    /// Used internally to preserve unknown top-level properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of the <c>dataBindingConfiguration</c> sub-object as received from the service.
    /// Used internally to preserve unknown configuration-level properties during round-trips.
    /// </summary>
    internal string? ConfigRawJson { get; set; }
}
