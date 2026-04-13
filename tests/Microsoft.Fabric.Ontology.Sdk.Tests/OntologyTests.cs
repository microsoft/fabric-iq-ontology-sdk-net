// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Models;
using OntologyModel = Microsoft.Fabric.Ontology.Sdk.Models.Ontology;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyTests
{
    [Test]
    public void EntityTypes_Collection_Is_Mutable()
    {
        var definition = new OntologyModel();

        var entityType = new EntityType { Id = 100, Name = "Pump" };
        definition.EntityTypes.Add(entityType);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0].Name, Is.EqualTo("Pump"));
    }

    [Test]
    public void RelationshipTypes_Collection_Is_Mutable()
    {
        var definition = new OntologyModel();

        var rt = new RelationshipType
        {
            Id = 200,
            Name = "ConnectedTo",
            SourceEntityTypeId = 100,
            TargetEntityTypeId = 101
        };
        definition.RelationshipTypes.Add(rt);

        Assert.That(definition.RelationshipTypes, Has.Count.EqualTo(1));
        Assert.That(definition.RelationshipTypes[0].SourceEntityTypeId, Is.EqualTo(100));
    }

    [Test]
    public void AddEntityType_Adds_To_Collection()
    {
        var definition = new OntologyModel();
        var entityType = new EntityType { Name = "Valve" };

        definition.AddEntityType(entityType);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0], Is.SameAs(entityType));
    }

    [Test]
    public void AddEntityType_Throws_On_Null()
    {
        var definition = new OntologyModel();

        _ = Assert.Throws<ArgumentNullException>(() => definition.AddEntityType(null!));
    }

    [Test]
    public void AddRelationshipType_Adds_To_Collection()
    {
        var definition = new OntologyModel();
        var rt = new RelationshipType { Name = "Contains" };

        definition.AddRelationshipType(rt);

        Assert.That(definition.RelationshipTypes, Has.Count.EqualTo(1));
        Assert.That(definition.RelationshipTypes[0], Is.SameAs(rt));
    }

    [Test]
    public void AddRelationshipType_Throws_On_Null()
    {
        var definition = new OntologyModel();

        _ = Assert.Throws<ArgumentNullException>(() => definition.AddRelationshipType(null!));
    }

    [Test]
    public void EntityType_Properties_Collection_Is_Mutable()
    {
        var entityType = new EntityType { Name = "Pump" };
        entityType.Properties.Add(new EntityTypeProperty
        {
            Id = 1001,
            Name = "FlowRate",
            ValueType = PropertyValueType.Double
        });

        Assert.That(entityType.Properties, Has.Count.EqualTo(1));
        Assert.That(entityType.Properties[0].Name, Is.EqualTo("FlowRate"));
        Assert.That(entityType.Properties[0].ValueType, Is.EqualTo(PropertyValueType.Double));
    }

    [Test]
    public void EntityType_TimeSeriesProperties_Collection_Is_Mutable()
    {
        var entityType = new EntityType { Name = "Sensor" };
        entityType.TimeSeriesProperties.Add(new EntityTypeProperty
        {
            Id = 2001,
            Name = "Temperature",
            ValueType = PropertyValueType.Double
        });

        Assert.That(entityType.TimeSeriesProperties, Has.Count.EqualTo(1));
        Assert.That(entityType.TimeSeriesProperties[0].Name, Is.EqualTo("Temperature"));
    }

    [Test]
    public void EntityType_DataBindings_Are_Nested()
    {
        var entityType = new EntityType { Id = 100, Name = "Pump" };
        var dataBinding = new DataBinding
        {
            Id = Guid.NewGuid(),
            DataBindingType = DataBindingType.NonTimeSeries,
            SourceTableProperties = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "pumps"
            }
        };
        dataBinding.PropertyBindings.Add(new PropertyBinding
        {
            SourceColumnName = "DisplayName",
            TargetPropertyId = "1001"
        });

        entityType.AddDataBinding(dataBinding);

        Assert.That(entityType.DataBindings, Has.Count.EqualTo(1));
        Assert.That(entityType.DataBindings[0].DataBindingType, Is.EqualTo(DataBindingType.NonTimeSeries));
        Assert.That(entityType.DataBindings[0].PropertyBindings, Has.Count.EqualTo(1));
    }

    [Test]
    public void RelationshipType_DataBindings_Are_Nested()
    {
        var relType = new RelationshipType
        {
            Id = 300,
            Name = "contains",
            SourceEntityTypeId = 100,
            TargetEntityTypeId = 101
        };

        var rdb = new RelationshipDataBinding
        {
            Id = Guid.NewGuid(),
            DataSource = new LakehouseTableProperties
            {
                WorkspaceId = Guid.NewGuid(),
                ItemId = Guid.NewGuid(),
                SourceTableName = "relationships"
            }
        };
        rdb.SourceKeyBindings.Add(new PropertyBinding { SourceColumnName = "ParentId", TargetPropertyId = "1001" });
        rdb.TargetKeyBindings.Add(new PropertyBinding { SourceColumnName = "ChildId", TargetPropertyId = "2001" });

        relType.AddDataBinding(rdb);

        Assert.That(relType.DataBindings, Has.Count.EqualTo(1));
        Assert.That(relType.DataBindings[0].SourceKeyBindings, Has.Count.EqualTo(1));
        Assert.That(relType.DataBindings[0].TargetKeyBindings, Has.Count.EqualTo(1));
    }

    [Test]
    public void EntityType_SetEntityKey_Sets_EntityIdParts()
    {
        var entityType = new EntityType { Id = 100, Name = "Pump" };
        entityType.AddProperty(new EntityTypeProperty { Id = 1001, Name = "PumpId" });
        entityType.AddProperty(new EntityTypeProperty { Id = 1002, Name = "PlantId" });

        entityType.SetEntityKey(1001, 1002);

        Assert.That(entityType.EntityIdParts, Has.Count.EqualTo(2));
        Assert.That(entityType.EntityIdParts[0], Is.EqualTo(1001));
        Assert.That(entityType.EntityIdParts[1], Is.EqualTo(1002));
    }

    [Test]
    public void EntityType_SetEntityKey_From_Properties_Sets_EntityIdParts()
    {
        var entityType = new EntityType { Id = 100, Name = "Pump" };
        var property1 = new EntityTypeProperty { Id = 1001, Name = "PumpId" };
        var property2 = new EntityTypeProperty { Id = 1002, Name = "PlantId" };

        entityType.AddProperty(property1);
        entityType.AddTimeSeriesProperty(property2);

        entityType.SetEntityKey(new[] { property1, property2 });

        Assert.That(entityType.EntityIdParts, Has.Count.EqualTo(2));
        Assert.That(entityType.EntityIdParts[0], Is.EqualTo(1001));
        Assert.That(entityType.EntityIdParts[1], Is.EqualTo(1002));
    }

    [Test]
    public void EntityType_SetEntityKey_Throws_When_PropertyId_Does_Not_Exist()
    {
        var entityType = new EntityType { Id = 100, Name = "Pump" };
        entityType.AddProperty(new EntityTypeProperty { Id = 1001, Name = "PumpId" });

        ArgumentException? exception = Assert.Throws<ArgumentException>(() => entityType.SetEntityKey(1001, 9999));

        Assert.That(exception!.ParamName, Is.EqualTo("propertyIds"));
    }

    [Test]
    public void EntityType_SetEntityKey_From_Properties_Throws_When_PropertyId_Does_Not_Exist()
    {
        var entityType = new EntityType { Id = 100, Name = "Pump" };
        var property1 = new EntityTypeProperty { Id = 1001, Name = "PumpId" };
        var missingProperty = new EntityTypeProperty { Id = 9999, Name = "Missing" };

        entityType.AddProperty(property1);

        ArgumentException? exception = Assert.Throws<ArgumentException>(() => entityType.SetEntityKey(new[] { property1, missingProperty }));

        Assert.That(exception!.ParamName, Is.EqualTo("propertyIds"));
    }

    [Test]
    public void EntityType_Defaults_Namespace_And_NamespaceType()
    {
        var entityType = new EntityType();

        Assert.That(entityType.Namespace, Is.EqualTo("usertypes"));
        Assert.That(entityType.NamespaceType, Is.EqualTo("Custom"));
        Assert.That(entityType.Visibility, Is.EqualTo("Visible"));
    }

    [Test]
    public void Can_Remove_EntityType_From_Collection()
    {
        var definition = new OntologyModel();
        var et1 = new EntityType { Id = 100, Name = "Pump" };
        var et2 = new EntityType { Id = 101, Name = "Valve" };

        definition.AddEntityType(et1);
        definition.AddEntityType(et2);
        _ = definition.EntityTypes.Remove(et1);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0].Name, Is.EqualTo("Valve"));
    }

    [Test]
    public void EntityType_AddProperty_Throws_On_Null()
    {
        var entityType = new EntityType();
        _ = Assert.Throws<ArgumentNullException>(() => entityType.AddProperty(null!));
    }

    [Test]
    public void EntityType_AddTimeSeriesProperty_Throws_On_Null()
    {
        var entityType = new EntityType();
        _ = Assert.Throws<ArgumentNullException>(() => entityType.AddTimeSeriesProperty(null!));
    }

    [Test]
    public void EntityType_AddDataBinding_Throws_On_Null()
    {
        var entityType = new EntityType();
        _ = Assert.Throws<ArgumentNullException>(() => entityType.AddDataBinding(null!));
    }

    [Test]
    public void RelationshipType_AddDataBinding_Throws_On_Null()
    {
        var relType = new RelationshipType();
        _ = Assert.Throws<ArgumentNullException>(() => relType.AddDataBinding(null!));
    }

    [Test]
    public void RelationshipType_Defaults_Namespace_And_NamespaceType()
    {
        var relType = new RelationshipType();

        Assert.That(relType.Namespace, Is.EqualTo("usertypes"));
        Assert.That(relType.NamespaceType, Is.EqualTo("Custom"));
    }
}
