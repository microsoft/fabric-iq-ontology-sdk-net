# Expanded definition read

## Sub-features

- Synchronous expanded reads through `OntologyClient.GetOntologyModel`.
- Asynchronous expanded reads through `OntologyClient.GetOntologyModelAsync`.
- Preservation of Fabric-projected metrics and other server-derived fields.

Both client methods must call:

```text
GET /v1/workspaces/{workspaceId}/ontologies/{ontologyId}/__private/definition?expand=true
```

## How to get to it (user POV)

A user creates an `OntologyClient`, supplies a workspace ID and ontology ID, and
calls either GET method. No mutation is required.

## Driving it with <harness>

Run `verify-ontology-sdk.ps1 -Mode Local` for the exact-route transport assertion.

Run `-Mode Drive -Scenario ExpandedRead`. A newly created item is preferred. If
creation is unavailable, pass an explicitly disposable `-ExistingOntologyId`.
This scenario is read-only for an existing item.

`driver.json` must contain a successful GET URI ending in
`__private/definition?expand=true` and `expandedRead: true`.

## Gotchas

- An old ontology may return HTTP 400 because it does not support the current
  definition API.
- A malformed v2 ontology may fail expansion inside the service.
- A successful item lookup does not prove a successful definition read.
