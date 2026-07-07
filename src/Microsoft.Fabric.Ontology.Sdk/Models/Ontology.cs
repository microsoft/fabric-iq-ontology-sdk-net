// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Tmsl;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Represents a full ontology (TMSL++ / "ontology v2") definition: the backing tables and
/// relationships plus the entities and their properties defined over them.
/// </summary>
/// <remarks>
/// <para>
/// The ontology uses a mutable in-memory model. Load an ontology, modify its
/// <see cref="Tables"/>, <see cref="Relationships"/>, and <see cref="Entities"/> collections
/// (directly or via the convenience <c>Add*</c> methods), then persist the changes with
/// <see cref="OntologyClient.UpdateOntologyAsync(string,string,Ontology,System.Threading.CancellationToken)"/>.
/// </para>
/// <para>
/// Everything in the ontology references its members by <em>name</em> (entities reference their
/// backing table by name; properties reference their backing column by table + column name;
/// relationships reference tables and columns by name). The service assigns and manages internal
/// lineage tags; the SDK preserves them across load/modify/save round-trips.
/// </para>
/// </remarks>
public class Ontology
{
    /// <summary>
    /// Gets or sets the unique Fabric item identifier of the ontology.
    /// </summary>
    public virtual string? Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the ontology (from the <c>.platform</c> item metadata).
    /// </summary>
    public virtual string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a human-readable description of the ontology.
    /// </summary>
    public virtual string? Description { get; set; }

    /// <summary>
    /// Gets or sets the TMSL compatibility level of the model. Left <c>null</c> to let the
    /// service choose. Managed by the service on read.
    /// </summary>
    public virtual int? CompatibilityLevel { get; set; }

    /// <summary>
    /// Gets the backing tables in this ontology.
    /// </summary>
    public virtual IList<OntologyTable> Tables { get; } = new List<OntologyTable>();

    /// <summary>
    /// Gets the table relationships in this ontology.
    /// </summary>
    public virtual IList<OntologyRelationship> Relationships { get; } = new List<OntologyRelationship>();

    /// <summary>
    /// Gets the entities in this ontology.
    /// </summary>
    public virtual IList<OntologyEntity> Entities { get; } = new List<OntologyEntity>();

    /// <summary>
    /// Gets or sets the underlying TMSL++ document decoded from the service, used to preserve
    /// server-managed and not-yet-modeled members (lineage tags, measures, annotations, and other
    /// TMSL members) across load/modify/save round-trips.
    /// </summary>
    internal TmslDocument? RawDocument { get; set; }

    /// <summary>
    /// Adds a backing table to the ontology.
    /// </summary>
    /// <param name="table">The table to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is <c>null</c>.</exception>
    public void AddTable(OntologyTable table)
    {
        if (table is null)
        {
            throw new ArgumentNullException(nameof(table));
        }

        Tables.Add(table);
    }

    /// <summary>
    /// Adds a relationship to the ontology.
    /// </summary>
    /// <param name="relationship">The relationship to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="relationship"/> is <c>null</c>.</exception>
    public void AddRelationship(OntologyRelationship relationship)
    {
        if (relationship is null)
        {
            throw new ArgumentNullException(nameof(relationship));
        }

        Relationships.Add(relationship);
    }

    /// <summary>
    /// Adds an entity to the ontology.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is <c>null</c>.</exception>
    public void AddEntity(OntologyEntity entity)
    {
        if (entity is null)
        {
            throw new ArgumentNullException(nameof(entity));
        }

        Entities.Add(entity);
    }
}
