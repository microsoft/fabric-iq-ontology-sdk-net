# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET manages Ontology items and edits their TMSL++ definitions. Item metadata and model content are separate:

- `OntologyItem` contains the Fabric item ID, workspace ID, display name, description, and folder ID.
- `OntologyModel` is the editable TMSL++ document.
- `OntologyModelSerializer` reads and writes TMSL++ JSON without calling Fabric.

[Source code][source] | [Package][package] | [Microsoft Fabric documentation][fabric_docs]

> [!IMPORTANT]
> The definition transport currently targets the workload's `__private/definition` preview route. Do not treat this package as a public definition API release until the matching Fabric Public API contract is approved.

## Install

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
```

The package targets .NET Standard 2.0 and accepts any `Azure.Core.TokenCredential`.

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    credential);
```

## Read, edit, and replace a definition

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

Response<OntologyModel> response =
    await client.GetOntologyModelAsync(workspaceId, ontologyId);

OntologyModel model = response.Value;
model.Entities.Single(entity => entity.Name == "Pump").Description = "Industrial pump";

Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel committed = update.Value;
```

The update replaces the whole document. Use the returned canonical model for the next edit because the service may assign IDs, lineage tags, or other canonical values.

Use `expand=true` when projected concepts must be materialized:

```csharp
Response<OntologyModel> expanded = await client.GetOntologyModelAsync(
    workspaceId,
    ontologyId,
    new GetOntologyModelOptions { Expand = true });
```

## Compatibility behavior

The model is backed by the original JSON tree. Editing a known property changes its original JSON object, so unrelated unknown properties and unknown collection entries survive serialization. Service-defined string values remain open rather than closed C# enums.

The SDK does not depend on or package TOM, TMDL, Microsoft.AnalysisServices, or the Analysis Services runtime. Fabric performs completion, validation, linting, minimization, lineage handling, and canonical persistence.

The current contract does not expose ETags or `If-Match`. The SDK does not automatically retry a whole-document POST, but two independent readers can still overwrite each other's changes.

## Offline serialization

```csharp
OntologyModel model = OntologyModelSerializer.Deserialize(json);
model.Tables.Single(table => table.Name == "Sales").Name = "Orders";
string updatedJson = OntologyModelSerializer.Serialize(model);
```

See [samples](samples/README.md) for item creation, model updates, expanded reads, and error handling.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

This project is licensed under the MIT License.

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[fabric_docs]: https://learn.microsoft.com/rest/api/fabric
