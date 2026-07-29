# Contributing to Microsoft Fabric IQ Ontology SDK for .NET

Thank you for your interest in contributing to the Fabric IQ Ontology SDK!

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- [Visual Studio 2022](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with the C# extension

## Building

From the repository root:

```bash
./build.ps1 -Configuration Release
```

## The TMDL++/TMSL++ parsing engine (private feed)

The SDK parses ontology definitions in **TMDL++** and **TMSL++** using a TMSL++-aware build of
the Analysis Services ObjectModels engine
(`Microsoft.BI.AnalysisServices.ObjectModels.Public.retail.amd64`, an `-Ontology` version). It is
referenced with `PrivateAssets="all"` and bundled into the published SDK NuGet as a *runtime-only*
asset (under `build/tom/`), so:

- The engine is an internal implementation detail behind the codec seam
  (`src/Microsoft.Fabric.Ontology.Sdk/Parsing/`). It is **not** part of the SDK's public API and
  **not** a compile-time reference or NuGet dependency for consumers — customer code cannot bind to
  `Microsoft.AnalysisServices.*`.
- The published package is self-contained: consumers restore it from nuget.org and do **not** need
  the private feed.

### Insider contributors (Microsoft)

You have access to the `Ontology_PublicPackages` feed declared in `nuget.config`. A normal
`dotnet restore` (with `NuGetAuthenticate` / an authenticated feed) pulls the `-Ontology` engine
package and everything builds, including full TMDL++/TMSL++ parsing.

### Non-insider contributors (chicken-and-egg)

The `-Ontology` engine feed is private, so external contributors cannot restore it directly. You
have two options:

1. **Build against the engine binaries shipped in our published SDK NuGet (recommended for full
   parsing).** Download `Microsoft.Fabric.Ontology.Sdk` from nuget.org, extract it (a `.nupkg` is a
   zip), and copy the DLLs from `build/tom/` into a local folder. Add a local package source or a
   `<Reference>` to those binaries so restore no longer needs the private feed. This gives you a
   toolchain that can actually parse TMDL++/TMSL++.
2. **Point at the public Analysis Services engine.** Replace the engine reference with the public
   `Microsoft.AnalysisServices.NetCore.retail.amd64` package from nuget.org. The SDK will build and
   the non-parsing code paths work, but the public engine lacks the ontology bindings, so
   TMDL++/TMSL++ parsing (and the parser tests) will not succeed. Use this only for changes that
   don't touch the parsing path.

If your change touches `src/Microsoft.Fabric.Ontology.Sdk/Parsing/`, prefer option 1 (or ask a
maintainer to validate) so the parser tests can run.

### Building the parser locally

The parser and its tests are gated behind the `OntologyEngineAvailable` MSBuild property, which
defaults to **off** so the SDK builds without the private engine feed. To compile and test the
parser (insiders / option-1 contributors), turn it on:

```bash
./build.ps1 -Configuration Release -OntologyEngine
```

or pass `-p:OntologyEngineAvailable=true` to a raw `dotnet build`/`dotnet test`. With the flag
off, `Parsing/**`, the engine package reference, its runtime bundling, and the parser tests are
all excluded.

## CI and validation

There are two PR gates, split along the same private-feed boundary as contribution:

- **GitHub Actions (`.github/workflows/ci.yml`)** — runs on public runners with no private-feed
  access, so it builds/tests with `OntologyEngineAvailable=false` (parser excluded). Every PR,
  including forks and external contributors, can pass it. This is the gate that validates the
  non-parser SDK.
- **Azure DevOps PR-validation (`.pipelines/pr-validation.yml`)** — an Azure Pipelines pipeline
  (attached to the GitHub repo via the Azure Pipelines GitHub App) that runs on Azure DevOps
  agents with feed access and builds/tests with `-OntologyEngine` (parser included). It posts a
  status check that is marked **required** via branch protection, so parser changes are gated by
  a build against the real engine. Fork PRs don't receive the private-feed credentials, so this
  check only runs for non-fork branches.

One-time admin setup for the Azure DevOps gate:

1. Install the **Azure Pipelines GitHub App** on `microsoft/fabric-iq-ontology-sdk-net`.
2. In the `powerbi/Ontology` project, create a pipeline pointing at `.pipelines/pr-validation.yml`
   (it extends `.pipelines/templates/pr-validation.yml` in the build repo). Set the `pool`
   parameter to a pool available in the project.
3. Add the resulting check to the `main` branch protection rule as a **required** status check.


## Running Tests

```bash
./build.ps1 -Configuration Release -SkipPack
```

To include recorded E2E playback tests in the same command:

```bash
./build.ps1 -Configuration Release -RunE2EPlayback -SkipPack
```

## E2E Test Workflow

The repository includes a real-service E2E test suite in:

- `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests`

Use the runsettings template to configure workspace, endpoint, and auth values:

1. Restore local tools from repo root:

```bash
dotnet tool restore
```

The E2E fixture also attempts a best-effort `dotnet tool restore` before starting test-proxy, but this explicit step is recommended for first-time setup.

2. Run playback E2E tests (default project behavior):

```bash
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj
```

3. Record mode is opt-in when you need to regenerate session recordings:

```bash
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings
```

See `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/RECORDING.md` for targeted record/playback commands and test-proxy details.

### Versioning During Iteration

This repository currently uses manual package versioning in `src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj` (`PackageVersion`).

- Bump `PackageVersion` when you want consumers to pick up a new local package deterministically.
- If reusing the same version for local testing, clear NuGet global packages cache:

```powershell
dotnet nuget locals global-packages --clear
```

## Linting and Code Analysis

```bash
dotnet format Microsoft.Fabric.Ontology.Sdk.sln --verify-no-changes --severity warn
dotnet build Microsoft.Fabric.Ontology.Sdk.sln -c Release
```

The build enforces Roslyn analyzers and C# style rules from the repository `.editorconfig`.

## Project Structure

```
├── src/
│   └── Microsoft.Fabric.Ontology.Sdk/        # Main SDK library
│       └── Models/                          # Ontology model types
├── tests/
│   └── Microsoft.Fabric.Ontology.Sdk.Tests/  # Unit tests
│   └── Microsoft.Fabric.Ontology.Sdk.E2E.Tests/ # Real-service E2E tests
├── samples/                                 # Usage samples
└── Microsoft.Fabric.Ontology.Sdk.sln         # Solution file
```

## Coding Guidelines

This project follows:

- [.NET Framework Design Guidelines](https://aka.ms/fxdg3)
- [Azure SDK for .NET Design Guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html)
- [Common C# code conventions (Microsoft)](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions)
- [.NET code analysis overview (Microsoft)](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview)
- The `.editorconfig` in the repository root enforces coding style

### Key Conventions

- **Naming**: PascalCase for public members, `_camelCase` for private fields
- **Async**: Implement async methods as the primary code path (using `ConfigureAwait(false)` on internal awaits) and provide synchronous variants that call underlying synchronous APIs when available, rather than blocking on async methods.
- **Mocking**: All service methods and properties must be `virtual`; provide protected parameterless constructors
- **Validation**: Do not validate service parameters client-side; validate only client parameters (e.g., null checks)
- **Errors**: Surface service errors as `RequestFailedException`; do not introduce new exception types without justification
- **Nullability**: Nullable reference types are enabled project-wide

## Submitting Changes

1. Create a feature branch from `main`
2. Make your changes with clear, descriptive commits
3. Ensure `dotnet build` and `dotnet test` pass
4. Submit a pull request with a description of the changes

## Code of Conduct

This project follows the [Microsoft Open Source Code of Conduct](https://opensource.microsoft.com/codeofconduct/).
