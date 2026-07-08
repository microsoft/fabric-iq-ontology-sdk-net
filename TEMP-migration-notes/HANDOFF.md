# HANDOFF — TMSL++ (ontology v2) SDK migration

> **You are picking up an in-progress migration on branch
> `dev/nalehman/ontology-v2-tmslpp-migration`.** Read this first — it's the map.
> Everything under `TEMP-migration-notes/` is **disposable and must be deleted
> before merge** (see the last section).

---

## 1. TL;DR — what this branch does

Migrates the (never-publicly-released) `Microsoft.Fabric.Ontology.Sdk` from the old
**v1 "artifact definition"** schema (a multi-part directory: `EntityTypes/`,
`RelationshipTypes/`, `DataBindings/`, …) to the new **TMSL++ / "ontology v2"**
schema: a single canonical `model.bim` that is TOM-native TMSL serialization.

Design decision already made and implemented (**do not relitigate without asking
the owner, nalehman**):
- The SDK owns its **own name-based, ontology-shaped public surface** and a
  hand-rolled `System.Text.Json` codec. It does **NOT** depend on the internal-only
  Analysis Services (AS) fork. (The fork exists and supports TMSL++, but it's not a
  shippable public package — confirmed internal-only, so it was ruled out.)
- Clean break: v1 read/write is **removed**, not dual-supported. Version bumped on
  the beta line (`1.0.0-beta.2` → `1.0.0-beta.3`) since nothing shipped publicly.

## 2. Current state (as of this handoff)

- ✅ New name-based public models + rewritten `Ontology`.
- ✅ Internal fidelity-preserving codec + mapper (see §4).
- ✅ `OntologyClient` retargeted to write/read a single `model.bim`; **all v1
  serialization removed** (13 v1 model files deleted).
- ✅ Unit + E2E tests rewritten for v2. **Unit suite: 96/96 green.** Full solution
  builds clean under `TreatWarningsAsErrors`.
- ✅ README + all samples updated to the name-based surface.
- ⏳ **Not validated against a live v2-enabled service yet** — this is the main
  remaining work. See §5.
- ⏳ E2E `SessionRecords/*.json` are stale (v1-shaped) → need re-recording (§5).

Recent commits (newest first): `a8b71fa` (this plan+script), `cd1e98c` (the
retarget), `fb67492` (codec re-baseline), `37bf42f`, `230fe90`, `8d99835`.

## 3. Build & test — how to run everything

Durable instructions live in **`CONTRIBUTING.md`**. Quick reference:

```powershell
# Build (Release)
./build.ps1 -Configuration Release

# Unit tests (the suite you'll iterate on — 96/96 should pass)
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.Tests/Microsoft.Fabric.Ontology.Sdk.Tests.csproj

# Full solution build (what CI enforces; 0 warnings under TreatWarningsAsErrors)
dotnet build Microsoft.Fabric.Ontology.Sdk.sln -c Release

# Lint / analyzers
dotnet format Microsoft.Fabric.Ontology.Sdk.sln --verify-no-changes --severity warn

# E2E PLAYBACK (offline, uses recorded sessions — currently STALE, will fail until re-recorded)
dotnet tool restore   # first-time only, restores test-proxy
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj

# E2E RECORD (needs a live v2 workspace + auth — see the live-test plan)
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj `
  --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings
```

Runner is NUnit 4 / net8.0. The SDK itself targets **netstandard2.0**.

## 4. Architecture — the mental model you need

Data flows: **public `Ontology` object  ⇄  internal `TmslDocument` (codec POCOs)  ⇄
`model.bim` JSON string  ⇄  Fabric definition part**.

Source layout (`src/Microsoft.Fabric.Ontology.Sdk/`):

| File | Role |
|------|------|
| `OntologyClient.cs` | The client. CRUD + `*Definition` calls via the generated `Microsoft.Fabric.Api.Ontology` client. `BuildUpdateRequest` writes `.platform` + a single `model.bim` part; `DeserializeFromFabricParts` reads them back. |
| `Models/Ontology.cs` | Public root: `Tables` / `Relationships` / `Entities` + `AddTable`/`AddRelationship`/`AddEntity`. Holds an **internal `RawDocument`** (the decoded `TmslDocument`) for fidelity. |
| `Models/Ontology{Table,Column,ColumnReference,Partition,Relationship,Entity,EntityProperty}.cs` | The name-based public surface. Everything references by **name**, no client-generated IDs. All members `virtual` (mockability). |
| `Tmsl/TmslModels.cs` | Internal TOM-native POCOs (`TmslDocument`, `TmslModel`, `TmslTable`, …). **Every type has `[JsonExtensionData]`** so unknown/unmodeled members survive round-trips. |
| `Tmsl/TmslPlusPlusCodec.cs` | `TmslPlusPlusCodec.Instance` — `.Encode(TmslDocument)` / `.Decode(string)`. Just JSON ⇄ POCO. |
| `Tmsl/OntologyTmslMapper.cs` | The fidelity seam (see below). `ToOntology(doc)` and `ToDocument(ontology)`. |
| `Tmsl/IOntologyDefinitionCodec.cs` | Codec interface. |
| `OntologyJsonHelper.cs` | Misc JSON helpers; some methods (`ParseBigIntId`, `MergeWithRaw`, `BuildJsonArray`) are now **v1-era dead-ish** but still tested/green — left to avoid scope creep, candidate cleanup. |

### The fidelity philosophy (critical — don't break this)

The server owns members the SDK does **not** model: `lineageTag`s, `measures`,
`annotations`, and TMSL++ bits not yet surfaced (`entityRelationships`,
`additionalBackingTables`/TimeSeries, possibly `keyProperties` serialization).

`OntologyTmslMapper.ToDocument` therefore **starts from the decoded `RawDocument`
and mutates the raw leaf objects matched by name** (via `ByName`/`Lookup` helpers),
overwriting only the ergonomic-controlled fields. New leaves (no raw match) are
created fresh. Combined with `[JsonExtensionData]` everywhere, this means
**load → modify → save preserves everything the SDK doesn't understand.** Two unit
tests lock this in: `UpdateSurface_Preserves_LineageTags_On_Modified_Entity` and
`RoundTrip_Preserves_Unknown_ModelBim_Members`. If you add surface, keep this
property.

## 5. ⚠ The #1 open item: validate against a live v2 service

**Read `TEMP-migration-notes/v2-live-test-plan.md` in full.** The key finding:

There are **two API layers**, and the SDK may be aimed at the one that isn't live
yet:
- **Fabric Public API** (`getDefinition`/`updateDefinition`, base64 `model.bim`
  part) — *what the SDK currently calls*. The design doc flagged this as a
  follow-up ("current V6 path is TMDL").
- **MWC Workload API** (`.../v4/workspaces/{ws}/ontologies/{id}/definition`, raw
  TMSL body, MwcToken) — *the surface that works today*.

**So the first real task is a preflight capture to determine which surface is live**
and to get a *real* TMSL++ document to validate the codec against. Use the ready
script:

```powershell
pwsh ./TEMP-migration-notes/capture-v4-definition.ps1 -Environment EDOG `
    -TenantId <guid> -CapacityId <guid> -WorkspaceId <guid> -Cleanup
```

It follows the `mwc-workload-api-testing` skill (see §7), writes
`golden-samples/real-v4-<env>.json` (the golden fixture) and
`golden-samples/public-getdefinition-<env>.json` (tells you whether the Public API
`model.bim` path is live). **This must run on a devbox** with network+auth — it
cannot run on the author's current machine.

Outcomes:
- If Public API returns a `model.bim` part → SDK path is correct; adopt the capture
  as the unit golden fixture and re-record E2E (plan Phases 2–5).
- If only the v4/MWC endpoint works → decide with nalehman whether to **retarget the
  client to v4/MWC** or wait for the Public API path to ship.

Also verify against the real capture: `columns[].sourceColumn` (skill example has
it; our `OntologyColumn` models only `Name`/`DataType`), and where `entities` /
`entityRelationships` live (**inside `model`**).

## 6. Remaining work (authoritative list)

The live todo list is in the session DB (`todos` table). Snapshot:
- [ ] **validate** — live capture + reconcile codec + re-record E2E `SessionRecords/`
      (the recording for the renamed test
      `CreateOntologyWithEntityAndRelationshipBindings_WorksEndToEnd.json` is
      orphaned; `git rm` it after re-recording).
- [ ] **cleanup** — delete `TEMP-migration-notes/`; optionally trim the dead
      `OntologyJsonHelper` methods + their tests.
- 4 ADO user stories under feature **2150082** track this work — check their state.

## 7. Gotchas & non-obvious constraints

- **Namespace-vs-type collision:** inside `namespace ...Tmsl`, the bare name
  `Ontology` resolves to the **namespace** `Microsoft.Fabric.Ontology`, not the
  type. Use `Models.Ontology` in the mapper even with `using ...Models;`.
- **`TreatWarningsAsErrors=true` + `latest-recommended` analyzers:** e.g. CA1859
  fires if a private method returns `IList<T>` where `List<T>` would do (the Merge*
  helpers return `List<T>` on purpose). Public members need XML docs (CS1591) — that's
  why the codec POCOs are `internal`. XML `cref`s to `internal` members fail CS1574.
- **`InternalsVisibleTo` → `Microsoft.Fabric.Ontology.Sdk.Tests`** lets unit tests
  see the internal codec/mapper. E2E tests only touch the public surface.
- **`FabricApiVersion = "v1"`** in `OntologyClient` is the **Fabric REST api-version**
  — unrelated to ontology v1/v2. **Keep it.**
- **netstandard2.0** for the SDK (consumers on .NET Framework + modern .NET). Don't
  use APIs unavailable there.
- **Commit trailer:** every commit must end with
  `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`.
- CRLF→LF git warnings on these files are benign.

## 8. External references

- **Live-test plan & capture script:** `TEMP-migration-notes/v2-live-test-plan.md`,
  `TEMP-migration-notes/capture-v4-definition.ps1`.
- **Original migration plan/notes:** `TEMP-migration-notes/v2-tmslpp-migration.md`,
  and golden samples in `TEMP-migration-notes/golden-samples/`.
- **The API-testing recipe (authoritative):**
  `workload-digitaloperations/.github/skills/mwc-workload-api-testing/SKILL.md`
  (device-code → item → MWC token → v4 definition). Also `e2e-validation` skill +
  `tools/e2e-harness/`.
- **Backend / TMSL++ context:** `ontology-process` repo, esp.
  `docs/workstreams/WS-TMSLpp-spike/design/ac1-tom-integration-strategy.md`
  (Carlos's TOM-integration strategy). `workload-digitaloperations/copilot-docs/`
  (DAG-layered docs — note: `L1/ontology-item-definition.md` still describes the
  **v1** layout, not yet updated for TMSL++).
- **AS fork (internal-only):** Analysis Services `engine` repo,
  `feature/Ontology` branch; example PR 1007238 ("Add Entity and Property TM object
  types"). Reference only — the SDK does not depend on it.
- **Tracking:** feature **2150082** (Ontology project, ADO org `powerbi`).

## 9. Before you merge — CLEANUP

`TEMP-migration-notes/` (this file included) is a scratch artifact of the migration.
**Delete the whole directory before opening/merging the final PR:**

```powershell
git rm -r TEMP-migration-notes
```

Anything durable (build/test steps, coding conventions) already lives in
`CONTRIBUTING.md` / `README.md`; migrate anything else worth keeping there first.
