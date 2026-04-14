---
_layout: landing
---

# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET provides a developer-friendly client library for managing ontologies in Microsoft Fabric. It wraps the Fabric Ontology item APIs and the Item Definition API, enabling list/create/delete plus in-memory editing of ontology structure with a simple `UpdateOntology()` persistence model.

## Get Started

Install the package:

```
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
```

Then create a client and start working with ontologies:

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

var ontologies = await client.ListOntologiesAsync("<workspace-id>");
```

## Explore the Documentation

- [**Samples**](articles/index.md) — End-to-end code examples for common scenarios
- [**API Reference**](xref:Microsoft.Fabric.Ontology.Sdk) — Full reference for all public types and members

## Key Design Principles

- **Mutable in-memory model** — load, edit, and save full ontology definitions using normal C# object mutation
- **Upsert semantics** — `UpdateOntology()` replaces the entire ontology definition; it is idempotent when no changes are made
- **Azure SDK conventions** — follows [Azure SDK for .NET design guidelines](https://azure.github.io/azure-sdk/dotnet_introduction.html)
- **Mockable** — all service methods and properties are `virtual`; a `OntologyModelFactory` is provided for test scenarios

## Source and Contributing

Source code is available on [GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net).
See [CONTRIBUTING.md](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CONTRIBUTING.md) for build instructions and contribution guidelines.
