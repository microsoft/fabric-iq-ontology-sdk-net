# Sample 2: Create an Ontology with a Definition

This sample shows how to create an ontology and send an initial definition in the same request. It includes:

- Two entity types
- One relationship type
- A non-time-series Lakehouse binding
- A time-series Eventhouse binding
- A relationship binding backed by a Lakehouse table

## Scenario

The ontology models equipment installed at sites:

- `Equipment` represents machines or devices
- `Site` represents locations
- `InstalledAt` links equipment to a site

## Code

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid fabricWorkspaceGuid = Guid.Parse("11111111-1111-1111-1111-111111111111");
Guid lakehouseItemId = Guid.Parse("22222222-2222-2222-2222-222222222222");
Guid eventhouseItemId = Guid.Parse("33333333-3333-3333-3333-333333333333");

string workspaceId = fabricWorkspaceGuid.ToString();

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com/v1"), credential);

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

var temperature = new EntityTypeProperty
{
    Name = "TemperatureCelsius",
    ValueType = PropertyValueType.Double
};

var equipment = new EntityType
{
    Name = "Equipment",
    DisplayNamePropertyId = equipmentName.Id
};

equipment.AddProperty(equipmentId);
equipment.AddProperty(equipmentName);
equipment.AddTimeSeriesProperty(temperature);
equipment.SetEntityKey(equipmentId.Id);

equipment.AddDataBinding(new DataBinding
{
    DataBindingType = DataBindingType.NonTimeSeries,
    SourceTableProperties = new LakehouseTableProperties
    {
        WorkspaceId = fabricWorkspaceGuid,
        ItemId = lakehouseItemId,
        SourceSchema = "dbo",
        SourceTableName = "EquipmentCatalog"
    },
    PropertyBindings =
    {
        new PropertyBinding
        {
            SourceColumnName = "equipment_id",
            TargetPropertyId = equipmentId.Id.ToString()
        },
        new PropertyBinding
        {
            SourceColumnName = "equipment_name",
            TargetPropertyId = equipmentName.Id.ToString()
        }
    }
});

equipment.AddDataBinding(new DataBinding
{
    DataBindingType = DataBindingType.TimeSeries,
    TimestampColumnName = "observed_at",
    SourceTableProperties = new EventhouseTableProperties
    {
        WorkspaceId = fabricWorkspaceGuid,
        ItemId = eventhouseItemId,
        SourceTableName = "EquipmentTelemetry",
        ClusterUri = "https://contosoeventhouse.kusto.windows.net",
        DatabaseName = "Operations"
    },
    PropertyBindings =
    {
        new PropertyBinding
        {
            SourceColumnName = "equipment_id",
            TargetPropertyId = equipmentId.Id.ToString()
        },
        new PropertyBinding
        {
            SourceColumnName = "temperature_c",
            TargetPropertyId = temperature.Id.ToString()
        }
    }
});

var siteId = new EntityTypeProperty
{
    Name = "SiteId",
    ValueType = PropertyValueType.String
};

var siteName = new EntityTypeProperty
{
    Name = "SiteName",
    ValueType = PropertyValueType.String
};

var site = new EntityType
{
    Name = "Site",
    DisplayNamePropertyId = siteName.Id
};

site.AddProperty(siteId);
site.AddProperty(siteName);
site.SetEntityKey(siteId.Id);

var installedAt = new RelationshipType
{
    Name = "InstalledAt",
    SourceEntityTypeId = equipment.Id,
    TargetEntityTypeId = site.Id
};

installedAt.AddDataBinding(new RelationshipDataBinding
{
    DataSource = new LakehouseTableProperties
    {
        WorkspaceId = fabricWorkspaceGuid,
        ItemId = lakehouseItemId,
        SourceSchema = "dbo",
        SourceTableName = "EquipmentSiteMap"
    },
    SourceKeyBindings =
    {
        new PropertyBinding
        {
            SourceColumnName = "equipment_id",
            TargetPropertyId = equipmentId.Id.ToString()
        }
    },
    TargetKeyBindings =
    {
        new PropertyBinding
        {
            SourceColumnName = "site_id",
            TargetPropertyId = siteId.Id.ToString()
        }
    }
});

var definition = new Ontology
{
    DisplayName = "OperationsModel",
    Description = "Equipment, telemetry, and site relationships."
};

definition.AddEntityType(equipment);
definition.AddEntityType(site);
definition.AddRelationshipType(installedAt);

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

- The SDK generates IDs for entity types, relationship types, and properties automatically unless you assign them explicitly.
- Entity and relationship bindings reference property IDs, so the sample stores property objects in variables and reuses their generated IDs.
- `CreateOntologyAsync()` can accept a full definition through `CreateOntologyOptions.Definition`, which is useful for bootstrapping a new ontology in one operation.
- Fabric validates the definition on create. If the model is inconsistent, the service returns an `Azure.RequestFailedException`.