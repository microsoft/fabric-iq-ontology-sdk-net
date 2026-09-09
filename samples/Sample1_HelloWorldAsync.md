# Sample 1: asynchronous lifecycle

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    new DefaultAzureCredential());

Response<OntologyItem> created = await client.CreateOntologyAsync(
    workspaceId,
    "Operations ontology");

OntologyModel model = (
    await client.GetOntologyModelAsync(workspaceId, created.Value.Id)).Value;
model.Description = "Equipment and operating sites";

Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    created.Value.Id,
    model);

Console.WriteLine(update.Value.Description);
await client.DeleteOntologyAsync(workspaceId, created.Value.Id);
```
