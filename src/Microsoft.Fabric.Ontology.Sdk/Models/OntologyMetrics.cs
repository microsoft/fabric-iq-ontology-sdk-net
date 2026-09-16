// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// An ontology metric. Use <see cref="OntologyExplicitMetric"/> for a calculation or intent and
/// <see cref="OntologyEnrichmentMetric"/> for metadata attached to a table measure.
/// The current REST backend accepts projected metrics on whole-document writes, including synonym
/// edits. Fabric validates variant-specific field combinations, source-measure agreement and dialect applicability.
/// </summary>
public abstract class OntologyMetric : JsonNodeBackedModel
{
    private protected OntologyMetric(string type) => SetString(JsonPropertyNames.Type, type);

    private protected OntologyMetric(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the open wire discriminator, such as explicit, enrichment or projected.</summary>
    public string? Type => GetString(JsonPropertyNames.Type);

    /// <summary>
    /// Gets or sets the composite metric name. Current definition-API enrichments and the current
    /// metamodel specification identify their source with <see cref="BackingMeasure"/> and omit this
    /// field. Older engine documents may still carry a named enrichment. The SDK preserves each shape.
    /// </summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetWireName(value);
    }

    /// <summary>Gets or sets the qualified metric name, without writing derived name fields.</summary>
    public virtual OntologyQualifiedName? QualifiedName
    {
        get => GetQualifiedName();
        set => SetQualifiedName(value);
    }

    /// <summary>Gets the namespace derived from the metric's name, if it has one.</summary>
    public virtual string? Namespace => GetQualifiedName()?.Namespace;

    /// <summary>Gets the display name derived from the metric's name, if it has one.</summary>
    public virtual string? DisplayName => GetQualifiedName()?.DisplayName;

    /// <summary>Gets or sets the stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>
    /// Gets or sets the source lineage tag. For a projected metric, the current REST backend requires
    /// it to match the source table measure's own lineage tag when supplied.
    /// </summary>
    public virtual string? SourceLineageTag
    {
        get => GetString(JsonPropertyNames.SourceLineageTag);
        set => SetString(JsonPropertyNames.SourceLineageTag, value);
    }

    /// <summary>Gets or sets the description. Keep a projected description consistent with its table measure.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets or sets the service-defined return type carried by an explicit or projected metric.</summary>
    public virtual string? DataType
    {
        get => GetString(JsonPropertyNames.DataType);
        set => SetString(JsonPropertyNames.DataType, value);
    }

    /// <summary>
    /// Gets or sets an explicit metric's expression. Omit it for an abstract metric.
    /// DAX table measures use <see cref="OntologyMeasure.Expression"/>.
    /// </summary>
    public virtual OntologyMetricExpression? Expression
    {
        get => GetObject(JsonPropertyNames.Expression, node => new OntologyMetricExpression(node));
        set => SetObject(JsonPropertyNames.Expression, value);
    }

    /// <summary>Gets or sets a static display format. Do not combine it with a dynamic format definition.</summary>
    public virtual string? FormatString
    {
        get => GetString(JsonPropertyNames.FormatString);
        set => SetString(JsonPropertyNames.FormatString, value);
    }

    /// <summary>Gets or sets a dynamic display format. Fabric validates exclusivity with <see cref="FormatString"/>.</summary>
    public virtual OntologyFormatStringDefinition? FormatStringDefinition
    {
        get => GetObject(JsonPropertyNames.FormatStringDefinition, node => new OntologyFormatStringDefinition(node));
        set => SetObject(JsonPropertyNames.FormatStringDefinition, value);
    }

    /// <summary>
    /// Gets or sets the source-measure reference. The current definition API uses
    /// <see cref="OntologyMeasureReference.Table"/> and <see cref="OntologyMeasureReference.Measure"/>.
    /// The current metamodel specification uses <see cref="OntologyMeasureReference.Name"/>.
    /// </summary>
    public virtual OntologyMeasureReference? BackingMeasure
    {
        get => GetObject(JsonPropertyNames.BackingMeasure, node => new OntologyMeasureReference(node));
        set => SetObject(JsonPropertyNames.BackingMeasure, value);
    }

    /// <summary>
    /// Gets or sets the source table used by the metamodel enrichment and projected-metric shapes.
    /// The current definition API carries the table inside <see cref="BackingMeasure"/> instead.
    /// </summary>
    public virtual string? BackingTable
    {
        get => GetString(JsonPropertyNames.BackingTable);
        set => SetString(JsonPropertyNames.BackingTable, value);
    }

    /// <summary>
    /// Gets the tables for which this metric is applicable. Fabric resolves these references.
    /// </summary>
    public virtual IList<OntologyMetricTargetScope> TargetScopes =>
        CreateObjectList(JsonPropertyNames.TargetScopes, node => new OntologyMetricTargetScope(node));

    /// <summary>
    /// Gets metric annotations. A projected metric's annotations must match its source table
    /// measure; update both explicitly when editing an expanded document.
    /// </summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>
    /// Gets alternative terms. The current REST contract permits editing this enrichment on a
    /// projected metric directly; these values are not required to match the table measure.
    /// </summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    internal static OntologyMetric Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type) switch
        {
            "explicit" => new OntologyExplicitMetric(node),
            "enrichment" => new OntologyEnrichmentMetric(node),
            "projected" => new OntologyProjectedMetric(node),
            _ => new OntologyUnknownMetric(node)
        };
}

/// <summary>An ontology-authored metric with an optional expression and target scopes.</summary>
public sealed class OntologyExplicitMetric : OntologyMetric
{
    /// <summary>Initializes an explicit metric. An absent expression denotes abstract intent.</summary>
    public OntologyExplicitMetric() : base("explicit")
    {
    }

    internal OntologyExplicitMetric(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// Alternative terms attached to a table measure. The current definition API uses a table/measure
/// reference. The current metamodel specification uses a name reference plus an optional
/// <see cref="OntologyMetric.BackingTable"/>. The SDK preserves the chosen representation.
/// </summary>
public sealed class OntologyEnrichmentMetric : OntologyMetric
{
    /// <summary>Initializes a metric enrichment.</summary>
    public OntologyEnrichmentMetric() : base("enrichment")
    {
    }

    internal OntologyEnrichmentMetric(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// A metric materialized from a table measure and accepted by the current REST whole-document
/// write contract. Synonyms are editable enrichment. Name, description, static format, annotations
/// and source lineage must agree with the source measure, as validated by Fabric.
/// The SDK does not automatically update either side or run projection.
/// </summary>
public sealed class OntologyProjectedMetric : OntologyMetric
{
    /// <summary>
    /// Initializes a projected metric for the current REST contract. Set its name and backing
    /// measure, and keep materialized fields consistent with the source table measure.
    /// </summary>
    public OntologyProjectedMetric() : base("projected")
    {
    }

    internal OntologyProjectedMetric(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// A metric with an unrecognized discriminator. Its complete object, including a missing name,
/// remains visible in the metric collection and survives unrelated edits.
/// </summary>
public sealed class OntologyUnknownMetric : OntologyMetric
{
    internal OntologyUnknownMetric(JsonObject node) : base(node)
    {
    }
}

/// <summary>An explicit metric's expression and service-defined dialect.</summary>
public class OntologyMetricExpression : JsonNodeBackedModel
{
    /// <summary>Initializes an empty metric expression.</summary>
    public OntologyMetricExpression()
    {
    }

    internal OntologyMetricExpression(JsonObject node) : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the dialect without normalizing its casing. Known values are DAX, KQL, SQL,
    /// Generic and NaturalLanguage. The current definition API requires DAX calculations on table measures.
    /// </summary>
    public virtual string? Dialect
    {
        get => GetString(JsonPropertyNames.Dialect);
        set => SetString(JsonPropertyNames.Dialect, value);
    }

    /// <summary>Gets or sets the expression text. Editing a line array retains that representation.</summary>
    public virtual string? Expression
    {
        get => GetText(JsonPropertyNames.Expression);
        set => SetText(JsonPropertyNames.Expression, value);
    }
}

/// <summary>A DAX expression that supplies a dynamic format string.</summary>
public class OntologyFormatStringDefinition : JsonNodeBackedModel
{
    /// <summary>Initializes an empty format string definition.</summary>
    public OntologyFormatStringDefinition()
    {
    }

    internal OntologyFormatStringDefinition(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the DAX format expression, retaining an existing line-array representation.</summary>
    public virtual string? Expression
    {
        get => GetText(JsonPropertyNames.Expression);
        set => SetText(JsonPropertyNames.Expression, value);
    }
}

/// <summary>A table for which a metric is applicable. Entity association is resolved by Fabric.</summary>
public class OntologyMetricTargetScope : JsonNodeBackedModel
{
    /// <summary>Initializes an empty metric scope.</summary>
    public OntologyMetricTargetScope()
    {
    }

    internal OntologyMetricTargetScope(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the exact table name, without ontology namespace interpretation.</summary>
    public virtual string? Table
    {
        get => GetString(JsonPropertyNames.Table);
        set => SetString(JsonPropertyNames.Table, value);
    }
}

/// <summary>
/// Identifies a table measure. The current definition API uses table/measure fields; the current
/// metamodel specification uses the composite name field.
/// </summary>
public class OntologyMeasureReference : JsonNodeBackedModel
{
    /// <summary>Initializes an empty measure reference.</summary>
    public OntologyMeasureReference()
    {
    }

    internal OntologyMeasureReference(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the composite measure name used by the current metamodel specification.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the exact owning table name.</summary>
    public virtual string? Table
    {
        get => GetString(JsonPropertyNames.Table);
        set => SetString(JsonPropertyNames.Table, value);
    }

    /// <summary>Gets or sets the exact table-measure name.</summary>
    public virtual string? Measure
    {
        get => GetString(JsonPropertyNames.Measure);
        set => SetString(JsonPropertyNames.Measure, value);
    }
}
