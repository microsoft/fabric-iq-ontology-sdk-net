// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Specifies a sensitivity label to apply when creating an ontology.
/// </summary>
public class OntologySensitivityLabelSettings
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OntologySensitivityLabelSettings"/> class.
    /// </summary>
    /// <param name="labelId">The sensitivity label identifier.</param>
    public OntologySensitivityLabelSettings(Guid labelId)
    {
        LabelId = labelId;
    }

    /// <summary>
    /// Gets the sensitivity label identifier.
    /// </summary>
    public Guid LabelId { get; }

    /// <summary>
    /// Gets or sets the strategy to use if the sensitivity label cannot be applied.
    /// When omitted, the service uses <see cref="OntologySensitivityLabelApplyStrategy.ApplyOrFail"/>.
    /// </summary>
    public virtual OntologySensitivityLabelApplyStrategy? ApplyStrategy { get; set; }
}

/// <summary>
/// Specifies how ontology creation behaves if a sensitivity label cannot be applied.
/// </summary>
public enum OntologySensitivityLabelApplyStrategy
{
    /// <summary>
    /// Fails ontology creation if the sensitivity label cannot be applied.
    /// </summary>
    ApplyOrFail,

    /// <summary>
    /// Creates the ontology without the sensitivity label if the label cannot be applied.
    /// </summary>
    Ignore
}
