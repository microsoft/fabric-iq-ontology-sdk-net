// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents Fabric item metadata for an ontology.
/// </summary>
public class OntologyItem
{
    /// <summary>
    /// Gets or sets the ontology item identifier.
    /// </summary>
    public virtual Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the workspace identifier.
    /// </summary>
    public virtual Guid WorkspaceId { get; set; }

    /// <summary>
    /// Gets or sets the folder identifier.
    /// </summary>
    public virtual Guid? FolderId { get; set; }

    /// <summary>
    /// Gets or sets the display name.
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets the description.
    /// </summary>
    public virtual string? Description { get; set; }
}
