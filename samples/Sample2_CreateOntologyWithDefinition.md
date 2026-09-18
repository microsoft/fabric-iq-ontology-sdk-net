# Sample 2: author and write a definition

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    new DefaultAzureCredential());

OntologyItem item = (
    await client.CreateOntologyAsync(
        workspaceId,
        "Equipment ontology",
        new CreateOntologyOptions { Description = "Equipment and operating sites" })).Value;

try
{
    var model = new OntologyModel
    {
        Name = "EquipmentOntology",
        Description = "TMSL++ model content"
    };

    var table = new OntologyTable { Name = "Equipment" };
    var equipmentId = new OntologyColumn { Name = "EquipmentId", DataType = "string" };
    table.AddColumn(equipmentId);
    model.Expressions.Add(new OntologyNamedExpression
    {
        Name = "EquipmentSource",
        Kind = "m",
        Expression = OntologyMBindingExpressionBuilder.BuildSqlDatabase(
            "server.datawarehouse.fabric.microsoft.com",
            "Operations")
    });
    table.AddPartition(new OntologyPartition
    {
        Name = "Equipment",
        Mode = "directLake",
        Source = new OntologyEntityPartitionSource
        {
            ExpressionSource = "EquipmentSource",
            SchemaName = "dbo",
            EntityName = "Equipment"
        }
    });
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
        BackingColumn = new OntologyColumnReference(table, equipmentId)
    });
    model.AddEntity(entity);

    Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
        WaitUntil.Completed,
        workspaceId,
        item.Id,
        model);

    OntologyModel committed = update.Value;
}
finally
{
    await client.DeleteOntologyAsync(workspaceId, item.Id);
}
```

`CreateOntologyAsync` creates the item through the stable Fabric SDK. The
definition update remains a separate preview operation.

`OntologyMBindingExpressionBuilder` covers the common backend-supported Ontology
binding scenarios represented by its methods, not arbitrary Power Query M. Fabric
validates endpoint policy, external identities, and the complete document.

The column reference snapshots the table and column names after checking column
ownership. Later renames or removals do not update the reference.

Keep `update.Value` as the base for later edits.
