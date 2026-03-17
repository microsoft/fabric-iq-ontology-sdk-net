# Contributing to Microsoft FabricIQ Ontology SDK for .NET

Thank you for your interest in contributing to the FabricIQ Ontology SDK!

## Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- [Visual Studio 2022](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with the C# extension

## Building

From the repository root:

```bash
dotnet build
```

## Running Tests

```bash
dotnet test
```

## Linting and Code Analysis

```bash
dotnet format Microsoft.FabricIQ.Ontology.sln --verify-no-changes --severity warn
dotnet build Microsoft.FabricIQ.Ontology.sln -c Release
```

The build enforces Roslyn analyzers and C# style rules from the repository `.editorconfig`.

## Project Structure

```
├── src/
│   └── Microsoft.FabricIQ.Ontology/        # Main SDK library
│       └── Models/                          # Ontology model types
├── tests/
│   └── Microsoft.FabricIQ.Ontology.Tests/  # Unit tests
├── samples/                                 # Usage samples
└── Microsoft.FabricIQ.Ontology.sln         # Solution file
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
