# Sample 1: Hello World Async

This sample performs the same core workflow as the synchronous sample, but uses the asynchronous client APIs.

## Code

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

var workspaceId = "11111111-1111-1111-1111-111111111111";

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com/v1"), credential);

IReadOnlyList<OntologyReference> existing = await client.ListOntologiesAsync(workspaceId);
Console.WriteLine($"Found {existing.Count} ontology items.");

Response<OntologyReference> created = await client.CreateOntologyAsync(
    workspaceId,
    "OperationsOntologyAsync",
    new CreateOntologyOptions
    {
        Description = "Ontology created from the async hello-world sample."
    });

Response<Ontology> ontologyResponse = await client.GetOntologyAsync(workspaceId, created.Value.Id!);
Ontology ontology = ontologyResponse.Value;

var sensorId = new EntityTypeProperty
{
    Name = "SensorId",
    ValueType = PropertyValueType.String
};

var sensorName = new EntityTypeProperty
{
    Name = "SensorName",
    ValueType = PropertyValueType.String
};

var sensor = new EntityType
{
    Name = "Sensor",
    DisplayNamePropertyId = sensorName.Id
};

sensor.AddProperty(sensorId);
sensor.AddProperty(sensorName);
sensor.SetEntityKey(sensorId.Id);

ontology.AddEntityType(sensor);

await client.UpdateOntologyAsync(workspaceId, ontology);

Console.WriteLine($"Updated ontology {ontology.DisplayName} ({ontology.Id}).");
```

## What To Notice

- The async methods follow the same shape as the sync methods, including the `Response<T>` return types.
- The overload `UpdateOntologyAsync(workspaceId, ontology)` uses `ontology.Id` automatically.
- This pattern works well when you load the ontology, apply multiple mutations, and persist once.