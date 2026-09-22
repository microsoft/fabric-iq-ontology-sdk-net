# Sample 4: error handling

```csharp
using System;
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

try
{
    Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
        WaitUntil.Completed,
        workspaceId,
        ontologyId,
        model);
}
catch (RequestFailedException ex) when (ex.Status == 400)
{
    Console.Error.WriteLine($"Definition validation failed: {ex.ErrorCode} {ex.Message}");
}
catch (RequestFailedException ex) when (ex.Status == 409)
{
    Console.Error.WriteLine($"Definition write conflicted: {ex.Message}");
}
```

The SDK does not retry whole-document POST requests. The service contract does not yet provide a conditional-write token, so callers should avoid concurrent read-modify-write sessions against the same ontology.
