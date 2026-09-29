# Sample 2: author and write a model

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

    Operation<OntologyModel> update = await client.CreateOrReplaceOntologyModelAsync(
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

`CreateOntologyAsync` creates the item through the generated Fabric SDK and its
`v1` Ontology item route. The model update uses the public Ontology `/model` resource.

`OntologyTableSourceBinding` fixes the compatible mode and canonical M for common
sources. The mutable partition, expression, resource-link, and
`OntologyMBindingExpressionBuilder` APIs remain available for low-level authoring.
Fabric validates endpoint policy, external identities, and the complete document.

The column reference snapshots the table and column names after checking column
ownership. Later renames or removals do not update the reference.

`update.Value` is the committed canonical model. Request
`OntologyModelForm.Expanded` before the next edit when you need projected
concepts.
