# Sample 3: Update an Existing Ontology

This sample shows how to load an existing ontology, inspect its current model, add new definitions, and persist the updated ontology back to Fabric.

The sample focuses on a common maintenance scenario:

- Load an ontology that already contains `Equipment` and `Site` entity types
- Add a new property to `Equipment` if it does not already exist
- Add a new `MaintainedAt` relationship from `Equipment` to `Site` if it does not already exist
- Persist the entire updated definition with a single `UpdateOntologyAsync()` call

## Code

```csharp
using System.Linq;
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

string workspaceId = "11111111-1111-1111-1111-111111111111";
string ontologyItemId = "44444444-4444-4444-4444-444444444444";

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com/v1"), credential);

Response<Ontology> ontologyResponse = await client.GetOntologyAsync(workspaceId, ontologyItemId);
Ontology ontology = ontologyResponse.Value;

EntityType equipment = ontology.EntityTypes.Single(entityType => entityType.Name == "Equipment");
EntityType site = ontology.EntityTypes.Single(entityType => entityType.Name == "Site");

EntityTypeProperty? maintenanceCategory = equipment.Properties
    .FirstOrDefault(property => property.Name == "MaintenanceCategory");

if (maintenanceCategory is null)
{
    maintenanceCategory = new EntityTypeProperty
    {
        Name = "MaintenanceCategory",
        ValueType = PropertyValueType.String
    };

    equipment.AddProperty(maintenanceCategory);
}

bool relationshipExists = ontology.RelationshipTypes.Any(
    relationshipType =>
        relationshipType.Name == "MaintainedAt" &&
        relationshipType.SourceEntityTypeId == equipment.Id &&
        relationshipType.TargetEntityTypeId == site.Id);

if (!relationshipExists)
{
    var maintainedAt = new RelationshipType
    {
        Name = "MaintainedAt",
        SourceEntityTypeId = equipment.Id,
        TargetEntityTypeId = site.Id
    };

    ontology.AddRelationshipType(maintainedAt);
}

await client.UpdateOntologyAsync(workspaceId, ontology);

Console.WriteLine(
    $"Updated ontology {ontology.DisplayName} with {ontology.EntityTypes.Count} entity types and {ontology.RelationshipTypes.Count} relationship types.");
```

## What To Notice

- The SDK returns the complete ontology model, so updates are standard in-memory collection and object mutations.
- `UpdateOntologyAsync()` replaces the full ontology definition, which makes it important to start from the latest service state using `GetOntologyAsync()`.
- The sample uses simple existence checks before adding new members so it can be rerun without duplicating the same property or relationship type.
- If the required entity types are missing, `Single(...)` throws immediately. In production code, you may prefer `SingleOrDefault(...)` with custom error handling.

## When To Use This Pattern

Use this approach when you are evolving an ontology that already exists in Fabric and want to treat the ontology definition as a mutable document: load it, change the parts you care about, then save it once.