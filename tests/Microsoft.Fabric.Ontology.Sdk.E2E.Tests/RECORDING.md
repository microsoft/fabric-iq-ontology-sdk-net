# Record and play back E2E tests

The E2E project uses the Azure SDK test proxy. Record mode sends requests to the
configured service and writes session files. Playback mode replays committed
session files without service access.

The current preview definition scenario does not have a committed recording.
Playback for that scenario is unavailable until a sanitized recording is added.

For test-proxy concepts and troubleshooting, see:

- [Azure.Core.TestFramework recorded tests](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md)
- [Azure SDK test proxy](https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy)

## Prerequisites

1. Install the .NET SDK version from `global.json`.
2. Run `dotnet tool restore` from the repository root.
3. Obtain access to the preview definition API.
4. Copy `e2e.record.runsettings` and configure the service and authentication
   values. Do not commit credentials or tenant-specific settings.

The test fixture starts and stops its own test-proxy process.

## Record a test

Use record mode only when you need to create or refresh a session file.

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.record.runsettings --filter FullyQualifiedName~Expanded_Definition_RoundTrip
```

## Play back a test

Playback requires a committed session file for the selected test. The current
preview definition scenario has no recording, so its playback command will not
work yet.

## Session files

The test proxy writes recordings under:

`tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\SessionRecords\<TestClass>\<TestMethod>.json`
