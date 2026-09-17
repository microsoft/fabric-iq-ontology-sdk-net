---
name: verify-ontology-sdk
description: Verify Microsoft Fabric Ontology SDK definition reads and updates with local transport tests and safe Daily API drives. Use for expanded GETs, expanded update readback, update LROs, item lifecycle, and measure or enrichment round-trips.
---

# Verify the Ontology SDK

Use this skill for changes to the .NET ontology definition SDK. Start with the
doctor. Do not treat a green local test as live proof.

## Repository interview

The SDK's user path is `OntologyClient` against the Fabric public definition
route:

```text
GET  /v1/workspaces/{workspaceId}/ontologies/{ontologyId}/__private/definition?expand=true
POST /v1/workspaces/{workspaceId}/ontologies/{ontologyId}/__private/definition
```

The existing real-service fixture is
`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\PublicDefinitionEndToEndTests.cs`.
It uses Azure SDK test-proxy recordings. Normal project runs use playback, while
record mode is explicit.

For Daily:

- Endpoint: `https://dailyapi.fabric.microsoft.com`
- Token resource: `https://api.fabric.microsoft.com`
- Use AzureCloud credentials. Do not use PPE or EDOG DevMode for SDK-only smoke
  tests.

The helper writes evidence below `artifacts\verify-ontology-sdk\`, which the
repository already ignores.

## Workflow

1. Read `features\README.md`, then the relevant files in `features\`.
2. Run the doctor against the selected workspace:

   ```powershell
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
     -Mode Doctor `
     -WorkspaceId <workspace-guid>
   ```

3. Fix authentication, endpoint, workspace, stale-item, or lifecycle failures
   before a live drive.
   When create is blocked, identify a read-only fallback without guessing:

   ```powershell
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
     -Mode Doctor `
     -WorkspaceId <workspace-guid> `
     -SkipLifecyclePreflight `
     -ProbeExistingDefinitions
   ```
4. Run the smallest feature scenario:

   ```powershell
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
     -Mode Drive `
     -WorkspaceId <workspace-guid> `
     -Scenario UpdateReadback
   ```

5. If item creation is unavailable, use an existing disposable ontology:

   ```powershell
   # Read-only. This proves the expanded SDK GET without mutating the item.
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
     -Mode Drive `
     -WorkspaceId <workspace-guid> `
     -ExistingOntologyId <ontology-guid> `
     -Scenario ExpandedRead

   # Mutating. Requires explicit opt-in. The driver snapshots and restores the
   # complete expanded definition in finally. The service may canonicalize its
   # stored form before the restore readback.
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
     -Mode Drive `
     -WorkspaceId <workspace-guid> `
     -ExistingOntologyId <ontology-guid> `
     -AllowExistingMutation `
     -Scenario UpdateReadback
   ```

6. When live setup is blocked, run the mapped local transport proof:

   ```powershell
   pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 -Mode Local
   ```

7. Report the evidence directory and distinguish:
   - `live-proved`
   - `local-proved`
   - `blocked-before-definition`
   - `failed-at-definition`

## Safety rules

- Never write bearer tokens to disk, command arguments, console output, or
  evidence. The PowerShell helper passes the token to its child through one
  process environment variable and clears it in `finally`.
- Delete only an item ID created by the current run. The helper also searches for
  an exact, run-unique display name if a create LRO fails after allocating an
  item.
- Never delete stale items automatically. The doctor reports them for review.
- Never mutate an existing ontology unless `-AllowExistingMutation` is present.
  Snapshot the full definition first and restore it in `finally`.
- Preserve evidence after cleanup.
- Do not kill processes by name. The helper starts no background service.
- Do not record a live E2E session unless the task explicitly asks for a new
  recording. Record mode writes under the test project.

## Evidence standard

Each run gets a UTC-stamped directory with:

- `summary.json`: doctor and lifecycle results, with no authorization data.
- `driver.json`: SDK request URI, response status, assertions, and restoration
  result for a drive.
- `driver.log` or `local-test.log`: sanitized command output.

A live feature is proved only when `driver.json` records the expected SDK request
and the service returns a successful definition response. Item creation alone is
only a prerequisite.
