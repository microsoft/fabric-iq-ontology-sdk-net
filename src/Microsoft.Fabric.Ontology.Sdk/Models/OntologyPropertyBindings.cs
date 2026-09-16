// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Identifies an entity property by its declaring entity and property name.
/// The wire representation is <c>{ "entity": "...", "property": "..." }</c>.
/// Reference resolution and ancestor validation belong to Fabric.
/// </summary>
public class OntologyEntityPropertyReference : JsonNodeBackedModel
{
    /// <summary>Initializes an empty property reference.</summary>
    public OntologyEntityPropertyReference()
    {
    }

    internal OntologyEntityPropertyReference(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the declaring entity's composite wire name.</summary>
    public virtual string? Entity
    {
        get => GetString(JsonPropertyNames.Entity);
        set => SetString(JsonPropertyNames.Entity, value);
    }

    /// <summary>Gets or sets the property name within the declaring entity.</summary>
    public virtual string? Property
    {
        get => GetString(JsonPropertyNames.Property);
        set => SetString(JsonPropertyNames.Property, value);
    }

    /// <summary>Gets or sets the declaring entity's qualified name.</summary>
    public virtual OntologyQualifiedName? EntityQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.Entity);
        set => SetQualifiedName(JsonPropertyNames.Entity, value);
    }

    /// <summary>Gets or sets the property's qualified name.</summary>
    public virtual OntologyQualifiedName? PropertyQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.Property);
        set => SetQualifiedName(JsonPropertyNames.Property, value);
    }
}

public partial class OntologyEntityPropertyBackingConfiguration
{
    internal static OntologyEntityPropertyBackingConfiguration Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type, "default") switch
        {
            "default" => new OntologyDefaultPropertyBackingConfiguration(node),
            "timeSeries" => new OntologyTimeSeriesPropertyBackingConfiguration(node),
            "struct" => new OntologyStructPropertyBackingConfiguration(node),
            _ => new OntologyUnknownPropertyBackingConfiguration(node)
        };
}

/// <summary>
/// Binds a property value to one column. Constructs <c>type: "default"</c>.
/// The value column may contain a primitive or an open value; Fabric checks logical type compatibility.
/// </summary>
public sealed class OntologyDefaultPropertyBackingConfiguration : OntologyEntityPropertyBackingConfiguration
{
    /// <summary>Initializes a default binding. Fabric defines the required value-column authoring contract.</summary>
    public OntologyDefaultPropertyBackingConfiguration() => Type = "default";

    internal OntologyDefaultPropertyBackingConfiguration(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// Binds ordered values using <c>type: "timeSeries"</c>. Supply an ordering column and exactly
/// one element source, either <see cref="OntologyEntityPropertyBackingConfiguration.ValueColumn"/>
/// or <see cref="ValueBackingConfiguration"/>. Recursive struct elements use the latter.
/// </summary>
public sealed class OntologyTimeSeriesPropertyBackingConfiguration : OntologyEntityPropertyBackingConfiguration
{
    /// <summary>Initializes an empty time-series binding.</summary>
    public OntologyTimeSeriesPropertyBackingConfiguration() => Type = "timeSeries";

    internal OntologyTimeSeriesPropertyBackingConfiguration(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the column that orders the values. Fabric requires a date/time column.</summary>
    public OntologyColumnReference? OrderingColumn
    {
        get => GetObject(JsonPropertyNames.OrderingColumn, node => new OntologyColumnReference(node));
        set => SetObject(JsonPropertyNames.OrderingColumn, value);
    }

    /// <summary>
    /// Gets or sets the recursive binding for one element. Setting this does not implicitly remove
    /// <see cref="OntologyEntityPropertyBackingConfiguration.ValueColumn"/>; clear that field when changing forms.
    /// This is a newer engine form; the current local REST contract requires the direct value column.
    /// </summary>
    public OntologyEntityPropertyBackingConfiguration? ValueBackingConfiguration
    {
        get => GetObject(JsonPropertyNames.ValueBackingConfiguration, Create);
        set => SetObject(JsonPropertyNames.ValueBackingConfiguration, value);
    }
}

/// <summary>Assembles a struct from named recursive field bindings, using <c>type: "struct"</c>.</summary>
/// <remarks>This newer engine variant is not accepted by the current local REST DTO/validator contract.</remarks>
public sealed class OntologyStructPropertyBackingConfiguration : OntologyEntityPropertyBackingConfiguration
{
    /// <summary>Initializes an empty struct binding for in-memory authoring.</summary>
    public OntologyStructPropertyBackingConfiguration() => Type = "struct";

    internal OntologyStructPropertyBackingConfiguration(JsonObject node) : base(node)
    {
    }

    /// <summary>
    /// Gets the ordered field bindings. Fabric validates correspondence with the declared logical fields.
    /// Non-object future entries survive edits to known fields.
    /// </summary>
    public IList<OntologyStructPropertyBackingField> Fields =>
        CreateObjectList(JsonPropertyNames.Fields, node => new OntologyStructPropertyBackingField(node));
}

/// <summary>A named struct field and the recursive binding that supplies its value.</summary>
public class OntologyStructPropertyBackingField : JsonNodeBackedModel
{
    /// <summary>Initializes an empty struct field binding.</summary>
    public OntologyStructPropertyBackingField()
    {
    }

    internal OntologyStructPropertyBackingField(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the logical struct field name.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the recursive binding for this field.</summary>
    public virtual OntologyEntityPropertyBackingConfiguration? BackingConfiguration
    {
        get => GetObject(JsonPropertyNames.BackingConfiguration, OntologyEntityPropertyBackingConfiguration.Create);
        set => SetObject(JsonPropertyNames.BackingConfiguration, value);
    }
}

/// <summary>
/// A property binding whose discriminator is not recognized by this SDK.
/// Its complete JSON remains owned by the model and survives unrelated edits.
/// Use <see cref="JsonNodeBackedModel.ToJsonObject"/> to inspect an independent copy.
/// </summary>
public sealed class OntologyUnknownPropertyBackingConfiguration : OntologyEntityPropertyBackingConfiguration
{
    internal OntologyUnknownPropertyBackingConfiguration(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// A recursive logical data type. Known kinds are primitive, any, struct and timeSeries.
/// Only struct and timeSeries are valid roots of an entity property's <c>complexDataType</c>;
/// primitive and any nodes describe nested values.
/// </summary>
/// <remarks>
/// Engine limits, field-name grammar, type compatibility and row interpretation are service concerns.
/// The general SDK codecs preserve incomplete and future graphs without enforcing those rules.
/// The JSON reader/writer has a separate nesting safety limit.
/// The current local REST DTOs do not expose this recursive family.
/// </remarks>
public abstract class OntologyComplexDataType : JsonNodeBackedModel
{
    private protected OntologyComplexDataType(string kind) => SetString(JsonPropertyNames.Kind, kind);

    private protected OntologyComplexDataType(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the wire kind without closing the set of future discriminator values.</summary>
    public string? Kind => GetString(JsonPropertyNames.Kind);

    internal static OntologyComplexDataType Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Kind) switch
        {
            "primitive" => new OntologyPrimitiveDataType(node),
            "any" => new OntologyAnyDataType(node),
            "struct" => new OntologyStructDataType(node),
            "timeSeries" => new OntologyTimeSeriesDataType(node),
            _ => new OntologyUnknownDataType(node)
        };
}

/// <summary>A primitive or service-defined state data type within a recursive logical type.</summary>
public sealed class OntologyPrimitiveDataType : OntologyComplexDataType
{
    /// <summary>Initializes a primitive node for in-memory authoring.</summary>
    public OntologyPrimitiveDataType() : base("primitive")
    {
    }

    internal OntologyPrimitiveDataType(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the service-defined primitive type, such as <c>double</c> or <c>string</c>.</summary>
    public string? DataType
    {
        get => GetString(JsonPropertyNames.DataType);
        set => SetString(JsonPropertyNames.DataType, value);
    }
}

/// <summary>An intentionally schema-free nested value, using <c>kind: "any"</c>.</summary>
public sealed class OntologyAnyDataType : OntologyComplexDataType
{
    /// <summary>Initializes an open nested value type.</summary>
    public OntologyAnyDataType() : base("any")
    {
    }

    internal OntologyAnyDataType(JsonObject node) : base(node)
    {
    }
}

/// <summary>An anonymous struct with declared fields in authored order.</summary>
public sealed class OntologyStructDataType : OntologyComplexDataType
{
    /// <summary>Initializes an empty struct node for in-memory authoring.</summary>
    public OntologyStructDataType() : base("struct")
    {
    }

    internal OntologyStructDataType(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the logical fields. No row-value validation or materialization occurs in the SDK.</summary>
    public IList<OntologyStructField> Fields =>
        CreateObjectList(JsonPropertyNames.Fields, node => new OntologyStructField(node));
}

/// <summary>An ordered sequence of recursively typed values, using <c>kind: "timeSeries"</c>.</summary>
public sealed class OntologyTimeSeriesDataType : OntologyComplexDataType
{
    /// <summary>Initializes a time-series node for in-memory authoring.</summary>
    public OntologyTimeSeriesDataType() : base("timeSeries")
    {
    }

    internal OntologyTimeSeriesDataType(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the logical type of one time-series element.</summary>
    public OntologyComplexDataType? ElementType
    {
        get => GetObject(JsonPropertyNames.ElementType, Create);
        set => SetObject(JsonPropertyNames.ElementType, value);
    }
}

/// <summary>A field declaration in a struct logical type.</summary>
public class OntologyStructField : JsonNodeBackedModel
{
    /// <summary>Initializes an empty field declaration.</summary>
    public OntologyStructField()
    {
    }

    internal OntologyStructField(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the field name.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the recursive logical field type.</summary>
    public virtual OntologyComplexDataType? Type
    {
        get => GetObject(JsonPropertyNames.Type, OntologyComplexDataType.Create);
        set => SetObject(JsonPropertyNames.Type, value);
    }
}

/// <summary>
/// A logical type whose <c>kind</c> is not recognized. The discriminator and complete nested JSON
/// remain unchanged during unrelated edits; the SDK does not reinterpret it as a primitive.
/// </summary>
public sealed class OntologyUnknownDataType : OntologyComplexDataType
{
    internal OntologyUnknownDataType(JsonObject node) : base(node)
    {
    }
}

internal static class Discriminator
{
    internal static string? Read(JsonObject node, string property, string? defaultValue = null) =>
        !node.ContainsKey(property) ? defaultValue
        : node[property] is JsonValue value && value.TryGetValue(out string? text) ? text
        : null;
}
