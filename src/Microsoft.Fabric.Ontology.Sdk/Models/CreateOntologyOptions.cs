// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Optional settings for ontology creation.
/// </summary>
public class CreateOntologyOptions
{
    /// <summary>
    /// Gets or sets the optional ontology description.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets an optional ontology definition to include at creation time.
    /// </summary>
    public virtual Ontology? Definition { get; set; }
}
