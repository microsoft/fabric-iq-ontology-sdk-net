// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a lightweight ontology item reference returned by list and create operations.
/// </summary>
public class OntologyReference
{
    /// <summary>
    /// Gets or sets the ontology item identifier.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the ontology display name.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets the ontology description.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the workspace identifier that owns the ontology.
    /// </summary>
    public virtual string? WorkspaceId { get; set; }

    /// <summary>
    /// Gets or sets the folder identifier when the ontology is stored in a folder.
    /// </summary>
    public virtual string? FolderId { get; set; }
}
