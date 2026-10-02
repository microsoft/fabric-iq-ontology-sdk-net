# Record and play back E2E tests

The E2E project uses the Azure SDK test proxy. Record mode sends requests to the
configured service and writes session files. Playback mode replays committed
session files without service access.

The item-lifecycle recording is a genuine capture of public `v1` item operations.
The three model fixtures are **adapted Daily legacy captures, not evidence that
the public `/model` route works live**. All four scenarios run in playback;
missing recordings fail rather than skip.

## Current fixture provenance

On 2026-10-02, all four scenarios passed live in Daily. Model requests used
`__private/definition?expand=true` because `/model` returned
`404 EndpointOrResourceNotFound`. Each successful model write was followed by a
real Expanded GET. Item creation, polling, reads, deletion, source bindings,
projected metrics, and the projected-metric synonym edit were captured live.
The temporary Lakehouse, KQL table, and ontology items were removed afterward.

The model fixtures have three explicitly authorized contract adaptations:

1. Replace `__private/definition` with `model` and `expand=true` with
   `form=Expanded`. This changes 13 request URIs across the three fixtures.
2. Add the created item's display name as the root `name` in every model response
   and read-modify-write request. Daily omitted it. These 18 added fields encode
   the target contract; they were not observed live.
3. Restore `displayName` and `namespace` on the two metrics in the rich scenario's
   second POST, copied from its preceding Expanded response. Daily returned
   these projections but rejected them on input, so the live test temporarily
   removed them. The target DTO contract ignores them on input. This four-field
   request adaptation is synthetic and does not prove Daily accepts that body.

No request/response entries were added or removed, and no status codes were changed.
Status codes, response payloads other than root `name`, and request payloads
other than the fields listed above are unchanged from the successful captures.
Earlier failed attempts were not used. The item-lifecycle fixture is unchanged
from its sanitized capture. Original sanitized captures and the deterministic
conversion script are retained in the recording session's artifacts.

Source SHA-256 values before adaptation:

| Scenario | Source SHA-256 |
| --- | --- |
| Expanded definition | `10EF1C0BAD4D7278B61E58FD233DF5A056A2F0C5542F811C599C5A2A878C6540` |
| Item lifecycle | `AE2A69704EF8D97D1C81FE68F9652D2A1E00F7721D723AEA1AECF5286BFC3372` |
| Lakehouse and Eventhouse | `85371FD86C5605C435ADB8A139BB2DA9DA6BA88F7BD899C26B1C3585B7578FA0` |
| Semantic model binding | `6C7693F47A8406B4CC58AF7FEFCBF15733338926A79197CA7A94B9404D1DA525` |

Recording session: `cb122747-37bc-4adf-a6ee-5c1397182ec8`.

The SDK and test code use only the public route and target-contract assertions.
Playback compares request bodies; it does not hide these differences with a
bodiless matcher. These fixtures cover client behavior against the expected
contract, not public-route deployment or service acceptance of the adapted
fields. Model writes returned immediate `200` during capture; model-write `202`
completion remains covered by unit tests, not these live captures.

Replace the adapted model fixtures with genuine public-route captures when
that route becomes available. Access to item metadata or legacy endpoints
alone does not establish public model availability. Keep environment-specific
record settings outside the repository.

For test-proxy concepts and troubleshooting, see:

- [Azure.Core.TestFramework recorded tests](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md)
- [Azure SDK test proxy](https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy)

## Prerequisites

1. Install the .NET SDK version from `global.json`.
2. Run `dotnet tool restore` from the repository root.
3. Obtain access to an existing workspace and capacity with Gen2 ontologies,
   the public Ontology model API, and Expanded projection enabled. A tenant
   without Expanded support returns `ExpandNotSupported`; do not switch to
   canonical or private routes to make a recording pass.
4. Copy `e2e.record.runsettings` and configure the service and authentication
   values. Do not commit credentials or tenant-specific settings.

The test fixture starts and stops its own test-proxy process.
Tests create uniquely named ontology items and delete them in `finally` blocks.
Record mode generates fresh names; playback reuses names stored in the capture.
Rich-authoring tests require existing Lakehouse, Eventhouse, and Semantic Model
sources matching the configured tables and columns. They do not provision
capacity, source items, or backend deployments.

## Record a test

Use record mode only when you need to create or refresh a session file.
The fixture registers repository sanitizers before the first service request.
It removes default sanitizers `AZSDK2003`, `AZSDK3423`, and `AZSDK3493` because
they erase operation Locations, partition sources, and model names. Credential
sanitizers remain enabled. New live captures do not require contract adaptation;
the exception above applies only to the current legacy-derived fixtures.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings .\e2e.local.record.runsettings --filter "TestCategory=PublicModel"
```

Use your configured, untracked settings file in place of
`e2e.local.record.runsettings`. To verify the target before testing data-source
bindings, first select `FullyQualifiedName~Expanded_Definition_RoundTrip`.
Then record all three `PublicModel` scenarios. Do not commit a recording from a
failed run.

Review the sanitized sessions before committing. They must contain genuine
public `/v1/workspaces/.../ontologies/.../model?form=Expanded` GETs, a
server-owned root `name` matching the created item's display name, and an
Expanded GET after every successful write. For `202`, the GET follows terminal
`Succeeded`. Rich scenarios must include projected content such as table-backed
metrics. Do not repeat the legacy adaptation for a routine refresh. Replay the new sessions
with the command below and confirm that all four tests pass without skips.

Configured workspace and data-source values are replaced with stable public
placeholders in request URIs, bodies, headers, and playback variables. Add new
environment-specific settings to `E2ERecordingVariables.SanitizedValues` so new
tests inherit the same zero-friction recording behavior.

## Play back a test

Playback uses the committed session files and does not require service access.
All four scenarios must pass without skips. Passing the three adapted model
fixtures is not a substitute for public-route live verification.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.playback.runsettings
```

## Session files

The test proxy writes recordings under:

`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\SessionRecords\<TestClass>\<TestMethod>.json`
