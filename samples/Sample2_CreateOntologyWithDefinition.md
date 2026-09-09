# Sample 2: create an item, then write its model

Ontology item creation and model replacement are deliberately separate. This keeps partial failure visible to the caller.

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
    "Equipment ontology",
    new CreateOntologyOptions { Description = "Fabric item metadata" });

OntologyModel model = (
    await client.GetOntologyModelAsync(workspaceId, created.Value.Id)).Value;
model.Name = "EquipmentOntology";
model.Description = "TMSL++ model content";

var table = new OntologyTable { Name = "Equipment" };
table.AddColumn(new OntologyColumn { Name = "EquipmentId", DataType = "string" });
model.AddTable(table);

var entity = new OntologyEntity
{
    Name = "Equipment",
    BackingTable = "Equipment",
    DisplayNameProperty = "EquipmentId"
};
entity.KeyProperties.Add("EquipmentId");
entity.AddProperty(new OntologyEntityProperty
{
    Name = "EquipmentId",
    DataType = "string",
    BackingColumn = new OntologyColumnReference
    {
        Table = "Equipment",
        Column = "EquipmentId"
    }
});
model.AddEntity(entity);

Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    created.Value.Id,
    model);

OntologyModel committed = update.Value;
```

Fabric validates and canonicalizes the document. Keep `update.Value` as the base for later edits.
