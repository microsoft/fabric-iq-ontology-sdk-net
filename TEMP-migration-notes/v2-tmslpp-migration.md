<!--
  TEMPORARY WORKING ARTIFACT — DELETE BEFORE MERGE.
  This is a disposable copy of the v2/TMSL++ migration plan that travels with the
  `dev/nalehman/ontology-v2-tmslpp-migration` branch for reviewer context.
  The authoritative plan lives in the session workspace. Remove this whole
  `TEMP-migration-notes/` folder as part of the final cleanup step.
-->

# Ontology SDK → v2 / TMSL++ Migration Plan

## Problem

The `Microsoft.Fabric.Ontology.Sdk` (.NET) reads and writes the **v1 artifact
definition** — a multi-part directory layout the SDK builds by hand:

```
.platform
definition.json
EntityTypes/{id}/definition.json
EntityTypes/{id}/DataBindings/{guid}.json
RelationshipTypes/{id}/definition.json
RelationshipTypes/{id}/Contextualizations/{guid}.json
```

The platform is moving the ontology item definition to **TMSL++ (aka "ontology
v2")**: a single canonical TMSL-based JSON model, layered on the Tabular Model
Scripting Language, with TOM (Tabular Object Model) as the working
representation. The backend (`workload-digitaloperations`) already implements v2
read/write behind the `OntologyTmsl` feature flag. Vidya is building the new
Git/CICD/ALM handlers on top of the same TMSL++ shape.

This SDK has **never been publicly released**, so we take a **clean break**:
delete the v1 path, ship v2/TMSL++ only, bump the beta version. Stay on the
`1.0.0-beta.*` line (do **not** go to 2.0.0) so `1.0.0` is preserved for the
public GA.

## Confirmed decisions

- **Clean break** — v2/TMSL++ only. Remove the v1 artifact-definition read/write
  path entirely. Bump `PackageVersion` `1.0.0-beta.2` → `1.0.0-beta.3` (stay on
  the beta line; reserve `1.0.0` for public GA).
- **Surface area** — plan will implement the migration *plus* fully evaluate 3
  surface-area options and recommend one; nalehman picks at review (see
  "Surface-area options" below). No code committed to a single option until the
  decision is made.

## What v2 / TMSL++ actually is (grounded findings)

**On disk (backend, `Library/Ontology/src/Store/V4/`):**
- Phase 1: single file `TmslDefinition/ontology.json`
  (`OneLakeOntologyDefinitionStore.cs`).
- Phase 2: segmented — `TmslDefinition/manifest.json` +
  `TmslDefinition/{skeleton,tables,entities,relationships,expressions,entityRelationships}/{hash}.json`
  (`SegmentedOntologyDefinitionStore.cs`, `OntologyManifest.cs`,
  `OntologySegmentCodec.cs`).
- Manifest shape:
  `{ schemaVersion, skeleton, tables?, entities?, relationships?, expressions?, entityRelationships? }`;
  `tables`/`entities` are ordered arrays of `{ name, segment }`.

**Public API / Git export (`ontology-process` public-api design):**
- Canonical minimal TMSL++ JSON in OneLake; API/Git exports as either
  `model.bim` (`?format=TMSL`) or `definition/*.tmdl` (`?format=TMDL`).
- Explicit TMDL export expands to
  `definition/{database,model}.tmdl`, `definition/tables/*.tmdl`,
  `definition/entities/*.tmdl`, `definition/relationships.tmdl`,
  `definition/entityRelationships.tmdl`, `definition/expressions.tmdl`.

**The definition contract (V4 backend):**
- `GET/POST/DELETE /v4/workspaces/{workspaceId}/ontologies/{itemId}/definition`
  (`OntologyDefinitionController.cs`), whole-document replace, optimistic
  concurrency (ETag). Gated on `FeatureNames.OntologyTmsl`.

**TMSL++ = TMSL + ontology extensions:**
- Core TMSL/TOM: `tables[]`→Table, `relationships[]`→Relationship,
  `expressions[]`→model expressions.
- `++` extensions: `entities[]` (= ontology entity types),
  `entityRelationships[]` (= relationship/contextualization layer), under an
  `iq:*` namespace. Must remain valid TMSL if extensions are stripped.

**Concept mapping (v1 SDK → TMSL++):**

| v1 SDK concept | TMSL++ concept |
|---|---|
| `EntityType` | `entities[]` entry (+ backing `tables[]` Table) |
| `EntityTypeProperty` | entity `properties[]` (`name`, `dataType`, `backingColumn{table,column}`, `lineageTag`) |
| `TimeSeriesProperties` | property + backing table/partition config |
| entity key (`EntityIdParts`) | `keyProperties[]` on entity |
| `DisplayNamePropertyId` | `displayNameProperty` on entity |
| `DataBinding` / `SourceTableProperties` | backing `Table` partition/source (+ `additionalBackingTables[]`, `unionWith[]`) |
| `RelationshipType` + `Contextualization` | `entityRelationships[]` (+ TOM `relationships[]`) |
| namespace/visibility/redefines | entity/property metadata / annotations |

## Critical risk: the forked Analysis Services / TOM library

- Backend currently references **stock `Microsoft.AnalysisServices` 19.101.1**
  (`Directory.Packages.props`) and **strips `entities`/`entityRelationships`
  before TOM validation** (`OntologyValidationContext.TomCoreProjection`) — i.e.
  **stock TOM cannot yet round-trip TMSL++ entities**.
- A **forked TOM that natively handles TMSL++ exists** (Carlos Caceres cut
  builds; Rachel Teitelbaum added custom TMSL rules in the AS engine repo), but
  **no verified repo/branch/Azure Artifacts feed/package coordinates were
  found**. This is the top open dependency for Option B/C below.

## Surface-area options (to evaluate and recommend)

**Option A — Keep ontology-oriented surface, re-target serialization to v2.**
Same public types (`OntologyClient`, `Ontology`, `EntityType`,
`RelationshipType`, …); rewrite only `BuildUpdateRequest` /
`DeserializeFromFabricParts` to emit/parse canonical TMSL++ JSON and call the V4
`/definition` endpoint. Hand-build/parse the TMSL++ JSON with
`System.Text.Json` (no AS dependency).
- Pros: minimal public-surface churn; no external non-public dependency; fastest
  to ship; preserves the simple `UpdateOntology()` model.
- Cons: SDK re-implements TMSL++ shape by hand → drifts from spec as `++` grows
  (measures, unions, additional backing tables); no TOM validation client-side.

**Option B — New TOM / AnalysisServices-forwarding surface.**
Depend on the **forked** `Microsoft.AnalysisServices` (TMSL++-aware), forward its
`Model`/`Table`/`Column`/`Relationship` + ontology `entities` abstractions to
users. Customers manipulate TOM the same way they manage a semantic model.
- Pros: best long-term lifecycle; spec fidelity comes "for free" from the shared
  library; consistent with Power BI / semantic-model tooling; validation via
  `Model.Validate()`.
- Cons: **hard dependency on a non-public fork** (blocking until coordinates +
  public/redistributable feed exist); dramatic surface change; heavier learning
  curve; netstandard2.0 compatibility of the fork unverified.

**Option C — Hybrid: ontology-friendly facade over a TOM/TMSL++ core.**
Internal core uses TOM (forked AS) for fidelity; public surface stays
ontology-shaped (A-like ergonomics) with an escape hatch to the underlying TOM
`Model`.
- Pros: ergonomics of A + fidelity of B; lets us swap the core later.
- Cons: most engineering; still inherits the forked-AS dependency risk.

**Preliminary recommendation:** **Option A now**, structured so the internal
serialization core is isolated behind an interface, leaving a clean path to
**Option C** once the forked-AS package has real, redistributable coordinates.
Rationale: unblocks immediately (no dependency on an unshipped fork), keeps
public churn low, and doesn't foreclose the better long-term lifecycle.

## Open questions to resolve with owners

- **Forked AS coordinates** — repo/branch/feed/package + license/redistribution
  for a *public* NuGet consumer. Owners: Carlos Caceres Alvarado, Rachel
  Teitelbaum, Marius Dumitru. (Blocks B/C.)
- **API version** — is v2 definition on `Microsoft.Fabric.Api` (like v1) or the
  workload's `/v4/.../definition` endpoint directly? Owners: Raul Alonso.
  Determines whether we keep the `Microsoft.Fabric.Api` dependency or call the
  definition API another way.
- **On-disk target for the SDK** — single canonical `ontology.json` vs segmented
  manifest vs TMDL export. SDK should target the **canonical minimal TMSL++
  JSON** the definition API accepts; confirm the accepted request shape.
- **Feature-flag/GA timeline** for `OntologyTmsl` / `OntologyAlmTmslPlusPlus`.
- **Migration of existing v1 items** — is there a server-side v1→v2 upgrade, or
  are v2 items net-new only? (Backend docs say v2 is a parallel path, no
  implicit migration.)

## Todos (execution order)

1. **artifact-in-repo** — Add a disposable in-repo copy of this plan under a
   clearly-temporary path (e.g. `migration-notes/v2-tmslpp-migration.md`, added
   to `.gitignore` or a `TEMP-` prefixed folder) so it travels with the branch
   and is easy to delete later.
2. **confirm-contract** — Resolve the open questions above with owners; pin down
   the exact TMSL++ JSON request/response the definition API accepts and the API
   version/endpoint. Capture golden sample payloads.
3. **fork-spike** — Time-boxed spike: obtain forked-AS coordinates, confirm
   netstandard2.0/redistributable/public-feed viability. Output: go/no-go for
   Options B/C.
4. **surface-decision** — Present Options A/B/C with the spike results; nalehman
   selects. (Gate before heavy implementation.)
5. **serialization-core** — Implement the TMSL++ canonical-JSON
   serializer/deserializer behind an internal `IOntologyDefinitionCodec`
   interface (isolates the format so a TOM core can replace it later). Map every
   concept in the table above; round-trip golden samples.
6. **client-retarget** — Rewrite `OntologyClient` create/get/update/delete to use
   the v2 definition contract (endpoint, ETag/optimistic concurrency, payload).
   Remove v1 part-building (`BuildUpdateRequest`, `DeserializeFromFabricParts`,
   part-path helpers).
7. **model-surface** — Adjust public models to the chosen option (A: keep +
   extend for `++` additions like additional backing tables / unions / measures;
   C: add TOM escape hatch). Update `OntologyModelFactory`.
8. **remove-v1** — Delete dead v1 code paths, v1-specific models/fields, and the
   old `.platform`/parts logic. Bump `PackageVersion` to `1.0.0-beta.3`.
9. **tests** — Rewrite unit tests for v2 serialization + golden-payload
   round-trips; update recorded/session-based tests; add TMSL++ fidelity tests
   (entities, relationships, keys, display name, backing tables, unions).
10. **samples-docs** — Update `README.md`, `samples/`, and XML docs to the v2
    model and new concepts. Remove v1 examples.
11. **validate** — `build.ps1` + full test pass; smoke-test against a v2-enabled
    workspace/item if available.
12. **cleanup** — Delete the temporary in-repo migration artifact (todo 1) before
    final merge unless we decide to keep it.

## Notes

- Authoritative plan lives in the session folder; todo 1 places a disposable
  copy in the repo per request.
- Keep serialization behind `IOntologyDefinitionCodec` regardless of chosen
  option — it's the seam that makes a future TOM swap cheap.
- No dates/estimates by request.
