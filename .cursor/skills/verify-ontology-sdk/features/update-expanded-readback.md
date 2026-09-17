# Update with expanded readback

## Sub-features

- Complete edited-definition POST.
- Immediate and LRO completion paths.
- Fresh expanded GET before exposing `Operation<OntologyModel>.Value`.
- Caller-model identity separation.
- Existing-item snapshot and restoration.

The client posts the complete edited definition. The service may minimize or
canonicalize how it stores that document. The operation returns a fresh expanded
GET, not the posted object and not a claim about the service's stored shape.

## How to get to it (user POV)

A user reads an ontology, edits the returned model, and calls
`UpdateOntologyModel` or `UpdateOntologyModelAsync` with `WaitUntil.Completed`.

## Driving it with <harness>

`verify-ontology-sdk.ps1 -Mode Local` runs the immediate-update and retry
coverage in `OntologyModelClientTests`.

```powershell
pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
  -Mode Drive `
  -WorkspaceId <workspace-guid> `
  -Scenario UpdateReadback
```

The driver writes a unique description, waits for completion, checks
`operation.Value`, and performs one final GET.

Mutation requires `-AllowExistingMutation`. The driver snapshots the complete
expanded model and restores it in `finally`. A failed restore makes the run fail.

Require one definition POST, a later GET with `expand=true`, the marker in both
the operation value and final GET, and successful cleanup or restoration.

## Gotchas

- Do not call the posted document the stored definition. Fabric controls the
  canonical stored representation.
- `WaitUntil.Started` may still complete immediately when Fabric returns 200 or
  201.
- Never mutate an existing item without explicit opt-in and restoration.
