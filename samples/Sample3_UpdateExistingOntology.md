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

OntologyModel committed = update.Value;
```

The SDK retains unknown JSON on the edited entity. The operation returns the
committed canonical model. Request `OntologyModelForm.Expanded` after the write
when the next edit needs projected concepts.
