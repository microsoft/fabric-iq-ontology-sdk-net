// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Maps a column in a data source table to a property on an entity type.
/// Used within <see cref="DataBinding"/> and <see cref="RelationshipDataBinding"/>.
/// </summary>
public class PropertyBinding
{
    /// <summary>
    /// Gets or sets the name of the source column in the data table.
    /// </summary>
    public virtual string? SourceColumnName { get; set; }

    /// <summary>
    /// Gets or sets the target property ID in the entity type.
    /// This is a string representation of the BigInt property ID.
    /// </summary>
    public virtual string? TargetPropertyId { get; set; }

    /// <summary>
    /// Gets or sets the raw JSON of this property binding element as received from the service.
    /// Used internally to preserve unknown properties during round-trips.
    /// </summary>
    internal string? RawJson { get; set; }
}
