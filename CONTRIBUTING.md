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
