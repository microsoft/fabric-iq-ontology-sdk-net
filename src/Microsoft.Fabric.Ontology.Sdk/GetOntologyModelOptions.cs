// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Options for retrieving an ontology model.
/// </summary>
public class GetOntologyModelOptions
{
    /// <summary>
    /// Gets or sets whether the service should expand the definition.
    /// </summary>
    public virtual bool Expand { get; set; }
}
