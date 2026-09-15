# Sample 2: author and write a definition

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

var model = new OntologyModel
{
    Name = "EquipmentOntology",
    Description = "TMSL++ model content"
};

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
    ontologyId,
    model);

OntologyModel committed = update.Value;
```

Fabric validates and canonicalizes the document. Keep `update.Value` as the base for later edits.
