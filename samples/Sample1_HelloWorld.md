# Sample 1: Hello World

This sample shows the basic synchronous workflow for the SDK:

- Create an `OntologyClient`
- List existing ontology items in a workspace
- Create a new ontology item
- Load the full ontology definition
- Add an entity type and persist the updated model

## Prerequisites

- A Fabric workspace ID
- An identity that can manage ontology items in that workspace
- The `Microsoft.Fabric.Ontology.Sdk` package

## Code

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

var workspaceId = "11111111-1111-1111-1111-111111111111";

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com/v1"), credential);

IReadOnlyList<OntologyReference> existing = client.ListOntologies(workspaceId);
foreach (OntologyReference ontologyRef in existing)
{
    Console.WriteLine($"{ontologyRef.DisplayName} ({ontologyRef.Id})");
}

Response<OntologyReference> created = client.CreateOntology(
    workspaceId,
    "OperationsOntology",
    new CreateOntologyOptions
    {
        Description = "Ontology created from the sync hello-world sample."
    });

Response<Ontology> ontologyResponse = client.GetOntology(workspaceId, created.Value.Id!);
Ontology ontology = ontologyResponse.Value;

var equipmentId = new EntityTypeProperty
{
    Name = "EquipmentId",
    ValueType = PropertyValueType.String
};

var equipmentName = new EntityTypeProperty
{
    Name = "EquipmentName",
    ValueType = PropertyValueType.String
};

var equipment = new EntityType
{
    Name = "Equipment",
    DisplayNamePropertyId = equipmentName.Id
};

equipment.AddProperty(equipmentId);
equipment.AddProperty(equipmentName);
equipment.SetEntityKey(equipmentId.Id);

ontology.AddEntityType(equipment);

client.UpdateOntology(workspaceId, ontology);

Console.WriteLine($"Updated ontology {ontology.DisplayName} ({ontology.Id}).");
```

## What To Notice

- `ListOntologies()` returns lightweight references, not the full definition.
- `GetOntology()` returns `Response<Ontology>`, so the mutable model is in `response.Value`.
- The SDK does not require a separate builder object. You mutate the `Ontology`, `EntityType`, and related model objects directly.
- `UpdateOntology()` replaces the ontology definition stored in Fabric with the current in-memory state.