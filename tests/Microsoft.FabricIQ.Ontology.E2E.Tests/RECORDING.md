# Recorded E2E Workflow

This project follows the Azure SDK .NET recorded-test workflow:

- Tests run in `Record` or `Playback` mode.
- A test-proxy process records and replays HTTP traffic.
- Developers typically run a record pass and then a playback pass.

This document focuses on repository-specific commands and defaults. For broader Azure SDK guidance on recorded tests and test-proxy usage, see:

- https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/core/Azure.Core.TestFramework/README.md
- https://github.com/Azure/azure-sdk-tools/tree/main/tools/test-proxy

Reference patterns in Azure SDK for .NET:

- `sdk/core/Azure.Core.TestFramework/src/RecordedTestBase.cs`

## 1) Start test-proxy

First restore local tools from repository root:

```powershell
dotnet tool restore
```

Then start test-proxy in the background from repository root:

```powershell
$proxy = Start-Process dotnet -ArgumentList 'tool run test-proxy start -u --storage-location="<repository-root>" -- --urls "https://localhost:5001"' -WorkingDirectory (Get-Location) -PassThru
$proxy.Id
```

Alternative: let the test fixture auto-start test-proxy by setting `AutoStartTestProxy=true` in runsettings.

If you started test-proxy manually, stop it when done:

```powershell
Stop-Process -Id $proxy.Id
```

Foreground option (separate terminal):

```powershell
dotnet tool run test-proxy start -u --storage-location="<repository-root>" -- --urls "https://localhost:5001"
```

## 2) Run a record pass

Record mode is opt-in and should be used only when you need to regenerate session files.

```powershell
dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --settings tests/Microsoft.FabricIQ.Ontology.E2E.Tests/e2e.record.runsettings --filter FullyQualifiedName~CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd
```

## 3) Run a playback pass

Playback is the default mode for this project. Running the E2E project without `--settings` uses `e2e.playback.runsettings`.

```powershell
dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --filter FullyQualifiedName~CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd
```

Equivalent explicit command:

```powershell
dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --settings tests/Microsoft.FabricIQ.Ontology.E2E.Tests/e2e.playback.runsettings --filter FullyQualifiedName~CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd
```

## Recording location

Session files are written to:

- `tests/Microsoft.FabricIQ.Ontology.E2E.Tests/SessionRecords/<TestClass>/<TestMethod>.json`

This matches Azure SDK non-assets behavior, where session records are stored under `SessionRecords`.
