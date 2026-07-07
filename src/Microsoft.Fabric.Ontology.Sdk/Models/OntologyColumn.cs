// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a column on a backing <see cref="OntologyTable"/> (a TMSL++/TOM table column).
/// </summary>
public class OntologyColumn
{
    /// <summary>
    /// Gets or sets the column name.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the column data type (for example <c>string</c>, <c>int64</c>, <c>decimal</c>,
    /// <c>double</c>, <c>dateTime</c>, <c>boolean</c>). The set of valid values is defined and
    /// validated by the service.
    /// </summary>
    public virtual string? DataType { get; set; }
}
