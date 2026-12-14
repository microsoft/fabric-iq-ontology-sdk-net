# Contributing to Microsoft Fabric IQ Ontology SDK for .NET

Thank you for your interest in contributing to the Fabric IQ Ontology SDK!

## Contributor License Agreement

This project welcomes contributions and suggestions. Most contributions require you to agree to a Contributor License Agreement (CLA) declaring that you have the right to, and actually do, grant us the rights to use your contribution. For details, visit [https://cla.opensource.microsoft.com](https://cla.opensource.microsoft.com).

When you submit a pull request, the `@microsoft-github-policy-service` CLA bot automatically checks whether you have signed a CLA and updates the pull request with a `license/cla` status check (and a comment with instructions if action is needed). Simply follow the instructions provided by the bot. You only need to sign the CLA once across all Microsoft open source repositories.

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- [Visual Studio 2022](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with the C# extension

## Building

From the repository root:

```bash
./build.ps1 -Configuration Release
```

## Running Tests

```bash
./build.ps1 -Configuration Release -SkipPack
```

## E2E Test Workflow

The repository includes an explicit real-service E2E test suite in:

- `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests`

All four recordings are genuine November 9, 2026 Daily captures of public `v1`
operations. Model scenarios use `/model`, compare committed replacements with
independent persisted GETs, and verify read-only response metadata. See
`RECORDING.md` in the E2E project for provenance and coverage limits.

Refresh recordings against a backend that supports the intended contract.
Do not manually adapt recordings to simulate new specification revisions.

Use the runsettings template to configure workspace, endpoint, and authentication
values:

1. Restore local tools from repo root:

```bash
dotnet tool restore
```

The E2E fixture also attempts a best-effort `dotnet tool restore` before starting test-proxy, but this explicit step is recommended for first-time setup.

2. Use record mode with your configured service and disposable test resources:

```bash
dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.record.runsettings
```

See `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/RECORDING.md` for the targeted
record command and test-proxy details.

## Pull Request Validation

Pull requests targeting `main` run automated checks in GitHub Actions:

- **CI (`Build & Test`)**: Runs `./build.ps1 -Configuration Release -RunE2EPlayback -SkipPack` on `ubuntu-latest` to restore public dependencies and local tools, verify formatting and Roslyn analyzers (`--verify-no-changes`), build the solution, run unit tests, and play back the committed E2E recordings.
- **CodeQL**: Builds the SDK library and runs C# CodeQL security analysis.
- **CLA (`license/cla`)**: Verifies Contributor License Agreement coverage through `@microsoft-github-policy-service`.

To also verify NuGet package creation locally, run `./build.ps1 -Configuration Release -RunE2EPlayback` without `-SkipPack` (matching the standalone `.pipelines/pr-validation.yml` pipeline definition).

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
