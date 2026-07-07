# Sample 2: Create an Ontology with a Definition

This sample shows how to create an ontology and send an initial definition in the same request. It includes:

- Two backing tables (with columns and Power Query / M partitions)
- Two entities backed by those tables
- One relationship joining the two tables

## Scenario

The ontology models equipment installed at sites:

- `Equipment` represents machines or devices
- `Site` represents locations
- A relationship links equipment to its site

## Code

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

string workspaceId = "11111111-1111-1111-1111-111111111111";

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

// --- Backing tables ---
var equipmentTable = new OntologyTable { Name = "Equipment" };
equipmentTable.AddColumn(new OntologyColumn { Name = "EquipmentId", DataType = "string" });
equipmentTable.AddColumn(new OntologyColumn { Name = "EquipmentName", DataType = "string" });
equipmentTable.AddColumn(new OntologyColumn { Name = "SiteId", DataType = "string" });
equipmentTable.AddPartition(new OntologyPartition
{
    Name = "Equipment",
    SourceExpression = "let Source = Lakehouse.Contents(){[Name=\"EquipmentCatalog\"]}[Data] in Source"
});

var siteTable = new OntologyTable { Name = "Site" };
siteTable.AddColumn(new OntologyColumn { Name = "SiteId", DataType = "string" });
siteTable.AddColumn(new OntologyColumn { Name = "SiteName", DataType = "string" });
siteTable.AddPartition(new OntologyPartition
{
    Name = "Site",
    SourceExpression = "let Source = Lakehouse.Contents(){[Name=\"Sites\"]}[Data] in Source"
});

// --- Entities ---
var equipment = new OntologyEntity
{
    Name = "Equipment",
    BackingTable = "Equipment",
    DisplayNameProperty = "EquipmentName"
};
equipment.KeyProperties.Add("EquipmentId");
equipment.AddProperty(new OntologyEntityProperty
{
    Name = "EquipmentId",
    DataType = "string",
    BackingColumn = new OntologyColumnReference { Table = "Equipment", Column = "EquipmentId" }
});
equipment.AddProperty(new OntologyEntityProperty
{
    Name = "EquipmentName",
    DataType = "string",
    BackingColumn = new OntologyColumnReference { Table = "Equipment", Column = "EquipmentName" }
});

var site = new OntologyEntity
{
    Name = "Site",
    BackingTable = "Site",
    DisplayNameProperty = "SiteName"
};
site.KeyProperties.Add("SiteId");
site.AddProperty(new OntologyEntityProperty
{
    Name = "SiteId",
    DataType = "string",
    BackingColumn = new OntologyColumnReference { Table = "Site", Column = "SiteId" }
});
site.AddProperty(new OntologyEntityProperty
{
    Name = "SiteName",
    DataType = "string",
    BackingColumn = new OntologyColumnReference { Table = "Site", Column = "SiteName" }
});

// --- Definition ---
var definition = new Ontology
{
    DisplayName = "OperationsModel",
    Description = "Equipment and site relationships."
};

definition.AddTable(equipmentTable);
definition.AddTable(siteTable);
definition.AddEntity(equipment);
definition.AddEntity(site);
definition.AddRelationship(new OntologyRelationship
{
    Name = "InstalledAt",
    FromTable = "Equipment",
    FromColumn = "SiteId",
    ToTable = "Site",
    ToColumn = "SiteId"
});

Response<OntologyReference> created = await client.CreateOntologyAsync(
    workspaceId,
    definition.DisplayName!,
    new CreateOntologyOptions
    {
        Description = definition.Description,
        Definition = definition
    });

Console.WriteLine($"Created ontology {created.Value.DisplayName} ({created.Value.Id}).");
```

## What To Notice

- The ontology model is **name-based** (TMSL++ / "ontology v2"): entities reference their backing table by name, properties reference their backing column by table + column name, and relationships reference tables and columns by name. There are no client-generated integer IDs.
- Entities are backed by first-class tables. Define the table (columns + partition source) once, then bind entity properties to its columns.
- `CreateOntologyAsync()` can accept a full definition through `CreateOntologyOptions.Definition`, which is useful for bootstrapping a new ontology in one operation. The SDK serializes the whole definition into a single `model.bim` part.
- Fabric validates the definition on create. If the model is inconsistent, the service returns an `Azure.RequestFailedException`.
