# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET is a client library for managing ontologies in Microsoft Fabric. It wraps the Fabric Ontology item APIs and the Item Definition API, enabling list/create/delete plus in-memory editing of ontology structure with a simple `UpdateOntology()` persistence model.

[Source code][source] | [Package (NuGet)][package] | [Microsoft Fabric documentation][fabric_docs]

## Getting Started

### Prerequisites

- [.NET 8.0](https://dotnet.microsoft.com/download/dotnet/8.0) or later
- A [Microsoft Fabric](https://www.microsoft.com/microsoft-fabric) workspace with an ontology item
- An Azure identity with appropriate permissions

### Install the Package

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
```

Or via the Package Manager Console:

```powershell
Install-Package Microsoft.Fabric.Ontology.Sdk -Pre
```

### Authenticate the Client

The SDK accepts any `Azure.Core.TokenCredential`. `DefaultAzureCredential` is recommended during development:

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);
```

Other supported credential types:

- `ClientSecretCredential` / `ClientCertificateCredential` (for service-to-service)
- `ManagedIdentityCredential` (for Azure-hosted workloads)

## Key Concepts

This SDK is a **control-plane** library for managing ontologies:

- **Entity Types** — define the types of entities in your ontology
- **Relationship Types** — define relationships between entity types
- **Bindings** — configure data source bindings for entity types

Key design principles:

- **Flat ontology API** — `ListOntologies()`, `CreateOntology()`, `DeleteOntology()`, `GetOntology()`, and `UpdateOntology()`
- **Mutable in-memory model** — load, edit, and save full ontology definitions using normal C# object mutation
- **Upsert semantics** — `UpdateOntology()` replaces the entire ontology definition; it is idempotent when no changes are made
- **Backend-first validation** — the SDK relies on service-side validation rather than duplicating rules client-side
- **Azure SDK conventions** — follows [Azure SDK for .NET design guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html) for authentication, error handling, and mocking support
- **Mockable** — all service methods and properties are `virtual`; an `OntologyModelFactory` is provided for test scenarios

## Examples

The following example shows a basic end-to-end workflow:

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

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

More examples are available in the [samples](samples/README.md) directory.

## Ontology definition parsing (TMDL++/TMSL++)

The SDK can parse ontology definitions expressed in **TMDL++** and **TMSL++** — the
ontology-extended TMDL/TMSL formats that carry `entities`, `entityRelationships`, and entity
`properties`/`backingColumn`. Parsing is powered by a TMSL++-aware build of the Analysis Services
engine that is **bundled inside this package** and loaded only by the SDK's internal parsing layer.

The engine is an internal implementation detail: it is not exposed on the public API and is not a
NuGet dependency, so **consumers install this package from nuget.org with no extra feed or
configuration**. (Contributors who modify the parsing layer need the private engine feed — see
[CONTRIBUTING.md](CONTRIBUTING.md).)

## Troubleshooting

Service errors are surfaced as `Azure.RequestFailedException` with the HTTP status code and error details from the Fabric API. See [Sample4_ErrorHandling.md](samples/Sample4_ErrorHandling.md) for a practical try/catch pattern.

## Next Steps

- Browse the [samples](samples/README.md) for more detailed usage examples
- Read the [Microsoft Fabric REST API documentation][fabric_docs]
- Review the [Azure SDK for .NET design guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for build instructions, coding guidelines, and how to submit changes.

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE) for details.

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[fabric_docs]: https://learn.microsoft.com/en-us/rest/api/fabric
