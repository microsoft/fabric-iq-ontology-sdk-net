# Record and play back E2E tests

The E2E project uses the Azure SDK test proxy. Record mode sends requests to the
configured service and writes session files. Playback mode replays committed
session files without service access.

The item-lifecycle recording is a genuine capture of public `v1` item operations.
The three model fixtures are **synthetic public-contract fixtures derived from
Daily legacy captures, not evidence that the public `/model` route works live**.
All four scenarios run in playback;
missing recordings fail rather than skip.

The model fixtures predate the latest response contract. They omit read-only
`namespace` and `displayName` fields now required on entity types, entity
relationships, rules, and metrics. Keep the recordings unchanged until the
matching backend implementation is available for genuine public-route captures.
Do not manually adapt them to simulate later specification revisions.

## Current fixture provenance

On 2026-10-02, all four scenarios passed live in Daily. Model requests used
`__private/definition?expand=true` because `/model` returned
`404 EndpointOrResourceNotFound`. Each successful model write was followed by a
real Expanded GET. Item creation, polling, reads, deletion, source bindings,
projected metrics, and the projected-metric synonym edit were captured live.
The temporary Lakehouse, KQL table, and ontology items were removed afterward.

The October 2 adaptation changed private routes to `/model?form=Expanded`, added
the item display name as root `name`, and restored derived metric name fields in
one request. Those fixtures are preserved in commit `bac0d67`.

The October 26 refresh started from that commit and made these further changes
to match the contract at that time:

1. Remove root `compatibilityLevel` from model requests and responses.
2. Replace metric `backingMeasure` with its measure name in `name`. Remove metric
   `namespace` and `displayName`, and remove empty definition collections from
   enrichment metrics.
3. Replace each immediate model POST's response body with its following Expanded
   GET body, then remove that GET entry. This consolidates five POST/GET pairs
   across the three model fixtures. It models the new committed-result contract;
   it does not prove the captured backend returned an Expanded write result or
   that the historical GET observed the exact committed version.
4. Remove stale content-length headers from the adapted model POST entries.
5. Replace resource-link item `type: Direct` with the common item-reference
   discriminator `referenceType: ById`.
6. Add the required `type: singleColumn` discriminator to single-column table
   relationships.

No status codes change. The item-lifecycle fixture remains unchanged from its
sanitized capture. Original captures are retained in the recording session's
artifacts. The deterministic October 26 conversion and comparison script is
`refresh-contract-fixtures.py` in alignment session
`4309be06-ec51-45a2-845b-ba61f741666f`.

Source SHA-256 values before adaptation:

| Scenario | Source SHA-256 |
| --- | --- |
| Expanded definition | `10EF1C0BAD4D7278B61E58FD233DF5A056A2F0C5542F811C599C5A2A878C6540` |
| Item lifecycle | `AE2A69704EF8D97D1C81FE68F9652D2A1E00F7721D723AEA1AECF5286BFC3372` |
| Lakehouse and Eventhouse | `85371FD86C5605C435ADB8A139BB2DA9DA6BA88F7BD899C26B1C3585B7578FA0` |
| Semantic model binding | `6C7693F47A8406B4CC58AF7FEFCBF15733338926A79197CA7A94B9404D1DA525` |

Recording session: `cb122747-37bc-4adf-a6ee-5c1397182ec8`.

The SDK and test code use only the public route.
Playback compares request bodies; it does not hide these differences with a
bodiless matcher. These fixtures cover client behavior against the earlier
contract, not conformance to the latest specification, public-route deployment,
or service acceptance of the adapted fields. Model writes returned immediate
`200` during capture. Model-write `202` completion remains covered by unit tests,
not these live captures.

Replace the adapted model fixtures with genuine public-route captures when
the matching backend becomes available. Live verification is deferred until
then. Access to item metadata or legacy endpoints alone does not establish public
model availability. Keep environment-specific record settings outside the
repository.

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

Wait for the matching public model backend before creating or refreshing model
recordings. Use record mode only against that backend.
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
All four scenarios must pass without skips. Passing the three adapted model
fixtures is not a substitute for public-route live verification.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.playback.runsettings
```

## Session files

The test proxy writes recordings under:

`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\SessionRecords\<TestClass>\<TestMethod>.json`
