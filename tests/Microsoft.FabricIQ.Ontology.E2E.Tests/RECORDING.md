# Recorded E2E Workflow

This project follows the Azure SDK .NET recorded-test workflow used by Digital Twins tests:

- Tests run in `Record`, `Playback`, or `Live` mode.
- A test-proxy process records and replays HTTP traffic.
- Developers typically run a record pass and then a playback pass.

Reference patterns in Azure SDK for .NET:

- `sdk/digitaltwins/Azure.DigitalTwins.Core/tests/E2eTestBase.cs`
- `sdk/digitaltwins/Azure.DigitalTwins.Core/tests/TestSettings.cs`
- `sdk/core/Azure.Core.TestFramework/src/RecordedTestBase.cs`

## 1) Start test-proxy

Run this in a separate terminal from repository root:

```powershell
dotnet tool run test-proxy start -u --storage-location="C:/git/fabric-iq-ontology-sdk-net" -- --urls "https://localhost:5001"
```

## 2) Run a record pass

```powershell
dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --settings tests/Microsoft.FabricIQ.Ontology.E2E.Tests/e2e.record.runsettings --filter FullyQualifiedName~CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd
```

## 3) Run a playback pass

```powershell
dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --settings tests/Microsoft.FabricIQ.Ontology.E2E.Tests/e2e.playback.runsettings --filter FullyQualifiedName~CreateAndDeleteOntology_WithoutDefinition_WorksEndToEnd
```

## Recording location

Session files are written to:

- `tests/Microsoft.FabricIQ.Ontology.E2E.Tests/SessionRecords/<TestClass>/<TestMethod>.json`

This matches Azure SDK non-assets behavior, where session records are stored under `SessionRecords`.
