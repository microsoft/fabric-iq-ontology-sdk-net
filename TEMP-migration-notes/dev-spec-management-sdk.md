# Dev Spec: Ontology Management SDK (.NET) — TMSL++ / Ontology v2

- **Owner:** nalehman
- **Status:** Draft (for team review)
- **Scope:** `Microsoft.Fabric.Ontology.Sdk` (.NET management SDK) — the object model
  it exposes and its (non-)dependency on TOM. Backend/CICD contract is owned
  separately by Vidya's design (`ontology-process` →
  `docs/workstreams/tmslpp-public-api/engineering-design-public-api-tmslpp.md`).

## Summary

The SDK is being migrated from the legacy v1 multi-part artifact definition to the
TMSL++ ("ontology v2") definition. It exposes a small, **name-based, ontology-shaped
object model** for CRUD on Ontology items, and reads/writes the definition as a
single **`model.bim`** (TMSL++ JSON) via the Fabric Public API
`getDefinition`/`updateDefinition`. **The SDK does not depend on TOM** (Tabular
Object Model) or on the Analysis Services library — it uses a hand-rolled
`System.Text.Json` codec. Rationale in the decision section below.

## Object model we expose (OM)

Public surface is intentionally minimal and reference-by-**name** (no
client-generated IDs, no data-binding graph). Full fidelity to the underlying
`model.bim` is preserved even for members the OM doesn't surface (see Fidelity).

| Type | Members |
|------|---------|
| `OntologyClient` | `List/Create/Get/Update/DeleteOntology` (+ `…Async`). Ctor takes endpoint + `TokenCredential`. |
| `Ontology` | `Id`, `DisplayName`, `Description`, `CompatibilityLevel?`, `Tables[]`, `Relationships[]`, `Entities[]`, `AddTable/AddRelationship/AddEntity`. |
| `OntologyTable` | `Name`, `Columns[]`, `Partitions[]`, `AddColumn/AddPartition`. |
| `OntologyColumn` | `Name`, `DataType`. |
| `OntologyPartition` | `Name`, `SourceType` (default `"m"`), `SourceExpression`. |
| `OntologyRelationship` | `Name`, `FromTable`, `FromColumn`, `ToTable`, `ToColumn`. |
| `OntologyEntity` | `Name`, `BackingTable`, `DisplayNameProperty`, `KeyProperties[]`, `Properties[]`, `AddProperty`. |
| `OntologyEntityProperty` | `Name`, `DataType`, `BackingColumn` (`OntologyColumnReference`). |
| `OntologyColumnReference` | `Table`, `Column`. |

`Tables`/`Columns`/`Partitions`/`Relationships` are standard TMSL; `Entities` (and
their properties/backing columns) are the TMSL++ extension. All members are
`virtual` for mockability, per Azure SDK guidelines.

## Decision: no dependency on TOM

**We will not take a dependency on TOM / the Analysis Services library.** Written
down per manager sign-off.

- **Why not:** the only TOM build that understands TMSL++ is an **internal fork** of
  the AS engine (`Analysis Services/engine`, `feature/Ontology`). It is **not a
  publicly shippable package**, so a public management SDK cannot depend on it.
  Depending on stock TOM would not understand the TMSL++ `entities`/
  `entityRelationships` extensions.
- **What we do instead:** a small internal codec (`Tmsl/TmslModels.cs` +
  `TmslPlusPlusCodec` + `OntologyTmslMapper`) serializes the OM to/from the
  `model.bim` JSON with `System.Text.Json`. TMSL++ is a superset of TMSL, and the
  parts we surface are stable, so a hand-rolled codec is low-risk.
- **Fidelity guarantee:** every codec type carries `[JsonExtensionData]`, and save
  starts from the last-read document and mutates only OM-controlled fields by name.
  So **lineage tags, measures, annotations, and any TMSL(++) members the OM does not
  model round-trip losslessly** through load → modify → save. The server remains the
  source of truth for TOM-level validation (it parses our `model.bim` with TOM on
  the workload side).
- **Trade-off accepted:** the SDK must track TMSL++ shape changes by hand rather than
  inheriting them from a TOM upgrade. Mitigated by keeping the surface small +
  passthrough fidelity + golden-fixture tests captured from the live service.

## Definition format / API contract the SDK targets

Per the backend design, item `featureLevel` (V1/V2) is the discriminator and V2
defaults to **TMDL**; a single-file `model.bim` requires the **`?format=TMSL`** query
parameter:

- `getDefinition?format=TMSL` → single `model.bim` part (TMSL++ JSON).
- `updateDefinition?format=TMSL` → `parts[]` containing `model.bim`.
- On a V2 item, **omitting `?format=` defaults to TMDL** and a `model.bim` payload is
  rejected (`400 CorruptedPayload`).

**Action item (open):** the SDK currently writes/reads a `model.bim` part but does
**not** pass `?format=TMSL`. It must send `?format=TMSL` on get/update for V2 items,
or adopt TMDL. Confirm the wiring against a live V2 item (capture script in the
branch's `TEMP-migration-notes/`).

## Validation plan

- Unit tests: codec round-trip + fidelity (lineage/unknown-member preservation) —
  currently 96/96 green.
- E2E: recorded playback tests; must be re-recorded against a live V2 workspace.
- Golden fixture: capture a real V2 `model.bim` from EDOG/CST and assert codec
  stability against it (preflight script exists).

## Open questions

1. **`?format=TMSL` wiring** — confirm the SDK passes it on get/update for V2 items
   (see action item). Blocks correct live behavior.
2. **TMSL vs TMDL as the SDK's on-wire format** — V2 default is TMDL. We chose single
   `model.bim` (TMSL) for a simple whole-document model; confirm that's acceptable
   long-term vs. following the Semantic-Model TMDL default.
3. **Unmodeled TMSL++ members** — `entityRelationships`, `additionalBackingTables`/
   TimeSeries, `keyProperties` serialization, `measures`, and `columns[].sourceColumn`
   are carried as passthrough but not yet surfaced/verified against real output.
4. **featureLevel / feature flag** — how does the SDK behave against a V1 item or when
   `OntologyAlmTmslPlusPlus` is off? (Likely: surface the backend `400` clearly.)
5. **Auto-projection** — the backend can infer tables/columns; does the SDK need to
   represent "explicit vs inferred", or always send explicit? (See design §8.)

## References

- Backend/CICD design: `ontology-process` →
  `docs/workstreams/tmslpp-public-api/engineering-design-public-api-tmslpp.md`
- AS fork (internal): `Analysis Services/engine` `feature/Ontology`; TOM-integration
  strategy `WS-TMSLpp-spike/design/ac1-tom-integration-strategy.md`
- SDK migration handoff: this repo `TEMP-migration-notes/HANDOFF.md`
- Feature: ADO `powerbi/Ontology` #2150082
