# Sample 1: asynchronous model update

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
model.Description = "Equipment and operating sites";

Operation<OntologyModel> update = await client.CreateOrReplaceOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

Console.WriteLine(update.Value.Description);
```
