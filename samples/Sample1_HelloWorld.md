# Sample 1: synchronous lifecycle

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    new DefaultAzureCredential());

Response<OntologyItem> created = client.CreateOntology(
    workspaceId,
    "Operations ontology");

OntologyModel model = client.GetOntologyModel(workspaceId, created.Value.Id).Value;
model.Description = "Equipment and operating sites";

OntologyModel committed = client.UpdateOntologyModel(
    WaitUntil.Completed,
    workspaceId,
    created.Value.Id,
    model).Value;

Console.WriteLine(committed.Description);
client.DeleteOntology(workspaceId, created.Value.Id);
```

Item creation and definition replacement are separate operations. If definition replacement fails, the created item still exists.
