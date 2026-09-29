# Sample 1: synchronous model update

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

OntologyModel model = client.GetOntologyModel(workspaceId, ontologyId).Value;
model.Description = "Equipment and operating sites";

OntologyModel committed = client.CreateOrReplaceOntologyModel(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model).Value;

Console.WriteLine(committed.Description);
```
