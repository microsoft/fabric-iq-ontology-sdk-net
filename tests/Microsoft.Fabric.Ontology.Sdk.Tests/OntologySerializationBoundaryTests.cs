// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologySerializationBoundaryTests
{
    [TestCase("""{"model":{"entities":[{},{"name":null},{"name":42},{"name":"bad%"},{"name":"E"},{"name":"E"},false]}}""")]
    [TestCase("""{"compatibilityLevel":"future","model":{"entities":[{"name":"E"}],"rules":[{}],"metrics":[{}]}}""")]
    [TestCase("""{"compatibilityLevel":1200,"model":{"annotations":[{},{"name":"a","value":null}],"tables":[{}]}}""")]
    [TestCase("""{"compatibilityLevel":null,"model":{"relationships":[{"type":"multiColumn","fromColumns":["x"],"toColumns":["x"]}]}}""")]
    [TestCase("""{"model":{"entities":[{"name":"E","properties":[{"backingConfiguration":{"type":"struct","fields":[]}}]}]}}""")]
    [TestCase("""{"model":{"entities":[{"name":"E","properties":[{"backingConfiguration":{"type":"timeSeries","valueColumn":{},"valueBackingConfiguration":{}}}]}]}}""")]
    [TestCase("""{"model":{"entities":[{"name":"E","resourceLinks":[{"type":"FabricItem","item":{"type":"Direct","workspaceId":"bad"}}]}]}}""")]
    [TestCase("""{"model":{"entities":{"future":true},"rules":null,"tables":[42,null,[]]}}""")]
    [TestCase("""{"compatibilityLevel":2147483648,"model":42,"future":null}""")]
    public void General_Codecs_Preserve_Incomplete_And_Future_Service_Documents(string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
        Assert.That(OntologyModelSerializer.Serialize(model.DeepClone()), Is.EqualTo(json));
        Assert.That(Encoding.UTF8.GetString(OntologyModelSerializer.SerializeToUtf8Bytes(model)), Is.EqualTo(json));
        using var stream = new MemoryStream();
        OntologyModelSerializer.Serialize(stream, model);
        Assert.That(Encoding.UTF8.GetString(stream.ToArray()), Is.EqualTo(json));
        stream.Position = 0;
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(stream)), Is.EqualTo(json));
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(OntologyModelSerializer.SerializeToJsonObject(model))), Is.EqualTo(json));

        using JsonDocument document = JsonDocument.Parse(json);
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(document)), Is.EqualTo(json));
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(document.RootElement)), Is.EqualTo(json));
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.SerializeNormalized(model))), Is.True);
    }

    [Test]
    public void Every_Entity_Object_Remains_Visible_Regardless_Of_Its_Name()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"model":{"entities":[{},{"name":null},{"name":7},{"name":"bad%"},{"name":"E"},42]}}""");
        Assert.That(model.Entities, Has.Count.EqualTo(5));
        Assert.That(model.Entities.Take(3).All(entity => entity.Name is null), Is.True);
        Assert.That(model.Entities.Take(3).All(entity => entity.QualifiedName is null), Is.True);
        Assert.That(model.Entities.Take(3).All(entity => entity.Namespace is null && entity.DisplayName is null), Is.True);
        Assert.That(model.Entities[3].DisplayName, Is.EqualTo("bad%"));
        model.Entities[0].Description = "Visible and editable";
        Assert.That(OntologyModelSerializer.SerializeToJsonObject(model)["model"]!["entities"]![0]!["description"]!.GetValue<string>(),
            Is.EqualTo("Visible and editable"));
    }

    [Test]
    public void Qualified_Name_Views_Are_Safe_For_Default_And_Malformed_Content()
    {
        Assert.That(default(OntologyQualifiedName).ToString(), Is.Empty);
        var entity = new OntologyEntity { Name = "" };
        Assert.That(entity.QualifiedName, Is.Null);
        entity.KeyProperties.Add("");
        entity.KeyProperties.Add("Valid");
        Assert.That(entity.KeyPropertyQualifiedNames[0].IsEmpty, Is.True);
        Assert.That(entity.KeyPropertyQualifiedNames[1].DisplayName, Is.EqualTo("Valid"));
        var relationship = new OntologyEntityRelationship { FromEntity = null, ToEntity = "" };
        Assert.That(relationship.FromEntityQualifiedName, Is.Null);
        Assert.That(relationship.ToEntityQualifiedName, Is.Null);
        var rule = new OntologyRule { Name = "" };
        Assert.That(rule.Namespace, Is.Null);
        var metric = new OntologyExplicitMetric { Name = "" };
        Assert.That(metric.DisplayName, Is.Null);
    }

    [TestCase("""{"name":"","namespace":"","displayName":""}""")]
    [TestCase("""{"name":null,"namespace":{},"displayName":[]}""")]
    [TestCase("""{"name":{},"namespace":null,"displayName":null}""")]
    public void Malformed_Derived_Fields_Do_Not_Make_Entity_Getters_Throw(string entityJson)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize($$$"""{"model":{"entities":[{{{entityJson}}}]}}""");
        OntologyEntity entity = model.Entities[0];
        Assert.That(entity.QualifiedName, Is.Null);
        Assert.That(entity.Namespace, Is.Null);
        Assert.That(entity.DisplayName, Is.Null);
        Assert.That(entity.ToJsonObject().ToJsonString(), Is.EqualTo(entityJson));
    }

    [TestCase("""{"compatibilityLevel":1700,"model":42}""")]
    [TestCase("""{"compatibilityLevel":1700,"model":{"entities":{"unknown":true}}}""")]
    public void A_Collection_Edit_Cannot_Replace_An_Unrepresentable_Owned_Shape(string json)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities, Is.Empty);
        Assert.Throws<InvalidOperationException>(() => model.Entities.Add(new OntologyEntity { Name = "E" }));
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(json));
    }

    [Test]
    public void Incomplete_Objects_And_Single_Column_Multi_Joins_Can_Be_Authored_And_Serialized()
    {
        var model = new OntologyModel();
        model.Entities.Add(new OntologyEntity());
        model.Entities.Add(new OntologyEntity { Name = "E" });
        model.Entities.Add(new OntologyEntity { Name = "E" });
        model.Rules.Add(new OntologyRule());
        model.Annotations.Add(new OntologyAnnotation());
        model.Relationships.Add(new OntologyMultiColumnRelationship
        {
            FromColumns = { "A" },
            ToColumns = { "B" }
        });
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(model));
        model.Entities[1].Name = null;
        Assert.That(model.Entities, Has.Count.EqualTo(3));
        Assert.DoesNotThrow(() => OntologyModelSerializer.SerializeNormalized(model));
    }
}
