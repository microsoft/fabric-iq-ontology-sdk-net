# Sample 3: update an existing model

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    new DefaultAzureCredential());

OntologyModel model = (
    await client.GetOntologyModelAsync(workspaceId, ontologyId)).Value;

OntologyEntity equipment =
    model.Entities.Single(entity => entity.Name == "Equipment");
equipment.Description = "Installed equipment";

Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel nextEdit = update.Value;
nextEdit.Entities.Single(entity => entity.Name == "Equipment").Description =
    "Installed and maintained equipment";
```

The SDK retains unknown JSON locally on the edited entity. Fabric can ignore or
reject properties outside the service contract, as described in
[Compatibility behavior](../README.md#compatibility-behavior).

Reads always request Expanded, and `update.Value` contains the Expanded model
committed by the write. Use it directly for the next edit, then submit that edit
with another `ReplaceOntologyModelAsync` call. The result does not include
intervening writes.
Retain its lineage tags. Fabric assigns missing tags per request rather than
recovering them from the previously stored model.
