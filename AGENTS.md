# Agent guide — Microsoft.Fabric.Ontology.Sdk

<!-- ===================== ACTIVE MIGRATION BANNER (remove at merge) ===================== -->
> ⚠ **This branch (`dev/nalehman/ontology-v2-tmslpp-migration`) is mid-migration to
> the TMSL++ / ontology-v2 schema.** Before doing anything, read
> **`TEMP-migration-notes/HANDOFF.md`** — it is the map (current state, architecture,
> the open live-validation task, gotchas, and references). Delete
> `TEMP-migration-notes/` (and this banner) before merging.
<!-- =================================================================================== -->

## Build & test

Full details in `CONTRIBUTING.md`. Quick reference:

```powershell
./build.ps1 -Configuration Release                                             # build
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.Tests/Microsoft.Fabric.Ontology.Sdk.Tests.csproj  # unit tests
dotnet build Microsoft.Fabric.Ontology.Sdk.sln -c Release                      # CI-equivalent (TreatWarningsAsErrors)
dotnet format Microsoft.Fabric.Ontology.Sdk.sln --verify-no-changes --severity warn  # lint
```

E2E playback/record: see `CONTRIBUTING.md` and
`tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/RECORDING.md`.

## Conventions

- SDK targets **netstandard2.0**; tests run on **net8.0 / NUnit 4**.
- `TreatWarningsAsErrors=true` with `latest-recommended` analyzers — the build fails
  on warnings. Public members need XML docs; keep internal types internal.
- Follow Azure SDK for .NET design guidelines; all public service members are
  `virtual` for mockability.
- Every commit ends with:
  `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`.
