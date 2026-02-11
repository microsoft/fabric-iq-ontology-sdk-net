// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.FabricIQ.Ontology.Models;

namespace Microsoft.FabricIQ.Ontology.Tests;

[TestFixture]
public class OntologyModelFactoryTests
{
    [Test]
    public void EntityType_Creates_Instance_With_All_Properties()
    {
        var properties = new[]
        {
            OntologyModelFactory.PropertyDefinition(name: "temp", dataType: "double")
        };

        EntityType result = OntologyModelFactory.EntityType(
            id: "et1",
            displayName: "Sensor",
            description: "A temperature sensor",
            extendsEntityTypeId: "et-base",
            properties: properties);

        Assert.That(result.Id, Is.EqualTo("et1"));
        Assert.That(result.DisplayName, Is.EqualTo("Sensor"));
        Assert.That(result.Description, Is.EqualTo("A temperature sensor"));
        Assert.That(result.ExtendsEntityTypeId, Is.EqualTo("et-base"));
        Assert.That(result.Properties, Has.Count.EqualTo(1));
        Assert.That(result.Properties[0].Name, Is.EqualTo("temp"));
    }

    [Test]
    public void EntityType_Creates_Instance_With_Defaults()
    {
        EntityType result = OntologyModelFactory.EntityType();

        Assert.That(result.Id, Is.Null);
        Assert.That(result.DisplayName, Is.Null);
        Assert.That(result.Properties, Is.Empty);
    }

    [Test]
    public void RelationshipType_Creates_Instance_With_All_Properties()
    {
        RelationshipType result = OntologyModelFactory.RelationshipType(
            id: "rt1",
            displayName: "ConnectedTo",
            description: "Physical connection",
            sourceEntityTypeId: "et1",
            targetEntityTypeId: "et2");

        Assert.That(result.Id, Is.EqualTo("rt1"));
        Assert.That(result.DisplayName, Is.EqualTo("ConnectedTo"));
        Assert.That(result.SourceEntityTypeId, Is.EqualTo("et1"));
        Assert.That(result.TargetEntityTypeId, Is.EqualTo("et2"));
    }

    [Test]
    public void Binding_Creates_Instance_With_PropertyMappings()
    {
        var mappings = new[]
        {
            OntologyModelFactory.PropertyMapping(propertyName: "temp", sourceColumnName: "temperature_c")
        };

        Binding result = OntologyModelFactory.Binding(
            id: "b1",
            displayName: "SensorBinding",
            targetTypeId: "et1",
            dataSourceId: "lakehouse-1",
            propertyMappings: mappings);

        Assert.That(result.Id, Is.EqualTo("b1"));
        Assert.That(result.TargetTypeId, Is.EqualTo("et1"));
        Assert.That(result.PropertyMappings, Has.Count.EqualTo(1));
        Assert.That(result.PropertyMappings[0].SourceColumnName, Is.EqualTo("temperature_c"));
    }

    [Test]
    public void PropertyDefinition_Creates_Instance_With_All_Properties()
    {
        PropertyDefinition result = OntologyModelFactory.PropertyDefinition(
            name: "pressure",
            displayName: "Pressure",
            description: "Pressure in PSI",
            dataType: "double",
            isRequired: true);

        Assert.That(result.Name, Is.EqualTo("pressure"));
        Assert.That(result.DisplayName, Is.EqualTo("Pressure"));
        Assert.That(result.DataType, Is.EqualTo("double"));
        Assert.That(result.IsRequired, Is.True);
    }

    [Test]
    public void OntologyDefinition_Creates_Instance_With_Collections()
    {
        var entityTypes = new[] { OntologyModelFactory.EntityType(id: "et1") };
        var relationshipTypes = new[] { OntologyModelFactory.RelationshipType(id: "rt1") };
        var bindings = new[] { OntologyModelFactory.Binding(id: "b1") };

        OntologyDefinition result = OntologyModelFactory.OntologyDefinition(
            id: "ont1",
            displayName: "Test Ontology",
            description: "A test ontology",
            entityTypes: entityTypes,
            relationshipTypes: relationshipTypes,
            bindings: bindings);

        Assert.That(result.Id, Is.EqualTo("ont1"));
        Assert.That(result.DisplayName, Is.EqualTo("Test Ontology"));
        Assert.That(result.EntityTypes, Has.Count.EqualTo(1));
        Assert.That(result.RelationshipTypes, Has.Count.EqualTo(1));
        Assert.That(result.Bindings, Has.Count.EqualTo(1));
    }
}
