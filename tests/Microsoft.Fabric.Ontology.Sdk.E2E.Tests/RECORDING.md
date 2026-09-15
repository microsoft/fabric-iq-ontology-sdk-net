# Recorded E2E Workflow

This project follows the Azure SDK .NET recorded-test workflow:

- Tests run in `Record` or `Playback` mode.
- The E2E fixture starts a dedicated local test-proxy process for each test run.
- Developers typically run a record pass and then a playback pass.

This document focuses on repository-specific commands and defaults. For broader Azure SDK guidance on recorded tests and test-proxy usage, see:

- https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md
- https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy

Reference patterns in Azure SDK for .NET:

- `sdk/core/Azure.Core.TestFramework/src/RecordedTestBase.cs`

The recordings for the removed `OntologyEndToEndTests` fixture were deleted.
The current `PublicDefinitionEndToEndTests` fixture is explicit and does not
yet have a recording. [Work item 2293484](https://dev.azure.com/powerbi/MWC/_workitems/edit/2293484)
tracks the replacement scenarios and recordings. Until that work is complete,
normal solution test runs compile this project but do not execute a recorded
E2E scenario.

## 1) Run a record pass

Record mode is opt-in and should be used only when you need to regenerate session files.

```powershell
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings --filter FullyQualifiedName~Canonical_And_Expanded_Definition_RoundTrip
```

## 2) Run a playback pass

Playback is the default mode for this project. Running the E2E project without `--settings` uses `e2e.playback.runsettings`.

```powershell
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --filter FullyQualifiedName~Canonical_And_Expanded_Definition_RoundTrip
```

Equivalent explicit command:

```powershell
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.playback.runsettings --filter FullyQualifiedName~Canonical_And_Expanded_Definition_RoundTrip
```

## Proxy lifecycle

- The fixture attempts a best-effort `dotnet tool restore` and starts test-proxy automatically.
- The fixture stops only the proxy process it started.
- No manual proxy start/stop commands are required for standard record/playback runs.

For first-time setup, run `dotnet tool restore` from the repo root once before running tests.

## Recording location

Session files are written to:

- `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/SessionRecords/<TestClass>/<TestMethod>.json`

This matches Azure SDK non-assets behavior, where session records are stored under `SessionRecords`.
