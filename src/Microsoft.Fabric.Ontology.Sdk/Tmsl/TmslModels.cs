// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Microsoft.Fabric.Ontology.Sdk.Tmsl;

// TMSL++ (ontology v2) document model. These are internal DTOs that mirror the backend
// contract (workload-digitaloperations Models/V4/Ontology/*.cs) exactly. They are the
// on-the-wire shape of the single `model.bim` part the SDK reads/writes via
// getDefinition/updateDefinition?format=TMSL.
//
// Every type carries a JsonExtensionData bag so unknown/forward-compat members (measures,
// hierarchies, future ++ additions) round-trip without shearing — matching the SDK's
// existing anti-shearing philosophy (OntologyJsonHelper.MergeWithRaw).
//
// Enum-like fields (dataType, propertyType, mode, kind, backingType, type) are modeled as
// plain strings so unknown values round-trip and the SDK stays backend-first on validation.

internal sealed class TmslDocument
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("compatibilityLevel")]
    public int? CompatibilityLevel { get; set; }

    [JsonPropertyName("model")]
    public TmslModel? Model { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslModel
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("expressions")]
    public IList<TmslExpression>? Expressions { get; set; }

    [JsonPropertyName("tables")]
    public IList<TmslTable>? Tables { get; set; }

    [JsonPropertyName("relationships")]
    public IList<TmslRelationship>? Relationships { get; set; }

    [JsonPropertyName("entityRelationships")]
    public IList<TmslEntityRelationship>? EntityRelationships { get; set; }

    [JsonPropertyName("entities")]
    public IList<TmslEntity>? Entities { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslTable
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("isHidden")]
    public bool? IsHidden { get; set; }

    [JsonPropertyName("dataCategory")]
    public string? DataCategory { get; set; }

    [JsonPropertyName("sourceLineageTag")]
    public string? SourceLineageTag { get; set; }

    [JsonPropertyName("columns")]
    public IList<TmslColumn>? Columns { get; set; }

    [JsonPropertyName("partitions")]
    public IList<TmslPartition>? Partitions { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslColumn
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("dataType")]
    public string? DataType { get; set; }

    [JsonPropertyName("sourceColumn")]
    public string? SourceColumn { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("isHidden")]
    public bool? IsHidden { get; set; }

    [JsonPropertyName("isKey")]
    public bool? IsKey { get; set; }

    [JsonPropertyName("isNullable")]
    public bool? IsNullable { get; set; }

    [JsonPropertyName("isUnique")]
    public bool? IsUnique { get; set; }

    [JsonPropertyName("formatString")]
    public string? FormatString { get; set; }

    [JsonPropertyName("dataCategory")]
    public string? DataCategory { get; set; }

    [JsonPropertyName("sourceLineageTag")]
    public string? SourceLineageTag { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslPartition
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("mode")]
    public string? Mode { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("source")]
    public TmslPartitionSource? Source { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslPartitionSource
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("expression")]
    public string? Expression { get; set; }

    [JsonPropertyName("expressionSource")]
    public string? ExpressionSource { get; set; }

    [JsonPropertyName("entityName")]
    public string? EntityName { get; set; }

    [JsonPropertyName("schemaName")]
    public string? SchemaName { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslExpression
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("expression")]
    public string? Expression { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslRelationship
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("fromTable")]
    public string? FromTable { get; set; }

    [JsonPropertyName("fromColumn")]
    public string? FromColumn { get; set; }

    [JsonPropertyName("toTable")]
    public string? ToTable { get; set; }

    [JsonPropertyName("toColumn")]
    public string? ToColumn { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslEntity
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("backingTable")]
    public string? BackingTable { get; set; }

    [JsonPropertyName("keyProperties")]
    public IList<string>? KeyProperties { get; set; }

    // TOM serializes DisplayNamePropertyID as a plain property-name string (singular).
    // Confirmed by AS engine PR 1007238 and the real model.bim fixture (04).
    [JsonPropertyName("displayNameProperty")]
    public string? DisplayNameProperty { get; set; }

    [JsonPropertyName("additionalBackingTables")]
    public IList<TmslAdditionalBackingTable>? AdditionalBackingTables { get; set; }

    [JsonPropertyName("properties")]
    public IList<TmslEntityProperty>? Properties { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslEntityProperty
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("dataType")]
    public string? DataType { get; set; }

    [JsonPropertyName("propertyType")]
    public string? PropertyType { get; set; }

    // TOM serializes BackingColumn as an object reference { table, column } (not a plain
    // string). Confirmed by AS engine PR 1007238 and the real model.bim fixture (04).
    [JsonPropertyName("backingColumn")]
    public TmslColumnReference? BackingColumn { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslColumnReference
{
    [JsonPropertyName("table")]
    public string? Table { get; set; }

    [JsonPropertyName("column")]
    public string? Column { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslAdditionalBackingTable
{
    [JsonPropertyName("table")]
    public string? Table { get; set; }

    [JsonPropertyName("relationship")]
    public string? Relationship { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("orderingColumn")]
    public string? OrderingColumn { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslEntityRelationship
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("lineageTag")]
    public string? LineageTag { get; set; }

    [JsonPropertyName("fromEntity")]
    public string? FromEntity { get; set; }

    [JsonPropertyName("toEntity")]
    public string? ToEntity { get; set; }

    [JsonPropertyName("backingConfiguration")]
    public TmslEntityRelationshipBackingConfiguration? BackingConfiguration { get; set; }

    [JsonPropertyName("annotations")]
    public IList<TmslAnnotation>? Annotations { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslEntityRelationshipBackingConfiguration
{
    [JsonPropertyName("backingType")]
    public string? BackingType { get; set; }

    [JsonPropertyName("backingSource")]
    public string? BackingSource { get; set; }

    [JsonPropertyName("fromRelationship")]
    public string? FromRelationship { get; set; }

    [JsonPropertyName("toRelationship")]
    public string? ToRelationship { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

internal sealed class TmslAnnotation
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }
}
