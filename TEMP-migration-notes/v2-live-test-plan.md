# TMSL++ (ontology v2) — Live / E2E Test Plan

> Disposable artifact. Delete `TEMP-migration-notes/` before merge.
> Purpose: how to validate the retargeted SDK against a **real v2-enabled Fabric
> workspace**, and refresh the recorded E2E sessions. This device cannot reach a
> v2 workspace — **run this in a devbox** with network + auth to the target tenant.

## 0. What "v2-enabled" means here

The SDK writes/reads a single `model.bim` part (TOM-native TMSL++ serialization)
through the **Fabric Public API** `createDefinition` / `getDefinition` /
`updateDefinition` (via the generated `Microsoft.Fabric.Api.Ontology` client —
`_fabricClient.GetOntologyDefinition` / `UpdateOntologyDefinition` in
`OntologyClient.cs`).

### The guide that answers this: `mwc-workload-api-testing` skill

`workload-digitaloperations/.github/skills/mwc-workload-api-testing/SKILL.md` is the
hands-on recipe (device-code AAD token -> create Ontology item -> MWC token -> call
the definition API). It documents **two distinct API layers** — and this matters a
lot for us:

| Layer | Auth | TMSL++ definition endpoint |
|-------|------|----------------------------|
| **Fabric Public API** (what our SDK calls) | AAD Bearer | `getDefinition`/`updateDefinition` — standard item-definition **parts** (base64), incl. a `model.bim` part *once TMSL model.bim support ships* |
| **MWC Workload API** (works **today**) | `MwcToken` | `GET/POST/DELETE {mwcBase}/v4/workspaces/{ws}/ontologies/{itemId}/definition` — raw TMSL body, TOM-validated |

**Key discrepancy to resolve — this is the real blocker, not `?format=TMSL`:**
The live, working TMSL++ read/write surface right now is the **MWC v4 workload
endpoint**, which takes a **raw TMSL document body** (`{ compatibilityLevel, model:{
tables, relationships, entities, entityRelationships } }`) — *not* a base64
`model.bim` part through the Public API. Our SDK targets the Public API parts path,
which the design doc flagged as a follow-up ("current V6 path is TMDL"). So before
recording E2E, confirm **which surface is actually live for our target env**:
- If the Public API `getDefinition` already returns a `model.bim` part -> our SDK
  path is correct; capture that part as the golden fixture.
- If only the MWC v4 endpoint works -> either (a) the SDK needs to target v4/MWC
  instead of Public-API parts, or (b) we wait for the Public API parts path to ship.
  Either way, the v4 endpoint still lets us capture a **real** TMSL++ document to
  validate the codec/mapper against.

### Body shape confirmed by the skill (validates our codec)

The skill's POST example confirms the TMSL++ shape our codec models:
`compatibilityLevel` (e.g. `1605`) + `model:{ culture,
defaultPowerBIDataSourceVersion:"powerBI_V3", tables:[{name, columns:[{name,dataType,
sourceColumn}], partitions:[]}] }`, with **`entities` and `entityRelationships`
sitting inside `model`** alongside `tables`/`relationships`. TOM validates the body;
bad properties -> `400 TmslParseError` with the exact JSON path.

### Related tooling in workload-digitaloperations
- `tools/e2e-harness/` (+ `e2e-validation` skill) — PowerShell harness with env
  files + MWC token gen (`lib.ps1`). Note: its `entity-type-crud.ps1` example hits
  the **v3 entityTypes** (v1-era) MWC surface, not the v4 TMSL++ definition — reuse
  its auth/env scaffolding, not its example payloads.
- `mwc-workload-api-testing` skill — the authoritative device-code -> item ->
  MWC-token -> v4 definition recipe (use this for the Phase 0 capture).

## 1. Devbox preconditions

- Clone the `dev/nalehman/ontology-v2-tmslpp-migration` branch (or this worktree).
- .NET 8 SDK.
- Repo-root once: `dotnet tool restore` (restores `azure.sdk.tools.testproxy`
  pinned in `.config/dotnet-tools.json`; the fixture also best-efforts this).
- A **v2-enabled** Fabric workspace GUID (confirm with Vidya/Carlos which
  workspace/capacity has TMSL++ Ontology create enabled).
- Auth to that tenant — pick one (resolved by `E2EConfiguration.BuildCredential`):
  - `BearerToken` (fastest for a one-off; paste a fresh Fabric token), or
  - Service principal: `TenantId` + `ClientId` + `ClientSecret`, or
  - `DefaultAzureCredential` (az login / VS creds) — leave all auth params blank.
- Optional: `LakehouseId`, `ExistingOntologyId` (only if targeting update-only).

## 2. Phase 0 — Preflight: capture the real TMSL++ document (do this FIRST)

**Ready-to-run script:** `TEMP-migration-notes/capture-v4-definition.ps1` automates
all of the below. On the devbox:

```powershell
pwsh ./TEMP-migration-notes/capture-v4-definition.ps1 -Environment EDOG `
    -TenantId <guid> -CapacityId <guid> -WorkspaceId <guid> -Cleanup
# CST/Daily also need -FabricApiOverride (and Daily uses the regional redirect host).
# Reuse an item: -ItemId <guid> -SkipCreate ;  PROD read-only: add -SkipPost.
```

It writes to `golden-samples/`: `real-v4-<env>.json` (golden TMSL++ capture),
`public-getdefinition-<env>.json` (SDK-surface probe), and the posted body / any
`TmslParseError`. Follow `mwc-workload-api-testing/SKILL.md` if you need to run the
steps by hand. Condensed:

1. **AAD token** via device-code flow — **must** use PBI Gateway app
   `ea0616ba-638b-4df5-95b9-636659ae5121` (other apps get 401 from the SSP when
   minting the MWC token). Use the authority/scope row for your env (EDOG/CST/Daily).
2. **Create an Ontology item** via Fabric Public API `POST {fabricApi}/v1/workspaces/{ws}/items`
   `{ type:"Ontology", displayName }` (letters/digits/underscores, <90 chars); poll the LRO.
3. **Mint an MWC token** at `{sspHost}/metadata/v201606/generatemwctokenv2` with
   `{ capacityObjectId, workspaceObjectId, workloadType:"DO", artifacts:[{artifactType:"Ontology", artifactObjectId:itemId}] }`;
   read `Token` + `TargetUriHost`.
4. **POST a TMSL++ body** to
   `https://{TargetUriHost}/webapi/capacities/{cap}/workloads/DO/DigitalOperationsService/automatic/v4/workspaces/{ws}/ontologies/{itemId}/definition`
   (header `Authorization: MwcToken {token}`) — use a small doc with tables +
   entities + a relationship (mirror the E2E `Holidays`/`Holiday` scenario).
5. **GET the same URL** and **save the response verbatim** to
   `TEMP-migration-notes/golden-samples/real-v4-<env>.json`. This is the golden
   fixture for the codec and the source of truth for the mapper.

**Compare the captured doc against `Tmsl/TmslModels.cs` + `OntologyTmslMapper.cs`:**
- `compatibilityLevel`, `model.culture`, `model.defaultPowerBIDataSourceVersion`.
- `columns[].sourceColumn` — the skill's example includes it; confirm our
  `OntologyColumn`/codec round-trips it (currently name/dataType only).
- `entities` / `entityRelationships` **inside `model`** — confirm our decode reads
  them from `model`, and that unmodeled members survive via `[JsonExtensionData]`.
- Whether the server injects/normalizes `lineageTag`, `measures`, `annotations` on
  GET → drives the fidelity assertions.

**Also probe the Public API path** (our SDK's actual surface): call
`GET {fabricApi}/v1/workspaces/{ws}/ontologies/{itemId}/getDefinition` (AAD Bearer)
and see whether it returns a `model.bim` part. Result decides the discrepancy in §0:
SDK path is live vs. must target v4/MWC vs. wait.

**Exit criteria for Phase 0:** (a) real TMSL++ doc captured, (b) codec/mapper shapes
reconciled with it, (c) we know whether the Public API `model.bim` part path is live
for our env (SDK-as-written) or whether the SDK must target the v4/MWC endpoint.

## 3. Phase 1 — Configure the record runsettings

Edit `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings`
(do NOT commit real secrets — see Phase 3 sanitization):

- `WorkspaceId` = real v2-enabled workspace GUID.
- Auth params per Phase 1 choice above.
- Leave `TestMode=Record`, `EnableRestApiLogging=true` (REST diagnostics help debug).
- `IncludeDefinitionOnCreate` — set to whatever the live create path supports; start
  `false` if create-with-definition isn't live yet, then test update separately.

Sanity: `DescribeAuthMode()` prints which credential path was chosen — verify it's
what you intend before a full pass.

## 4. Phase 2 — Record pass (one test at a time)

Record incrementally so a failure is easy to localize. From repo root:

```powershell
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj `
  --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings `
  --filter FullyQualifiedName~ListOntologies_ReturnsWorkspaceItems
```

Record order (cheapest → richest), all 6 tests:

1. `ListOntologies_ReturnsWorkspaceItems` — read-only smoke, proves auth+endpoint.
2. `CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd` — item lifecycle, no payload.
3. `CreateAndDeleteOntology_WorksEndToEnd` — create w/ minimal definition + delete.
4. `GranularUpdates_WorkAcrossMultipleUpdateCalls` — multi-step add/rename/remove
   entity+table; **this is the real fidelity test** (lineageTag preservation across
   get→modify→update).
5. `MultipleUpdates_BetweenGetCalls_WorksEndToEnd` — back-to-back updates w/o refetch.
6. `CreateOntologyWithEntitiesTablesAndRelationship_WorksEndToEnd` — table+columns+
   partition+entity+relationship (formerly `...WithEntityAndRelationshipBindings`).

Each successful record writes
`SessionRecords/OntologyEndToEndTests/<TestMethod>.json`.

## 5. Phase 3 — Fix stale/orphaned recordings

Current `SessionRecords/` (all v1-shaped bodies → invalid for v2 playback):

| File | Status |
|------|--------|
| `ListOntologies_ReturnsWorkspaceItems.json` | overwrite on record |
| `CreateAndDeleteOntology_WorksEndToEnd.json` | overwrite on record |
| `CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd.json` | overwrite on record |
| `GranularUpdates_WorkAcrossMultipleUpdateCalls.json` | overwrite on record |
| `MultipleUpdates_BetweenGetCalls_WorksEndToEnd.json` | overwrite on record |
| `CreateOntologyWithEntityAndRelationshipBindings_WorksEndToEnd.json` | **ORPHANED** — test renamed; `git rm` it |

A record pass overwrites matching-name files; the orphan won't be overwritten
(name no longer maps to a test) → delete it manually.

## 6. Phase 4 — Sanitize before commit

Recordings capture real HTTP. Before committing:

- Confirm the test-proxy sanitizers scrubbed `Authorization`, tokens, and any tenant
  identifiers. Grep the new JSON for `Bearer`, the raw token, tenant/subscription
  GUIDs, and the real `WorkspaceId` (record mode stores it as a session variable —
  ensure it's the sanitized/placeholder value, not leaking anything sensitive).
- Never commit `e2e.record.runsettings` with real secrets — revert the auth params
  (or keep secrets only in a local, git-ignored copy).

## 7. Phase 5 — Playback verification (can run anywhere, incl. this device)

Playback is default (no `--settings` needed):

```powershell
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj
```

All 6 should pass against the fresh recordings with no network. Commit the new
`SessionRecords/*.json` (+ the orphan deletion). This makes E2E part of the normal
offline test run again.

## 8. Phase 6 — Refresh unit-test golden fixture (bonus, high value)

While we have a real v2 `model.bim` from Phase 0:

- Drop it into the codec unit tests as the authoritative golden fixture (replaces the
  synthesized `TEMP-migration-notes/golden-samples/` shape).
- Add/'adjust round-trip assertions so `TmslPlusPlusCodec` decode→encode is
  byte-stable against the *real* server output, and the mapper preserves the exact
  passthrough members the server returns.
- This closes the gap between "unit tests green against our assumed shape" and
  "green against the shape the backend actually emits."

## 9. Open questions to close during the run

- [ ] **Which surface is live for our env?** Public API `getDefinition` returning a
      `model.bim` part (SDK as-written) vs. only the MWC `v4/.../definition` endpoint.
      -> Phase 0 probe. This can force an SDK retarget (Public-API parts -> v4/MWC).
- [ ] Does `columns[].sourceColumn` need to be modeled on `OntologyColumn`/codec? -> Phase 0.
- [ ] Real serialization of `entities`/`entityRelationships` inside `model`, plus
      `measures`, `keyProperties`, `additionalBackingTables`/TimeSeries -> Phase 0 capture.
- [ ] Does the server inject/normalize lineageTags/annotations on GET? -> Phase 2 test #4.
- [ ] Which workspace/capacity + env (EDOG/CST/Daily) is TMSL++-enabled? -> Vidya/Carlos.

## 10. Deliverables checklist

- [ ] Phase 0 preflight notes: real request URIs + real `model.bim` sample captured.
- [ ] `OntologyClient` format-param fix applied *iff* Phase 0 requires it.
- [ ] 6 fresh `SessionRecords/*.json` recorded + sanitized; orphan removed.
- [ ] Playback pass green on this (offline) device.
- [ ] Unit golden fixture refreshed from real output; codec round-trip green.
- [ ] `e2e.record.runsettings` scrubbed of secrets before commit.
