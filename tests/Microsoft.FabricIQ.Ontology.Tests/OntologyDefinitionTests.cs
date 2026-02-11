// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.FabricIQ.Ontology.Models;

namespace Microsoft.FabricIQ.Ontology.Tests;

[TestFixture]
public class OntologyDefinitionTests
{
    [Test]
    public void EntityTypes_Collection_Is_Mutable()
    {
        var definition = new OntologyDefinition();

        var entityType = new EntityType { Id = "et1", DisplayName = "Pump" };
        definition.EntityTypes.Add(entityType);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0].DisplayName, Is.EqualTo("Pump"));
    }

    [Test]
    public void RelationshipTypes_Collection_Is_Mutable()
    {
        var definition = new OntologyDefinition();

        var rt = new RelationshipType
        {
            Id = "rt1",
            DisplayName = "ConnectedTo",
            SourceEntityTypeId = "et1",
            TargetEntityTypeId = "et2"
        };
        definition.RelationshipTypes.Add(rt);

        Assert.That(definition.RelationshipTypes, Has.Count.EqualTo(1));
        Assert.That(definition.RelationshipTypes[0].SourceEntityTypeId, Is.EqualTo("et1"));
    }

    [Test]
    public void Bindings_Collection_Is_Mutable()
    {
        var definition = new OntologyDefinition();

        var binding = new Binding
        {
            Id = "b1",
            DisplayName = "PumpBinding",
            TargetTypeId = "et1",
            DataSourceId = "lakehouse-table-1"
        };
        definition.Bindings.Add(binding);

        Assert.That(definition.Bindings, Has.Count.EqualTo(1));
        Assert.That(definition.Bindings[0].DataSourceId, Is.EqualTo("lakehouse-table-1"));
    }

    [Test]
    public void AddEntityType_Adds_To_Collection()
    {
        var definition = new OntologyDefinition();
        var entityType = new EntityType { DisplayName = "Valve" };

        definition.AddEntityType(entityType);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0], Is.SameAs(entityType));
    }

    [Test]
    public void AddEntityType_Throws_On_Null()
    {
        var definition = new OntologyDefinition();

        Assert.Throws<ArgumentNullException>(() => definition.AddEntityType(null!));
    }

    [Test]
    public void AddRelationshipType_Adds_To_Collection()
    {
        var definition = new OntologyDefinition();
        var rt = new RelationshipType { DisplayName = "Contains" };

        definition.AddRelationshipType(rt);

        Assert.That(definition.RelationshipTypes, Has.Count.EqualTo(1));
        Assert.That(definition.RelationshipTypes[0], Is.SameAs(rt));
    }

    [Test]
    public void AddRelationshipType_Throws_On_Null()
    {
        var definition = new OntologyDefinition();

        Assert.Throws<ArgumentNullException>(() => definition.AddRelationshipType(null!));
    }

    [Test]
    public void AddBinding_Adds_To_Collection()
    {
        var definition = new OntologyDefinition();
        var binding = new Binding { DisplayName = "SensorBinding" };

        definition.AddBinding(binding);

        Assert.That(definition.Bindings, Has.Count.EqualTo(1));
        Assert.That(definition.Bindings[0], Is.SameAs(binding));
    }

    [Test]
    public void AddBinding_Throws_On_Null()
    {
        var definition = new OntologyDefinition();

        Assert.Throws<ArgumentNullException>(() => definition.AddBinding(null!));
    }

    [Test]
    public void EntityType_Properties_Collection_Is_Mutable()
    {
        var entityType = new EntityType { DisplayName = "Pump" };
        entityType.Properties.Add(new PropertyDefinition
        {
            Name = "flowRate",
            DisplayName = "Flow Rate",
            DataType = "double",
            IsRequired = true
        });

        Assert.That(entityType.Properties, Has.Count.EqualTo(1));
        Assert.That(entityType.Properties[0].Name, Is.EqualTo("flowRate"));
        Assert.That(entityType.Properties[0].IsRequired, Is.True);
    }

    [Test]
    public void Can_Remove_EntityType_From_Collection()
    {
        var definition = new OntologyDefinition();
        var et1 = new EntityType { Id = "et1", DisplayName = "Pump" };
        var et2 = new EntityType { Id = "et2", DisplayName = "Valve" };

        definition.AddEntityType(et1);
        definition.AddEntityType(et2);
        definition.EntityTypes.Remove(et1);

        Assert.That(definition.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(definition.EntityTypes[0].DisplayName, Is.EqualTo("Valve"));
    }
}
