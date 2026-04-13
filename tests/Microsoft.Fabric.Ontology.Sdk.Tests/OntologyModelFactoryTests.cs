// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Models;
using OntologyModel = Microsoft.Fabric.Ontology.Sdk.Models.Ontology;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyModelFactoryTests
{
    [Test]
    public void EntityType_Creates_Instance_With_All_Properties()
    {
        EntityTypeProperty[] properties =
        [
            OntologyModelFactory.EntityTypeProperty(id: 1001, name: "Temperature", valueType: PropertyValueType.Double)
        ];

        EntityType result = OntologyModelFactory.EntityType(
            id: 100,
            name: "Sensor",
            baseEntityTypeId: 50,
            displayNamePropertyId: 1001,
            entityIdParts: [1001],
            properties: properties);

        Assert.That(result.Id, Is.EqualTo(100));
        Assert.That(result.Name, Is.EqualTo("Sensor"));
        Assert.That(result.BaseEntityTypeId, Is.EqualTo(50));
        Assert.That(result.DisplayNamePropertyId, Is.EqualTo(1001));
        Assert.That(result.EntityIdParts, Has.Count.EqualTo(1));
        Assert.That(result.Properties, Has.Count.EqualTo(1));
        Assert.That(result.Properties[0].Name, Is.EqualTo("Temperature"));
    }

    [Test]
    public void EntityType_Creates_Instance_With_Defaults()
    {
        EntityType result = OntologyModelFactory.EntityType();

        Assert.That(result.Id, Is.GreaterThan(0));
        Assert.That(result.Name, Is.Null);
        Assert.That(result.Namespace, Is.EqualTo("usertypes"));
        Assert.That(result.NamespaceType, Is.EqualTo("Custom"));
        Assert.That(result.Properties, Is.Empty);
        Assert.That(result.TimeSeriesProperties, Is.Empty);
        Assert.That(result.DataBindings, Is.Empty);
    }

    [Test]
    public void RelationshipType_Creates_Instance_With_Default_Id()
    {
        RelationshipType result = OntologyModelFactory.RelationshipType();

        Assert.That(result.Id, Is.GreaterThan(0));
    }

    [Test]
    public void RelationshipType_Creates_Instance_With_All_Properties()
    {
        RelationshipType result = OntologyModelFactory.RelationshipType(
            id: 200,
            name: "ConnectedTo",
            sourceEntityTypeId: 100,
            targetEntityTypeId: 101);

        Assert.That(result.Id, Is.EqualTo(200));
        Assert.That(result.Name, Is.EqualTo("ConnectedTo"));
        Assert.That(result.SourceEntityTypeId, Is.EqualTo(100));
        Assert.That(result.TargetEntityTypeId, Is.EqualTo(101));
    }

    [Test]
    public void DataBinding_Creates_Instance_With_PropertyBindings()
    {
        PropertyBinding[] bindings =
        [
            OntologyModelFactory.PropertyBinding(sourceColumnName: "temperature_c", targetPropertyId: "1001")
        ];

        DataBinding result = OntologyModelFactory.DataBinding(
            id: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            dataBindingType: DataBindingType.TimeSeries,
            timestampColumnName: "PreciseTimestamp",
            sourceTableProperties: OntologyModelFactory.LakehouseTableProperties(
                workspaceId: Guid.NewGuid(),
                itemId: Guid.NewGuid(),
                sourceTableName: "sensordata"),
            propertyBindings: bindings);

        Assert.That(result.Id, Is.EqualTo(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")));
        Assert.That(result.DataBindingType, Is.EqualTo(DataBindingType.TimeSeries));
        Assert.That(result.TimestampColumnName, Is.EqualTo("PreciseTimestamp"));
        Assert.That(result.PropertyBindings, Has.Count.EqualTo(1));
        Assert.That(result.PropertyBindings[0].SourceColumnName, Is.EqualTo("temperature_c"));
        Assert.That(result.SourceTableProperties, Is.InstanceOf<LakehouseTableProperties>());
    }

    [Test]
    public void RelationshipDataBinding_Creates_Instance()
    {
        PropertyBinding[] sourceKeys = [OntologyModelFactory.PropertyBinding("ParentId", "1001")];
        PropertyBinding[] targetKeys = [OntologyModelFactory.PropertyBinding("ChildId", "2001")];

        RelationshipDataBinding result = OntologyModelFactory.RelationshipDataBinding(
            id: Guid.NewGuid(),
            dataSource: OntologyModelFactory.LakehouseTableProperties(
                workspaceId: Guid.NewGuid(),
                itemId: Guid.NewGuid(),
                sourceTableName: "relationships"),
            sourceKeyBindings: sourceKeys,
            targetKeyBindings: targetKeys);

        Assert.That(result.SourceKeyBindings, Has.Count.EqualTo(1));
        Assert.That(result.TargetKeyBindings, Has.Count.EqualTo(1));
        Assert.That(result.DataSource, Is.Not.Null);
        Assert.That(result.DataSource!.SourceTableName, Is.EqualTo("relationships"));
    }

    [Test]
    public void EntityTypeProperty_Creates_Instance_With_All_Fields()
    {
        EntityTypeProperty result = OntologyModelFactory.EntityTypeProperty(
            id: 5001,
            name: "Pressure",
            valueType: PropertyValueType.Double,
            redefines: 4001,
            baseTypeNamespaceType: "system");

        Assert.That(result.Id, Is.EqualTo(5001));
        Assert.That(result.Name, Is.EqualTo("Pressure"));
        Assert.That(result.ValueType, Is.EqualTo(PropertyValueType.Double));
        Assert.That(result.Redefines, Is.EqualTo(4001));
        Assert.That(result.BaseTypeNamespaceType, Is.EqualTo("system"));
    }

    [Test]
    public void EntityTypeProperty_Creates_Instance_With_Default_Id()
    {
        EntityTypeProperty result = OntologyModelFactory.EntityTypeProperty();

        Assert.That(result.Id, Is.GreaterThan(0));
    }

    [Test]
    public void EventhouseTableProperties_Creates_Instance()
    {
        EventhouseTableProperties result = OntologyModelFactory.EventhouseTableProperties(
            workspaceId: Guid.NewGuid(),
            itemId: Guid.NewGuid(),
            sourceTableName: "sensorevents",
            clusterUri: "https://cluster.kusto.windows.net",
            databaseName: "sensordb");

        Assert.That(result.SourceType, Is.EqualTo("KustoTable"));
        Assert.That(result.ClusterUri, Is.EqualTo("https://cluster.kusto.windows.net"));
        Assert.That(result.DatabaseName, Is.EqualTo("sensordb"));
    }

    [Test]
    public void LakehouseTableProperties_Creates_Instance()
    {
        LakehouseTableProperties result = OntologyModelFactory.LakehouseTableProperties(
            workspaceId: Guid.NewGuid(),
            itemId: Guid.NewGuid(),
            sourceTableName: "equipment",
            sourceSchema: "dbo");

        Assert.That(result.SourceType, Is.EqualTo("LakehouseTable"));
        Assert.That(result.SourceSchema, Is.EqualTo("dbo"));
    }

    [Test]
    public void Ontology_Creates_Instance_With_Collections()
    {
        EntityType[] entityTypes = [OntologyModelFactory.EntityType(id: 100)];
        RelationshipType[] relationshipTypes = [OntologyModelFactory.RelationshipType(id: 200)];

        OntologyModel result = OntologyModelFactory.Ontology(
            id: "ont1",
            displayName: "Test Ontology",
            description: "A test ontology",
            entityTypes: entityTypes,
            relationshipTypes: relationshipTypes);

        Assert.That(result.Id, Is.EqualTo("ont1"));
        Assert.That(result.DisplayName, Is.EqualTo("Test Ontology"));
        Assert.That(result.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(result.RelationshipTypes, Has.Count.EqualTo(1));
    }

    [Test]
    public void PropertyValueType_Extensible_Enum_Works()
    {
        Assert.That(PropertyValueType.String.ToString(), Is.EqualTo("String"));
        Assert.That(PropertyValueType.Double == PropertyValueType.Double, Is.True);
        Assert.That(PropertyValueType.String != PropertyValueType.Double, Is.True);

        PropertyValueType custom = "CustomType";
        Assert.That(custom.ToString(), Is.EqualTo("CustomType"));
    }

    [Test]
    public void DataBindingType_Extensible_Enum_Works()
    {
        Assert.That(DataBindingType.TimeSeries.ToString(), Is.EqualTo("TimeSeries"));
        Assert.That(DataBindingType.NonTimeSeries.ToString(), Is.EqualTo("NonTimeSeries"));
        Assert.That(DataBindingType.TimeSeries == DataBindingType.TimeSeries, Is.True);
        Assert.That(DataBindingType.TimeSeries != DataBindingType.NonTimeSeries, Is.True);
    }
}
