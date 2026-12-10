// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Optional settings for ontology creation.
/// </summary>
public class CreateOntologyOptions
{
    /// <summary>
    /// Gets or sets the ontology description.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the sensitivity label to apply when creating the ontology.
    /// </summary>
    public virtual OntologySensitivityLabelSettings? SensitivityLabelSettings { get; set; }
}
