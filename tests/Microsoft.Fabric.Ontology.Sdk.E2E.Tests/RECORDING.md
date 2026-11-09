# Record and play back E2E tests

The E2E project uses the Azure SDK test proxy. Record mode sends requests to the
configured service and writes session files. Playback mode replays committed
session files without service access.

All four recordings are genuine November 9, 2026 Daily captures. Model calls
use the public `/model` route. The test proxy sanitizes credentials and configured
environment values without changing response contracts. All four scenarios run
in playback; missing recordings fail rather than skip.

## Current fixture provenance

The captures exercised SDK commit
`f87d4795803e6bb477418d6147d42f5526b47a72`, built locally as
`1.0.0-beta.6`, against `https://dailyapi.fabric.microsoft.com`.
Request-correlated workload telemetry confirmed DigitalOperations
`2026.11.5.5-alt`. No private route or response adaptation was used.

The three model scenarios each contain two successful replacements and an
independent Expanded GET after each replacement. Assertions compare the complete
committed result with the persisted document. Rich scenarios verify read-only
`namespace` and `displayName` fields on entity types, entity relationships, rules,
and metrics. Those fields are absent from replacement requests.

The Lakehouse/Eventhouse scenario includes source bindings, a single-column
relationship, explicit and projected metrics, and a projected-metric synonym
edit. The Semantic Model scenario includes a `ById` resource reference and a
second edit from the committed result. All scenarios verify that their deleted
ontology returns 404.

Recording used a disposable workspace and run-owned Lakehouse/Eventhouse
fixtures. The existing Semantic Model source was read-only. The temporary source
items and workspace were deleted after validation; the existing capacity was
retained.

The publication audit found that the original sanitizers missed
`relatedResource.resourceId` in operation-status responses. Each capture's one
remaining item ID was replaced with the same stable placeholder used for item
IDs elsewhere. The sanitizer now covers that field for future recordings.
Comparison with the retained original captures confirmed that these four scalar
replacements were the only additional content changes. Status codes, response
structure, and model content are unchanged.

These captures replace the synthetic model fixtures in commit `f87d479`, which
were adaptations of October 2 legacy-route traffic. That historical traffic
did not establish public-route availability.

Playback compares request bodies rather than using a bodiless matcher. All model
writes returned immediate `200`; model-write `202` completion and cancellation
remain unit-only coverage. Separate live negative probes found `400 UnknownError`
without the documented validation details. These successful recordings do not
establish conformance of the error contract. No disabled-flight behavior was
tested. Concurrent-writer isolation and source-query execution were not tested.
Keep environment-specific settings and diagnostic evidence outside the repository.

For test-proxy concepts and troubleshooting, see:

- [Azure.Core.TestFramework recorded tests](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md)
- [Azure SDK test proxy](https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy)

## Prerequisites

1. Install the .NET SDK version from `global.json`.
2. Run `dotnet tool restore` from the repository root.
3. Obtain access to an existing workspace and capacity with Gen2 ontologies,
   the public Ontology model API, and Expanded projection enabled. A tenant
   without Expanded support returns `ExpandNotSupported`; do not switch to
   Minimized or private routes to make a recording pass.
4. Copy `e2e.record.runsettings` and configure the service and authentication
   values. Do not commit credentials or tenant-specific settings.

The test fixture starts and stops its own test-proxy process.
Tests create uniquely named ontology items and delete them in `finally` blocks.
Record mode generates fresh names; playback reuses names stored in the capture.
Rich-authoring tests require existing Lakehouse, Eventhouse, and Semantic Model
sources matching the configured tables and columns. They do not provision
capacity, source items, or backend deployments.

## Record a test

Use record mode only against a backend that supports the current public model
contract.
The fixture registers repository sanitizers before the first service request.
It removes default sanitizers `AZSDK2003`, `AZSDK3423`, and `AZSDK3493` because
they erase operation Locations, partition sources, and model names. Credential
sanitizers remain enabled. Live captures must not be adapted to a different
contract.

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
server-owned root `name` matching the created item's display name, and the
committed Expanded document in each successful write response. For `202`,
retrieve the result from the terminal status response's `Location`. Do not use
a later model GET as the write result. Model documents must omit
`compatibilityLevel` and use name-bound metrics. GET and Replace responses must
include read-only `namespace` and `displayName` on entity types, entity
relationships, rules, and every metric kind. Preserve those response fields in
the recordings. The SDK omits them from replacement requests.
Rich scenarios must include projected content such as table-backed metrics.
Do not edit recorded responses to make them match the expected contract. Replay
the new sessions with the command below and confirm that all four tests pass
without skips.

Configured workspace and data-source values are replaced with stable public
placeholders in request URIs, bodies, headers, and playback variables. Add new
environment-specific settings to `E2ERecordingVariables.SanitizedValues` so new
tests inherit the same zero-friction recording behavior.

## Play back a test

Playback uses the committed session files and does not require service access.
All four scenarios must pass without skips. Playback validates the captured
contract; it does not prove the current availability of a live environment.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.playback.runsettings
```

## Session files

The test proxy writes recordings under:

`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\SessionRecords\<TestClass>\<TestMethod>.json`
