// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Reflection;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyIdGeneratorTests
{
    [Test]
    public void NextEntityTypeId_Returns_Positive_48Bit_Value()
    {
        for (int i = 0; i < 20; i++)
        {
            long id = OntologyIdGenerator.NextEntityTypeId();

            Assert.That(id, Is.GreaterThan(10000));
            Assert.That((ulong)id, Is.LessThanOrEqualTo(0xFFFFFFFFFFFF));
        }
    }

    [Test]
    public void NextRelationshipTypeId_Returns_Positive_Value()
    {
        for (int i = 0; i < 20; i++)
        {
            long id = OntologyIdGenerator.NextRelationshipTypeId();
            Assert.That(id, Is.GreaterThan(100000));
        }
    }

    [Test]
    public void NextPropertyId_Returns_Positive_Value()
    {
        for (int i = 0; i < 20; i++)
        {
            long id = OntologyIdGenerator.NextPropertyId();
            Assert.That(id, Is.GreaterThan(0));
        }
    }

    [Test]
    public void EntityType_Default_Id_Is_48Bit_Positive()
    {
        var entityType = new EntityType();

        Assert.That(entityType.Id, Is.GreaterThan(0));
        Assert.That((ulong)entityType.Id, Is.LessThanOrEqualTo(0xFFFFFFFFFFFF));
    }

    [Test]
    public void GenerateEntityTypeIdWithMinLimit_Throws_When_MinLimit_Is_Too_High()
    {
        MethodInfo method = typeof(OntologyIdGenerator)
            .GetMethod("GenerateEntityTypeIdWithMinLimit", BindingFlags.NonPublic | BindingFlags.Static)!;

        TargetInvocationException? exception = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, [ulong.MaxValue]));

        Assert.That(exception!.InnerException, Is.TypeOf<InvalidOperationException>());
        Assert.That(exception.InnerException!.Message, Is.EqualTo("Failed to generate unique entity type id."));
    }

    [Test]
    public void GenerateRelationshipTypeIdWithMinLimit_Throws_When_MinLimit_Is_Too_High()
    {
        MethodInfo method = typeof(OntologyIdGenerator)
            .GetMethod("GenerateRelationshipTypeIdWithMinLimit", BindingFlags.NonPublic | BindingFlags.Static)!;

        TargetInvocationException? exception = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, [long.MaxValue]));

        Assert.That(exception!.InnerException, Is.TypeOf<InvalidOperationException>());
        Assert.That(exception.InnerException!.Message, Is.EqualTo("Failed to generate unique relationship type id."));
    }

    [Test]
    public void GeneratePositiveRandomLong_Returns_Positive_Value()
    {
        MethodInfo method = typeof(OntologyIdGenerator)
            .GetMethod("GeneratePositiveRandomLong", BindingFlags.NonPublic | BindingFlags.Static)!;

        long value = (long)method.Invoke(null, null)!;
        Assert.That(value, Is.GreaterThan(0));
    }

    [Test]
    public void NextUInt32_Returns_Within_32Bit_Range()
    {
        MethodInfo method = typeof(OntologyIdGenerator)
            .GetMethod("NextUInt32", BindingFlags.NonPublic | BindingFlags.Static)!;

        long value = (long)method.Invoke(null, null)!;

        Assert.That(value, Is.GreaterThanOrEqualTo(0));
        Assert.That(value, Is.LessThanOrEqualTo(uint.MaxValue));
    }
}
