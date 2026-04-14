# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET provides a developer-friendly client library for managing ontologies in Microsoft Fabric. It wraps the Fabric Ontology item APIs and the Item Definition API, enabling list/create/delete plus in-memory editing of ontology structure with a simple `UpdateOntology()` persistence model.

## Overview

This SDK is a **control-plane** library for managing ontologies:

- **Entity Types** — define the types of entities in your ontology
- **Relationship Types** — define relationships between entity types
- **Bindings** — configure data source bindings for entity types

The SDK provides strongly-typed C# objects that you can discover, create, mutate directly, and persist back to the service with a single call.

## Getting Started

### Prerequisites

- [.NET 6.0](https://dotnet.microsoft.com/download) or later (for running applications)
- A [Microsoft Fabric](https://www.microsoft.com/microsoft-fabric) workspace with an ontology item
- An Azure identity with appropriate permissions

### Install the Package

```
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
```

Or via the Package Manager Console:

```
Install-Package Microsoft.Fabric.Ontology.Sdk -Pre
```

### E2E Tests

Real-service E2E test suite project:

- `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests`

Repository build/test entrypoint:

- `./build.ps1` (used by CI)

Recorded playback prerequisites:

1. Recommended first-time setup: restore local tools from repo root: `dotnet tool restore`
2. Follow `tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/RECORDING.md` for record/playback workflow

Note: the E2E fixture also attempts a best-effort `dotnet tool restore` before starting test-proxy, but running the command above once keeps setup deterministic.

Default workflow (playback):

1. Run E2E tests (project defaults to `e2e.playback.runsettings`):

```powershell
dotnet test .\tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --filter "Category=E2E"
```

Record workflow (opt-in, for regenerating session files):

```powershell
dotnet test .\tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --filter "Category=E2E" --settings .\tests\Microsoft.Fabric.Ontology.Sdk.E2E.Tests\e2e.record.runsettings
```

Single-command CI-equivalent run (unit + E2E playback):

```powershell
./build.ps1 -Configuration Release -RunE2EPlayback -SkipPack
```

### Usage Example

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

// Create the client
var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

// Replace with your Fabric workspace ID
string workspaceId = "<your-workspace-id>";

// List existing ontologies (lightweight references)
var ontologies = await client.ListOntologiesAsync(workspaceId);

// Create a new ontology
var created = await client.CreateOntologyAsync(workspaceId, "Ontology_1");

// Load the full ontology model
Response<Ontology> ontologyResponse = await client.GetOntologyAsync(workspaceId, created.Value.Id!);
Ontology ontology = ontologyResponse.Value;

// Modify entity types
ontology.AddEntityType(new EntityType
{
    Name = "Pump",
    Description = "A mechanical pump device"
});

// Persist changes (full definition update)
await client.UpdateOntologyAsync(workspaceId, ontology);

// Delete when no longer needed
await client.DeleteOntologyAsync(workspaceId, created.Value.Id!);
```

## Key Design Principles

- **Flat ontology API** — `ListOntologies()`, `CreateOntology()`, `DeleteOntology()`, `GetOntology()`, and `UpdateOntology()`
- **Mutable in-memory model** — load, edit, and save full ontology definitions using normal C# object mutation
- **Upsert semantics** — `UpdateOntology()` replaces the entire ontology definition; it is idempotent when no changes are made
- **Backend-first validation** — the SDK relies on service-side validation rather than duplicating rules client-side
- **Azure SDK conventions** — follows [Azure SDK for .NET design guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html) for authentication, error handling, and mocking support
- **Mockable** — all service methods and properties are `virtual`; a `OntologyModelFactory` is provided for test scenarios

## Authentication

The SDK accepts any `Azure.Core.TokenCredential`, including:

- `DefaultAzureCredential` (recommended for development)
- `ClientSecretCredential` / `ClientCertificateCredential` (for service-to-service)
- `ManagedIdentityCredential` (for Azure-hosted workloads)

## Error Handling

Service errors are surfaced as `Azure.RequestFailedException` with the HTTP status code and error details from the Fabric API.

## Documentation

- [**API Reference & Samples**](https://microsoft.github.io/fabric-iq-ontology-sdk-net/) — generated documentation site (built from XML doc comments and the `samples/` directory)
- [Microsoft Fabric REST API documentation](https://learn.microsoft.com/en-us/rest/api/fabric)
- [Azure SDK for .NET guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for build instructions, coding guidelines, and how to submit changes.

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE) for details.
