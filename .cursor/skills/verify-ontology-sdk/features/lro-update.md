# Update LRO behavior

## Sub-features

- Immediate HTTP 200 or 201 update completion.
- HTTP 202 polling through the standard `Location`.
- Operation-result retrieval.
- Expanded GET after the update reaches a terminal state.
- GET retries without replaying the definition POST.

## How to get to it (user POV)

A user calls `UpdateOntologyModel` or `UpdateOntologyModelAsync`. Fabric decides
whether the request completes immediately or through an LRO.

## Driving it with <harness>

`verify-ontology-sdk.ps1 -Mode Local` runs:

- `Started_Lro_Does_Not_Read_Result_Or_Expanded_Model_Until_Polled`
- `Accepted_Update_Polls_Only_Standard_Location_To_Final_Model`
- `Expanded_Readback_Uses_Get_Retries_Without_Replaying_Post`

Run `-Mode Drive -Scenario UpdateReadback`. Inspect `driver.json`.

- If the POST status is 202, the live run proves the LRO path.
- If the POST status is 200 or 201, it proves immediate update readback only.

## Gotchas

Never claim live LRO proof when the service chose its immediate path.
Item-creation LRO behavior is a prerequisite and does not prove update LRO
behavior.
