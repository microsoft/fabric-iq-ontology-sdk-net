// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

public partial class OntologyTable
{
    /// <summary>Gets or sets the table lineage tag without changing entity identities.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the originating source's lineage tag.</summary>
    public virtual string? SourceLineageTag
    {
        get => GetString(JsonPropertyNames.SourceLineageTag);
        set => SetString(JsonPropertyNames.SourceLineageTag, value);
    }

    /// <summary>Gets or sets whether client tools hide the table. Null writes an explicit JSON null.</summary>
    public virtual bool? IsHidden
    {
        get => GetBoolean(JsonPropertyNames.IsHidden);
        set => SetBoolean(JsonPropertyNames.IsHidden, value);
    }

    /// <summary>Gets or sets the service-defined data category.</summary>
    public virtual string? DataCategory
    {
        get => GetString(JsonPropertyNames.DataCategory);
        set => SetString(JsonPropertyNames.DataCategory, value);
    }

    /// <summary>Gets table annotations. These are not automatically copied to ontology entities.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>Gets DAX table measures, including self-contained and EXTERNALMEASURE proxy expressions.</summary>
    public virtual IList<OntologyMeasure> Measures =>
        CreateObjectList(JsonPropertyNames.Measures, node => new OntologyMeasure(node));

    /// <summary>Adds a table measure, adopting an unowned object or cloning an already owned one.</summary>
    /// <param name="measure">The measure to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="measure"/> is null.</exception>
    public void AddMeasure(OntologyMeasure measure) =>
        Measures.Add(measure ?? throw new ArgumentNullException(nameof(measure)));
}

public partial class OntologyColumn
{
    /// <summary>
    /// Gets or sets the open column discriminator. The Ontology authoring contract supports
    /// <c>data</c>, which is also the default when this field is absent.
    /// </summary>
    public virtual string? Type
    {
        get => GetString(JsonPropertyNames.Type);
        set => SetString(JsonPropertyNames.Type, value);
    }

    /// <summary>Gets or sets the column description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets or sets the column's stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the originating column's lineage tag.</summary>
    public virtual string? SourceLineageTag
    {
        get => GetString(JsonPropertyNames.SourceLineageTag);
        set => SetString(JsonPropertyNames.SourceLineageTag, value);
    }

    /// <summary>Gets or sets the exact source column name, which may differ from this column's name.</summary>
    public virtual string? SourceColumn
    {
        get => GetString(JsonPropertyNames.SourceColumn);
        set => SetString(JsonPropertyNames.SourceColumn, value);
    }

    /// <summary>Gets or sets whether client tools hide the column.</summary>
    public virtual bool? IsHidden
    {
        get => GetBoolean(JsonPropertyNames.IsHidden);
        set => SetBoolean(JsonPropertyNames.IsHidden, value);
    }

    /// <summary>Gets or sets the table-key marker. This is distinct from an entity's keyProperties.</summary>
    public virtual bool? IsKey
    {
        get => GetBoolean(JsonPropertyNames.IsKey);
        set => SetBoolean(JsonPropertyNames.IsKey, value);
    }

    /// <summary>Gets or sets whether the column allows null values.</summary>
    public virtual bool? IsNullable
    {
        get => GetBoolean(JsonPropertyNames.IsNullable);
        set => SetBoolean(JsonPropertyNames.IsNullable, value);
    }

    /// <summary>Gets or sets whether the column values are unique. Fabric validates this declaration.</summary>
    public virtual bool? IsUnique
    {
        get => GetBoolean(JsonPropertyNames.IsUnique);
        set => SetBoolean(JsonPropertyNames.IsUnique, value);
    }

    /// <summary>Gets or sets the static format string.</summary>
    public virtual string? FormatString
    {
        get => GetString(JsonPropertyNames.FormatString);
        set => SetString(JsonPropertyNames.FormatString, value);
    }

    /// <summary>Gets or sets the service-defined data category.</summary>
    public virtual string? DataCategory
    {
        get => GetString(JsonPropertyNames.DataCategory);
        set => SetString(JsonPropertyNames.DataCategory, value);
    }

    /// <summary>Gets annotations on the column.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    internal static OntologyColumn Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type, "data") == "data"
            ? new OntologyColumn(node)
            : new OntologyUnknownColumn(node);
}

/// <summary>
/// A column kind outside the current Ontology data-column contract. Its complete representation
/// survives unrelated edits, including classic semantic-model or future column definitions.
/// </summary>
public sealed class OntologyUnknownColumn : OntologyColumn
{
    internal OntologyUnknownColumn(JsonObject node) : base(node)
    {
    }
}

public partial class OntologyPartition
{
    /// <summary>Gets or sets the partition description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>
    /// Gets or sets the open storage mode. The current Ontology definition contract supports
    /// <c>directLake</c> and <c>directQuery</c>.
    /// </summary>
    public virtual string? Mode
    {
        get => GetString(JsonPropertyNames.Mode);
        set => SetString(JsonPropertyNames.Mode, value);
    }

    /// <summary>
    /// Gets or sets the discriminated partition source. Assigning a source already owned by another
    /// object copies it, including unknown content.
    /// </summary>
    public virtual OntologyPartitionSource? Source
    {
        get => GetObject(JsonPropertyNames.Source, OntologyPartitionSource.Create);
        set => SetObject(JsonPropertyNames.Source, value);
    }

    /// <summary>Gets partition annotations.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));
}

/// <summary>
/// A partition's data source. The Ontology contract supports M and entity sources.
/// Other sources are exposed as <see cref="OntologyUnknownPartitionSource"/> without data loss.
/// </summary>
public abstract class OntologyPartitionSource : JsonNodeBackedModel
{
    private protected OntologyPartitionSource(string type) => SetString(JsonPropertyNames.Type, type);

    private protected OntologyPartitionSource(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the exact, open partition-source discriminator.</summary>
    public string? Type => GetString(JsonPropertyNames.Type);

    internal string? ReadExpression() => GetText(JsonPropertyNames.Expression);

    internal void WriteExpression(string? value) => SetText(JsonPropertyNames.Expression, value);

    internal static OntologyPartitionSource Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type) switch
        {
            "m" => new OntologyMPartitionSource(node),
            "entity" => new OntologyEntityPartitionSource(node),
            _ => new OntologyUnknownPartitionSource(node)
        };
}

/// <summary>A partition sourced by an inline Power Query M expression.</summary>
public sealed class OntologyMPartitionSource : OntologyPartitionSource
{
    /// <summary>Initializes an M source for in-memory authoring.</summary>
    public OntologyMPartitionSource() : base("m")
    {
    }

    internal OntologyMPartitionSource(JsonObject node) : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the M expression. Both a JSON string and a string-line array are readable;
    /// a typed edit retains an existing array representation and uses LF between lines.
    /// </summary>
    public string? Expression
    {
        get => ReadExpression();
        set => WriteExpression(value);
    }

    /// <summary>
    /// Gets or sets the shared-expression field carried by the REST DTO. The current local
    /// PartitionSourceExpressionShapeRule still requires an inline <see cref="Expression"/>
    /// for an M source; this reference alone does not satisfy that service rule.
    /// </summary>
    public string? ExpressionSource
    {
        get => GetString(JsonPropertyNames.ExpressionSource);
        set => SetString(JsonPropertyNames.ExpressionSource, value);
    }
}

/// <summary>A partition referencing a source entity through a shared named expression.</summary>
public sealed class OntologyEntityPartitionSource : OntologyPartitionSource
{
    /// <summary>Initializes an entity source.</summary>
    public OntologyEntityPartitionSource() : base("entity")
    {
    }

    internal OntologyEntityPartitionSource(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the shared expression name in <c>model.expressions</c>.</summary>
    public string? ExpressionSource
    {
        get => GetString(JsonPropertyNames.ExpressionSource);
        set => SetString(JsonPropertyNames.ExpressionSource, value);
    }

    /// <summary>Gets or sets the optional source entity or table name. The current REST DTO permits omission.</summary>
    public string? EntityName
    {
        get => GetString(JsonPropertyNames.EntityName);
        set => SetString(JsonPropertyNames.EntityName, value);
    }

    /// <summary>Gets or sets the source schema name, if applicable.</summary>
    public string? SchemaName
    {
        get => GetString(JsonPropertyNames.SchemaName);
        set => SetString(JsonPropertyNames.SchemaName, value);
    }
}

/// <summary>An unrecognized or non-Ontology partition source, preserved without reinterpretation.</summary>
public sealed class OntologyUnknownPartitionSource : OntologyPartitionSource
{
    internal OntologyUnknownPartitionSource(JsonObject node) : base(node)
    {
    }
}

/// <summary>A shared named expression referenced by entity partition sources.</summary>
public class OntologyNamedExpression : JsonNodeBackedModel
{
    /// <summary>Initializes an empty named expression.</summary>
    public OntologyNamedExpression()
    {
    }

    internal OntologyNamedExpression(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the exact expression name.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the open expression kind. The current Ontology contract uses <c>m</c>.</summary>
    public virtual string? Kind
    {
        get => GetString(JsonPropertyNames.Kind);
        set => SetString(JsonPropertyNames.Kind, value);
    }

    /// <summary>Gets or sets the expression text, retaining an existing string-line array representation.</summary>
    public virtual string? Expression
    {
        get => GetText(JsonPropertyNames.Expression);
        set => SetText(JsonPropertyNames.Expression, value);
    }

    /// <summary>Gets or sets the expression description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets or sets the stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets annotations on the expression.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));
}

/// <summary>
/// A plain TMSL DAX table measure. Fabric projects measures into ontology metrics.
/// Use an EXTERNALMEASURE expression for a proxy to a connected semantic model.
/// </summary>
public class OntologyMeasure : JsonNodeBackedModel
{
    /// <summary>Initializes an empty measure.</summary>
    public OntologyMeasure()
    {
    }

    internal OntologyMeasure(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the exact table-measure name.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the DAX expression, retaining an existing line-array representation.</summary>
    public virtual string? Expression
    {
        get => GetText(JsonPropertyNames.Expression);
        set => SetText(JsonPropertyNames.Expression, value);
    }

    /// <summary>Gets the return type inferred by the engine. Change the expression to change its result type.</summary>
    public virtual string? DataType => GetString(JsonPropertyNames.DataType);

    /// <summary>Gets or sets the measure description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets or sets the stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the originating measure's lineage tag.</summary>
    public virtual string? SourceLineageTag
    {
        get => GetString(JsonPropertyNames.SourceLineageTag);
        set => SetString(JsonPropertyNames.SourceLineageTag, value);
    }

    /// <summary>Gets or sets whether client tools hide this measure.</summary>
    public virtual bool? IsHidden
    {
        get => GetBoolean(JsonPropertyNames.IsHidden);
        set => SetBoolean(JsonPropertyNames.IsHidden, value);
    }

    /// <summary>Gets or sets the static display format.</summary>
    public virtual string? FormatString
    {
        get => GetString(JsonPropertyNames.FormatString);
        set => SetString(JsonPropertyNames.FormatString, value);
    }

    /// <summary>
    /// Gets or sets a newer engine dynamic DAX display format. The current local REST MeasureDto
    /// omits this field; dynamic formatting on top-level metrics is a separate supported contract.
    /// </summary>
    public virtual OntologyFormatStringDefinition? FormatStringDefinition
    {
        get => GetObject(JsonPropertyNames.FormatStringDefinition, node => new OntologyFormatStringDefinition(node));
        set => SetObject(JsonPropertyNames.FormatStringDefinition, value);
    }

    /// <summary>Gets or sets the folder shown by client tools.</summary>
    public virtual string? DisplayFolder
    {
        get => GetString(JsonPropertyNames.DisplayFolder);
        set => SetString(JsonPropertyNames.DisplayFolder, value);
    }

    /// <summary>Gets or sets the service-defined data category.</summary>
    public virtual string? DataCategory
    {
        get => GetString(JsonPropertyNames.DataCategory);
        set => SetString(JsonPropertyNames.DataCategory, value);
    }

    /// <summary>Gets the measure annotations inherited by its projected metric.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));
}

public partial class OntologyTableRelationship
{
    /// <summary>Gets or sets the open relationship discriminator. Omission means singleColumn.</summary>
    public virtual string? Type
    {
        get => GetString(JsonPropertyNames.Type);
        set => SetString(JsonPropertyNames.Type, value);
    }

    /// <summary>Gets or sets the service-defined source cardinality, normally one or many.</summary>
    public virtual string? FromCardinality
    {
        get => GetString(JsonPropertyNames.FromCardinality);
        set => SetString(JsonPropertyNames.FromCardinality, value);
    }

    /// <summary>Gets or sets the service-defined target cardinality, normally one or many.</summary>
    public virtual string? ToCardinality
    {
        get => GetString(JsonPropertyNames.ToCardinality);
        set => SetString(JsonPropertyNames.ToCardinality, value);
    }

    /// <summary>Gets or sets whether the relationship is active.</summary>
    public virtual bool? IsActive
    {
        get => GetBoolean(JsonPropertyNames.IsActive);
        set => SetBoolean(JsonPropertyNames.IsActive, value);
    }

    /// <summary>Gets or sets the service-defined filter propagation behavior.</summary>
    public virtual string? CrossFilteringBehavior
    {
        get => GetString(JsonPropertyNames.CrossFilteringBehavior);
        set => SetString(JsonPropertyNames.CrossFilteringBehavior, value);
    }

    /// <summary>Gets annotations on the physical table relationship.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    internal static OntologyTableRelationship Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type, "singleColumn") switch
        {
            "singleColumn" => new OntologyTableRelationship(node),
            "multiColumn" => new OntologyMultiColumnRelationship(node),
            _ => new OntologyUnknownTableRelationship(node)
        };
}

/// <summary>
/// A positional multi-column join. The SDK permits incomplete lists, including a single column;
/// Fabric owns column-count, parity and relationship authoring rules.
/// </summary>
public sealed partial class OntologyMultiColumnRelationship : OntologyTableRelationship
{
    /// <summary>Initializes a relationship with <c>type: "multiColumn"</c>.</summary>
    public OntologyMultiColumnRelationship() => Type = "multiColumn";

    internal OntologyMultiColumnRelationship(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets source column names in join order.</summary>
    public IList<string> FromColumns => CreateStringList(JsonPropertyNames.FromColumns);

    /// <summary>Gets target column names. Entry i joins the source column at entry i.</summary>
    public IList<string> ToColumns => CreateStringList(JsonPropertyNames.ToColumns);
}

/// <summary>A future physical relationship kind, retained without conversion to a single-column join.</summary>
public sealed class OntologyUnknownTableRelationship : OntologyTableRelationship
{
    internal OntologyUnknownTableRelationship(JsonObject node) : base(node)
    {
    }
}
