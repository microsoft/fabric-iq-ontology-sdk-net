# Golden samples — TMSL++ (`model.bim`) payloads

> ⚠️ **CORRECTION (2026-07-07): two different shapes exist. `04` is the real one.**
>
> Samples `01`–`03` were hand-built from the **workload V4 REST DTOs**
> (`Models/V4/Ontology/*.cs`). That is the shape of the `/v4/.../definition` REST
> API — **NOT** the `model.bim` the SDK actually reads/writes.
>
> The `?format=TMSL` `model.bim` is **TOM-native serialization**: the workload
> round-trips it through `Microsoft.AnalysisServices.Tabular.JsonSerializer`
> `DeserializeDatabase` / `SerializeDatabase` (confirmed in
> `Library/CICD/src/Handlers/V6/OntologyAlmHandlerV6.cs` and the public-api design
> doc §5). Its shape differs from the V4 DTOs in ways that **break** a V4-shaped
> parser:
> - `entities[].displayNameProperty` — **singular string** (not `displayNameProperties` list)
> - `entities[].properties[].backingColumn` — **object `{ table, column }`** (not a string; no property-level `backingTable`)
> - `tables[].measures[]`, `model.name` present
>
> **`04-tom-native-serdes-demo.json` is the authoritative fixture** (verbatim from
> the AS team's real serdes demo, `workload-digitaloperations` PR 1009909). The SDK
> codec is grounded on it. `01`–`03` are kept only as V4-REST-DTO illustrations —
> do **not** use them as `model.bim` fixtures.

Reference payloads for the v2/TMSL++ migration. `04` is the JSON that goes
into the **single `model.bim` part** the SDK writes via
`updateDefinition?format=TMSL` (and reads back via `getDefinition?format=TMSL`).

The V4-DTO illustrations (`01`–`03`) are grounded in:
- DTOs: `workload-digitaloperations/Service/.../Models/V4/Ontology/*.cs`
  (`TmslDocumentDto`, `TmslModelDto`, `DataSourceDto`, `ColumnDto`, `PartitionDto`,
  `PartitionSourceDto`, `ExpressionDto`, `EntityTypeDto`, `EntityPropertyDto`,
  `AdditionalBackingTableDto`, `EntityRelationshipDto`,
  `EntityRelationshipBackingConfigurationDto`, `AnnotationDto`).
- Public-api design: `ontology-process/docs/workstreams/tmslpp-public-api/engineering-design-public-api-tmslpp.md`.
- Backend validator fixtures: `workload-digitaloperations/Library/Ontology/test/Validation/V4/OntologyDocumentValidatorTests.cs`.

The real `model.bim` shape (`04`) is grounded in:
- AS engine PR 1007238 ("Add Entity and Property TM object types", branch
  `feature/Ontology`) — Entity/Property serialize references as name strings /
  `{table,column}` objects.
- AS serdes demo: `workload-digitaloperations` PR 1009909
  (`dev/masonstevens/tool-tmslpp-serialization-demo`).

> These will be **promoted into the SDK test project** as round-trip fixtures when
> the serialization core (Story 2183332) lands. Delete this whole
> `TEMP-migration-notes/` folder before merge.

## Files

| File | What it exercises |
|---|---|
| `01-minimal-auto-projected.json` | On-disk **minimal** form: `tables[]` + `relationships[]` + `expressions[]`, **no** `entities[]`/`entityRelationships[]` (server infers them). Mirrors `SemanticModelWrapperGenerator` output. |
| `02-explicit-full.json` | **Explicit** form the public API import/export uses: two entities with `properties`, `keyProperties`, `displayNameProperties`, and an `entityRelationships[]` entry with `backingConfiguration`. |
| `03-timeseries.json` | Time-series binding: a `propertyType: "TimeSeries"` property sourced from a separate `SensorReadings` table via `additionalBackingTables[{ type: "TimeSeries", orderingColumn }]`. |

## Document shape (top level)

```jsonc
{
  "description": "…",            // optional; server-managed id/name are NOT sent
  "compatibilityLevel": 1700,     // optional int
  "model": { … }                  // REQUIRED
}
```

## SDK (v1) → TMSL++ (v2) mapping quick-ref

| v1 SDK member | v2 TMSL++ location | Notes |
|---|---|---|
| `EntityType.Id (long)` | — | Dropped. Identity = `entities[].name` + server `lineageTag`. |
| `EntityType.Name` | `entities[].name` | Required. |
| `EntityType.DisplayNamePropertyId (long?)` | `entities[].displayNameProperties (string[])` | **Now a list of names.** |
| `EntityType.EntityIdParts (long[])` | `entities[].keyProperties (string[])` | By property name. |
| `EntityTypeProperty` (static) | `entities[].properties[]` `propertyType:"Default"` | `{ name, dataType, backingTable, backingColumn }`. |
| `EntityType.TimeSeriesProperties[]` | `entities[].properties[]` `propertyType:"TimeSeries"` | Merged into one `properties[]`. |
| `DataBinding` (col→prop map) | `tables[]` (`columns`+`partitions`) **and** property `backingTable`/`backingColumn` | Table is first-class TOM; property refs it by name. |
| `DataBinding.TimestampColumnName` | `additionalBackingTables[].orderingColumn` (type `TimeSeries`) | |
| `DataBinding.SourceTableProperties` (Lakehouse/Eventhouse) | `tables[].partitions[].source` / `expressions[]` | M/entity partition source. |
| `RelationshipType` + `Contextualization` | `entityRelationships[]` (+ optional TOM `relationships[]`) | `fromEntity`/`toEntity` by name. |
| `RelationshipType.Source/TargetEntityTypeId` | `entityRelationships[].fromEntity`/`toEntity` | By entity name. |

## Enums (camelCase on the wire)

- `dataType` (`TmslDataTypeDto`): `automatic`, `string`, `int64`, `double`,
  `dateTime`, `decimal`, `boolean`, `binary`, `unknown`, `variant`.
- `propertyType` (`PropertyTypeDto`): `Default`, `TimeSeries`.
- partition `mode` (`PartitionModeDto`): `directQuery`, `directLake`.
- partition `source.type`: `m` | `entity` (also TOM-native `calculated` passes through).
- `expressions[].kind` (`ExpressionKindDto`): `m`.
- `additionalBackingTables[].type` (`AdditionalBackingTableTypeDto`): `Default`, `TimeSeries`.
- `backingConfiguration.backingType` (`BackingTypeDto`): `Relationship`, `Table`, `Entity`.

## Open confirms (flagged on Story 2183330)

1. `additionalBackingTables[].relationship` — does it name a **TOM** relationship
   (as modeled in `03-timeseries.json`) or an **entityRelationship**? The DTO
   summary says "via an entity relationship"; confirm with backend before locking
   the codec.
2. Whether the SDK must emit the **explicit** form (entities present) on write —
   design doc says import expects explicit + reverse-infers to minimal, so
   `02-explicit-full.json` is the SDK's write target, not `01`.
