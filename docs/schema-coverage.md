# TMSL++ schema coverage

This SDK uses typed, JSON-backed models for the authoring concepts listed
below. Every typed edit mutates the original JSON tree. Unknown properties,
unknown collection entries, and unmodeled collections remain in that tree and
survive unrelated edits.

The coverage source is the Ontology V2 PRD and the TMSL++ metamodel
specifications. The public schema is still in preview, so this matrix must be
reviewed when those contracts change.

## Typed coverage

| JSON location | Typed members |
|---|---|
| document root | `name`, `description`, `compatibilityLevel` |
| `model.tables[]` | `name`, `description`, `columns`, `partitions` |
| `model.tables[].columns[]` | `name`, `dataType` |
| `model.tables[].partitions[]` | `name`, `source.type`, `source.expression` |
| `model.relationships[]` | `name`, `fromTable`, `fromColumn`, `toTable`, `toColumn` |
| `model.entities[]` | `name`, derived `namespace` and `displayName`, `lineageTag`, `backingTable`, `description`, `annotations`, `synonyms`, `additionalBackingTables`, `displayNameProperty`, `keyProperties`, `properties` |
| `model.entities[].annotations[]` | `name`, `value` |
| `model.entities[].additionalBackingTables[]` | `table`, `relationship` |
| `model.entities[].properties[]` | `name`, derived `namespace` and `displayName`, `lineageTag`, `dataType`, `description`, `annotations`, `synonyms`, `backingConfiguration` |
| `model.entities[].properties[].backingConfiguration` | `type`, `valueColumn.table`, `valueColumn.column` |
| `model.entityRelationships[]` | `name`, derived `namespace` and `displayName`, `lineageTag`, `description`, `annotations`, `synonyms`, `fromEntity`, `toEntity`, `backingConfiguration` |
| `model.entityRelationships[].backingConfiguration` | `type`, `relationship`, `fromRelationship`, `toRelationship` |

Entity names are required and unique by canonical
`OntologyQualifiedName`. TMSL++ entity and entity-relationship collections
require compatibility level `1000000`.

## Lossless passthrough

The serializer preserves content that has no typed API, including:

- unknown properties on every typed object;
- nonprojectable entries in known arrays;
- unknown backing-configuration variants;
- unmodeled `model` collections;
- property and array ordering in normal serialization.

Malformed known entities are the exception. An entity object without a
non-empty string `name`, or a model with duplicate canonical entity names, is
rejected instead of being hidden from the typed collection.

## Intentional deferrals

These specification families do not yet have complete typed APIs:

- namespaces;
- reusable properties;
- inheritance and union-backed entities;
- time-series and other polymorphic property bindings;
- rules, metrics, and resource links;
- the full semantic-model table surface, including measures and advanced
  partition sources;
- offline semantic and reference validation;
- generated schema drift detection and semantic equality.

Unknown JSON for these families remains lossless. Passthrough is not a claim
that the SDK supports authoring them. Add typed APIs only after the owning
metamodel contract is approved, then add fixture-based round-trip tests here.

## Contract sources

- Ontology SDK PRD, Azure DevOps PR 1066439.
- SDK design, Azure DevOps PR 1027534.
- TMSL++ compatibility-level specification.
- TMSL++ semantic-enrichment specification.
- TMSL++ additional-backing-tables specification.
