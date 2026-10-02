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

Operation<OntologyModel> update = await client.CreateOrReplaceOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel nextEdit = update.Value;
nextEdit.Entities.Single(entity => entity.Name == "Equipment").Description =
    "Installed and maintained equipment";
```

The SDK retains unknown JSON on the edited entity. Reads always request Expanded,
and `update.Value` is an Expanded GET after the write succeeds. Use it directly
for the next edit, then submit that edit with another create-or-replace call.
This readback can include intervening writes and is not an atomic write snapshot.
