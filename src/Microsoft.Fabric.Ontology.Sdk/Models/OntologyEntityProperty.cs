// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a property on an <see cref="OntologyEntity"/> — a named, typed fact about the
/// entity that is backed by a column on a table.
/// </summary>
public class OntologyEntityProperty
{
    /// <summary>
    /// Gets or sets the property name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the property data type (for example <c>string</c>, <c>int64</c>,
    /// <c>decimal</c>, <c>double</c>, <c>dateTime</c>, <c>boolean</c>). The set of valid values
    /// is defined and validated by the service.
    /// </summary>
    public virtual string? DataType { get; set; }

    /// <summary>
    /// Gets or sets the column that backs this property, identified by table and column name.
    /// </summary>
    public virtual OntologyColumnReference? BackingColumn { get; set; }
}
