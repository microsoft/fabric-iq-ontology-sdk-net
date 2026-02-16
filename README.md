# Microsoft FabricIQ Ontology SDK for .NET

The Microsoft FabricIQ Ontology SDK for .NET provides a developer-friendly client library for managing ontology definitions in Microsoft Fabric. It wraps the Fabric Item Definition API, enabling fine-grained, in-memory editing of ontology structures with a simple `UpdateOntology()` persistence model.

## Overview

This SDK is a **control-plane** library for managing ontology definitions:

- **Entity Types** — define the types of entities in your ontology
- **Relationship Types** — define relationships between entity types
- **Bindings** — configure data source bindings for entity types

The SDK provides strongly-typed C# objects that you can load, mutate directly, and persist back to the service with a single call.

## Getting Started

### Prerequisites

- [.NET 6.0](https://dotnet.microsoft.com/download) or later (for running applications)
- A [Microsoft Fabric](https://www.microsoft.com/microsoft-fabric) workspace with an ontology item
- An Azure identity with appropriate permissions

### Install the Package

```
dotnet add package Microsoft.FabricIQ.Ontology --prerelease
```

Or via the Package Manager Console:

```
Install-Package Microsoft.FabricIQ.Ontology -Pre
```

### Usage Example

```csharp
using Azure.Identity;
using Microsoft.FabricIQ.Ontology;

// Create the client
var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

// Load an ontology definition
var ontology = await client.GetOntologyAsync(workspaceId, itemId);

// Modify entity types
ontology.AddEntityType(new EntityType
{
    DisplayName = "Pump",
    Description = "A mechanical pump device"
});

// Persist changes
await client.UpdateOntologyAsync(workspaceId, itemId, ontology);
```

## Key Design Principles

- **Mutable in-memory model** — load, edit, and save ontology definitions using normal C# object mutation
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

- [Microsoft Fabric REST API documentation](https://learn.microsoft.com/en-us/rest/api/fabric)
- [Azure SDK for .NET guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for build instructions, coding guidelines, and how to submit changes.

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE) for details.
