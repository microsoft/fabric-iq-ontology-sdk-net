# Sample 3: Update an Existing Ontology

This sample shows how to load an existing ontology, inspect its current model, add new definitions, and persist the updated ontology back to Fabric.

The sample focuses on a common maintenance scenario:

- Load an ontology that already contains `Equipment` and `Site` entities
- Add a new property to `Equipment` if it does not already exist
- Add a new `MaintainedAt` relationship between the backing tables if it does not already exist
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
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

Response<Ontology> ontologyResponse = await client.GetOntologyAsync(workspaceId, ontologyItemId);
Ontology ontology = ontologyResponse.Value;

OntologyTable equipmentTable = ontology.Tables.Single(table => table.Name == "Equipment");
OntologyEntity equipment = ontology.Entities.Single(entity => entity.Name == "Equipment");

// Add a new backing column + property if it does not already exist.
if (!equipment.Properties.Any(property => property.Name == "MaintenanceCategory"))
{
    equipmentTable.AddColumn(new OntologyColumn { Name = "MaintenanceCategory", DataType = "string" });
    equipment.AddProperty(new OntologyEntityProperty
    {
        Name = "MaintenanceCategory",
        DataType = "string",
        BackingColumn = new OntologyColumnReference { Table = "Equipment", Column = "MaintenanceCategory" }
    });
}

// Add a new relationship if it does not already exist.
if (!ontology.Relationships.Any(relationship => relationship.Name == "MaintainedAt"))
{
    ontology.AddRelationship(new OntologyRelationship
    {
        Name = "MaintainedAt",
        FromTable = "Equipment",
        FromColumn = "SiteId",
        ToTable = "Site",
        ToColumn = "SiteId"
    });
}

await client.UpdateOntologyAsync(workspaceId, ontology);

Console.WriteLine(
    $"Updated ontology {ontology.DisplayName} with {ontology.Entities.Count} entities and {ontology.Relationships.Count} relationships.");
```

## What To Notice

- The SDK returns the complete ontology model, so updates are standard in-memory collection and object mutations.
- Everything is referenced by **name** — properties bind to a `{table, column}` reference, relationships join tables by column name. There are no client-generated IDs.
- `UpdateOntologyAsync()` replaces the full ontology definition, which makes it important to start from the latest service state using `GetOntologyAsync()`. The SDK preserves service-managed members (lineage tags and other TMSL details) that were present on load, so your edits merge cleanly.
- The sample uses simple existence checks before adding new members so it can be rerun without duplicating the same property or relationship.
- If the required members are missing, `Single(...)` throws immediately. In production code, you may prefer `SingleOrDefault(...)` with custom error handling.

## When To Use This Pattern

Use this approach when you are evolving an ontology that already exists in Fabric and want to treat the ontology definition as a mutable document: load it, change the parts you care about, then save it once.
