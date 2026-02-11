// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Models;

/// <summary>
/// Represents a property definition on an entity type.
/// </summary>
public class PropertyDefinition
{
    /// <summary>
    /// Gets or sets the unique name of the property.
    /// </summary>
    public virtual string? Name { get; set; }

    /// <summary>
    /// Gets or sets the display name of the property.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a description of the property.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the data type of the property (e.g., "string", "double", "boolean", "integer", "dateTime").
    /// </summary>
    public virtual string? DataType { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this property is required.
    /// </summary>
    public virtual bool IsRequired { get; set; }
}
