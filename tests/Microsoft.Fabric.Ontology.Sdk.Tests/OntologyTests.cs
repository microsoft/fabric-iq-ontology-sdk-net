// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Models;
using OntologyModel = Microsoft.Fabric.Ontology.Sdk.Models.Ontology;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyTests
{
    [Test]
    public void Tables_Collection_Is_Mutable()
    {
        var definition = new OntologyModel();

        var table = new OntologyTable { Name = "Pumps" };
        definition.Tables.Add(table);

        Assert.That(definition.Tables, Has.Count.EqualTo(1));
        Assert.That(definition.Tables[0].Name, Is.EqualTo("Pumps"));
    }

    [Test]
    public void Entities_Collection_Is_Mutable()
    {
        var definition = new OntologyModel();

        var entity = new OntologyEntity { Name = "Pump", BackingTable = "Pumps" };
        definition.Entities.Add(entity);

        Assert.That(definition.Entities, Has.Count.EqualTo(1));
        Assert.That(definition.Entities[0].BackingTable, Is.EqualTo("Pumps"));
    }

    [Test]
    public void Relationships_Collection_Is_Mutable()
    {
        var definition = new OntologyModel();

        var relationship = new OntologyRelationship
        {
            Name = "PumpToPlant",
            FromTable = "Pumps",
            FromColumn = "PlantId",
            ToTable = "Plants",
            ToColumn = "Id",
        };
        definition.Relationships.Add(relationship);

        Assert.That(definition.Relationships, Has.Count.EqualTo(1));
        Assert.That(definition.Relationships[0].FromTable, Is.EqualTo("Pumps"));
    }

    [Test]
    public void AddEntity_Adds_To_Collection()
    {
        var definition = new OntologyModel();
        var entity = new OntologyEntity { Name = "Valve" };

        definition.AddEntity(entity);

        Assert.That(definition.Entities, Has.Count.EqualTo(1));
        Assert.That(definition.Entities[0], Is.SameAs(entity));
    }

    [Test]
    public void AddEntity_Throws_On_Null()
    {
        var definition = new OntologyModel();

        _ = Assert.Throws<ArgumentNullException>(() => definition.AddEntity(null!));
    }

    [Test]
    public void AddTable_Throws_On_Null()
    {
        var definition = new OntologyModel();

        _ = Assert.Throws<ArgumentNullException>(() => definition.AddTable(null!));
    }

    [Test]
    public void AddRelationship_Throws_On_Null()
    {
        var definition = new OntologyModel();

        _ = Assert.Throws<ArgumentNullException>(() => definition.AddRelationship(null!));
    }

    [Test]
    public void Table_Columns_And_Partitions_Are_Mutable()
    {
        var table = new OntologyTable { Name = "Pumps" };
        table.AddColumn(new OntologyColumn { Name = "FlowRate", DataType = "double" });
        table.AddPartition(new OntologyPartition { Name = "p", SourceExpression = "let Source = 1 in Source" });

        Assert.That(table.Columns, Has.Count.EqualTo(1));
        Assert.That(table.Columns[0].DataType, Is.EqualTo("double"));
        Assert.That(table.Partitions, Has.Count.EqualTo(1));
        Assert.That(table.Partitions[0].SourceType, Is.EqualTo("m"));
    }

    [Test]
    public void Entity_Properties_And_Key_Are_Mutable()
    {
        var entity = new OntologyEntity { Name = "Pump", BackingTable = "Pumps" };
        entity.AddProperty(new OntologyEntityProperty
        {
            Name = "FlowRate",
            DataType = "double",
            BackingColumn = new OntologyColumnReference { Table = "Pumps", Column = "FlowRate" },
        });
        entity.KeyProperties.Add("PumpId");
        entity.DisplayNameProperty = "Name";

        Assert.That(entity.Properties, Has.Count.EqualTo(1));
        Assert.That(entity.Properties[0].BackingColumn!.Column, Is.EqualTo("FlowRate"));
        Assert.That(entity.KeyProperties, Has.Count.EqualTo(1));
        Assert.That(entity.DisplayNameProperty, Is.EqualTo("Name"));
    }

    [Test]
    public void Entity_AddProperty_Throws_On_Null()
    {
        var entity = new OntologyEntity();
        _ = Assert.Throws<ArgumentNullException>(() => entity.AddProperty(null!));
    }

    [Test]
    public void Table_AddColumn_Throws_On_Null()
    {
        var table = new OntologyTable();
        _ = Assert.Throws<ArgumentNullException>(() => table.AddColumn(null!));
    }

    [Test]
    public void Table_AddPartition_Throws_On_Null()
    {
        var table = new OntologyTable();
        _ = Assert.Throws<ArgumentNullException>(() => table.AddPartition(null!));
    }

    [Test]
    public void Can_Remove_Entity_From_Collection()
    {
        var definition = new OntologyModel();
        var e1 = new OntologyEntity { Name = "Pump" };
        var e2 = new OntologyEntity { Name = "Valve" };

        definition.AddEntity(e1);
        definition.AddEntity(e2);
        _ = definition.Entities.Remove(e1);

        Assert.That(definition.Entities, Has.Count.EqualTo(1));
        Assert.That(definition.Entities[0].Name, Is.EqualTo("Valve"));
    }
}
