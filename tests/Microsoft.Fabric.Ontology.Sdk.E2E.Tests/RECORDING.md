# Record and play back E2E tests

The E2E project uses the Azure SDK test proxy. Record mode sends requests to the
configured service and writes session files. Playback mode replays committed
session files without service access.

Committed recordings let the PR gates exercise `v1` item lifecycle behavior
and the separate definition operations without live service access.

For test-proxy concepts and troubleshooting, see:

- [Azure.Core.TestFramework recorded tests](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md)
- [Azure SDK test proxy](https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy)

## Prerequisites

1. Install the .NET SDK version from `global.json`.
2. Run `dotnet tool restore` from the repository root.
3. Obtain access to the definition API.
4. Copy `e2e.record.runsettings` and configure the service and authentication
   values. Do not commit credentials or tenant-specific settings.

The test fixture starts and stops its own test-proxy process.

## Record a test

Use record mode only when you need to create or refresh a session file.
The fixture registers all repository sanitizers with the test proxy before the
first service request. The proxy therefore writes the final commit-ready session
file directly; recording does not require a separate rewrite or cleanup step.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.record.runsettings
```

Configured workspace and data-source values are replaced with stable public
placeholders in request URIs, bodies, headers, and playback variables. Add new
environment-specific settings to `E2ERecordingVariables.SanitizedValues` so new
tests inherit the same zero-friction recording behavior.

## Play back a test

Playback uses the committed session files and does not require service access.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.playback.runsettings
```

## Session files

The test proxy writes recordings under:

`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\SessionRecords\<TestClass>\<TestMethod>.json`
