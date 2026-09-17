# Item lifecycle prerequisite

## Sub-features

- Azure CLI token acquisition for the Fabric resource.
- Daily endpoint and workspace access checks.
- Stale disposable-item discovery.
- Create LRO polling and exact-ID deletion.

## How to get to it (user POV)

A user selects a Daily workspace where Ontology items can be created. The
verification run creates a disposable Ontology through the public Items API and
deletes the exact returned item ID.

## Driving it with <harness>

```powershell
pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
  -Mode Doctor `
  -WorkspaceId <workspace-guid>
```

The doctor lists ontology items whose names start with `definition_sdk_` or
`verify_ontology_sdk_`, then creates and deletes one run-unique item unless
`-SkipLifecyclePreflight` is supplied.

If creation is blocked, add `-ProbeExistingDefinitions` with
`-SkipLifecyclePreflight`. The probe performs read-only expanded GETs and records
which existing items can reach the current definition API.

The proof requires a Fabric token, HTTP 200 from the workspace checks, a terminal
create success with an item ID, and verified deletion of that exact ID.

## Gotchas

- This prerequisite does not prove an SDK definition feature.
- On 2026-09-17, workspace `58818e1a-2c55-431b-88b1-c2e072a73a4e` failed create
  with HTTP 400
  `UnsupportedCapacitySKU`.
- On the same date, workspace `f85a4ad0-e686-452d-b0b5-a20cb115dd81` entered
  the create LRO and failed after about five minutes with `An error occurred
  while processing the operation`. No matching disposable item remained.
- Do not describe either outcome as a definition SDK failure. Both stopped
  before a definition call.
- The doctor reports stale items but never deletes them.
