# Sample 2: author and write a model

This example shows the individual objects behind a binding. For an unbound
entity with scalar properties, `entity.BindTo(sourceBinding)` after adding the
entity to the model can create the table, columns and references instead.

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
        "EquipmentOntology",
        new CreateOntologyOptions { Description = "Equipment and operating sites" })).Value;

try
{
    var model = new OntologyModel
    {
        Description = "TMSL++ model content"
    };

    var table = new OntologyTable { Name = "Equipment" };
    var equipmentId = new OntologyColumn { Name = "EquipmentId", DataType = "string", SourceColumn = "EquipmentId" };
    table.AddColumn(equipmentId);
    OntologyTableSourceBinding sourceBinding =
        OntologyTableSourceBinding.CreateFabricWarehouseTable(
            partitionName: "Equipment",
            expressionName: "EquipmentSource",
            server: "server.datawarehouse.fabric.microsoft.com",
            databaseName: "Operations",
            schemaName: "dbo",
            tableName: "Equipment");
    model.Expressions.Add(sourceBinding.NamedExpression!);
    table.AddPartition(sourceBinding.Partition);
    model.AddTable(table);

    var entity = new OntologyEntity
    {
        Name = "Equipment",
        BackingTable = "Equipment"
    };
    entity.KeyProperties.Add("EquipmentId");
    entity.AddProperty(new OntologyEntityProperty
    {
        Name = "EquipmentId",
        DataType = "string",
        BackingColumn = new OntologyColumnReference(table, equipmentId)
    });
    model.AddEntity(entity);

    Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
        WaitUntil.Completed,
        workspaceId,
        item.Id,
        model);

    OntologyModel readback = update.Value;
    Console.WriteLine(readback.Name);
}
finally
{
    await client.DeleteOntologyAsync(workspaceId, item.Id);
}
```

`CreateOntologyAsync` creates the item through the generated Fabric SDK and its
`v1` Ontology item route. The model update uses the public Ontology `/model` resource.

`OntologyTableSourceBinding` fixes the compatible mode and canonical M for common
sources. The mutable partition, expression, resource-link, and
`OntologyMBindingExpressionBuilder` APIs remain available for low-level authoring.
Fabric validates endpoint policy, external identities, and the complete document.

The column reference snapshots the table and column names after checking column
ownership. Later renames or removals do not update the reference.

`new OntologyModel()` includes the required empty model body. The item display
name `EquipmentOntology` is item metadata. The server supplies the getter-only
root `OntologyModel.Name`; model writes do not rename the item.

`update.Value` is the Expanded model committed by this write. Use it directly for
the next edit. The SDK uses the write response or LRO result, not a later model GET.
