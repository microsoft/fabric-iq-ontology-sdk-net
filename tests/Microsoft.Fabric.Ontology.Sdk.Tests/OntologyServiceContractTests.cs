// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyServiceContractTests
{
    [Test]
    public void Service_Profile_RoundTrips_Recursive_Types_And_Inherited_Metadata()
    {
        OntologyModel model = OntologyContractFixture.CreateServiceProfile();
        JsonObject json = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject reusable = (JsonObject)json["model"]!["reusableProperties"]![0]!;
        Assert.That(reusable["annotations"], Has.Count.EqualTo(1));
        Assert.That(reusable["synonyms"], Has.Count.EqualTo(1));
        OntologyEntity truck = model.Entities[1];
        Assert.That(truck.Properties.Single(property => property.Name == "LocationHistory").ComplexDataType,
            Is.TypeOf<OntologyTimeSeriesDataType>());
        Assert.That(model.Metrics.OfType<OntologyEnrichmentMetric>().All(metric => metric.Name is null && metric.BackingMeasure is not null), Is.True);
        Assert.That(truck.BaseEntityType, Is.EqualTo("Vehicle"));
        Assert.That(truck.OverriddenMetadataFields, Does.Contain("description"));
        OntologyEntityProperty owner = truck.Properties.Single(property => property.Name == "Owner");
        Assert.That(owner.Redefines!.Entity, Is.EqualTo("Vehicle"));
        Assert.That(owner.Redefines.Property, Is.EqualTo("Owner"));
        Assert.That(owner.OverriddenMetadataFields, Does.Contain("description"));
        Assert.That(model.Rules[0].Namespace, Is.EqualTo("urn:fleet"));
        Assert.That(model.Metrics.Last().FormatStringDefinition!.Expression, Is.EqualTo("\"0.00\""));
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model))), Is.True);
    }

    [Test]
    public void Metric_Backing_Measure_Uses_Required_Table_And_Measure_Wire_Fields()
    {
        var table = new OntologyTable
        {
            Name = "Sales",
            Measures = { new OntologyMeasure { Name = "YTD" } }
        };
        var metric = new OntologyEnrichmentMetric
        {
            BackingMeasure = new OntologyMeasureReference(table, table.Measures[0]),
            Synonyms = { "Year to Date Revenue" }
        };

        JsonObject json = metric.ToJsonObject();
        Assert.Multiple(() =>
        {
            Assert.That(json["backingMeasure"]!["measure"]!.GetValue<string>(), Is.EqualTo("YTD"));
            Assert.That(json["backingMeasure"]!["table"]!.GetValue<string>(), Is.EqualTo("Sales"));
            Assert.That(((JsonObject)json["backingMeasure"]!).ContainsKey("name"), Is.False);
            Assert.That(json.ContainsKey("backingTable"), Is.False);
        });
    }

    [Test]
    public void Unsupported_Wire_Alternatives_Are_Not_Typed_Authoring_Properties()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(OntologyMetric).GetProperty("BackingTable"), Is.Null);
            Assert.That(typeof(OntologyMeasureReference).GetProperty("Name"), Is.Null);
            Assert.That(typeof(OntologyEntity).GetProperty("DisplayNameProperty"), Is.Null);
            Assert.That(typeof(OntologyEntity).GetProperty("DisplayNamePropertyQualifiedName"), Is.Null);
            Assert.That(typeof(OntologyMeasure).GetProperty("FormatStringDefinition"), Is.Null);
            Assert.That(typeof(OntologyMetric).GetProperty("FormatStringDefinition")!.CanWrite, Is.True);
            Assert.That(typeof(OntologyModel).GetProperty("Name")!.CanWrite, Is.False);
        });
    }

    [Test]
    public void Unsupported_Wire_Fields_Remain_Opaque_During_Local_Editing()
    {
        const string json = """
            {"name":"Server name","compatibilityLevel":1000000,"model":{
            "entities":[{"name":"E","displayNameProperty":"Title"}],
            "tables":[{"name":"Sales","measures":[{"name":"YTD","expression":"1","formatStringDefinition":{"expression":"\"0.0\""}}]}],
            "metrics":[{"type":"enrichment","backingTable":"Sales","backingMeasure":{"name":"YTD"}}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Name, Is.EqualTo("Server name"));
        Assert.That(OntologyModelSerializer.Serialize(model.DeepClone()), Is.EqualTo(
            JsonNode.Parse(json)!.ToJsonString(JsonNodeBackedModel.JsonOptions)));

        model.Entities[0].Description = "Edited";
        model.Tables[0].Measures[0].Expression = "2";
        model.Metrics[0].Synonyms.Add("Revenue");
        JsonObject serialized = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.Multiple(() =>
        {
            Assert.That(serialized["name"]!.GetValue<string>(), Is.EqualTo("Server name"));
            Assert.That(serialized["model"]!["entities"]![0]!["displayNameProperty"]!.GetValue<string>(), Is.EqualTo("Title"));
            Assert.That(serialized["model"]!["tables"]![0]!["measures"]![0]!["formatStringDefinition"]!["expression"]!.GetValue<string>(), Is.EqualTo("\"0.0\""));
            Assert.That(serialized["model"]!["metrics"]![0]!["backingTable"]!.GetValue<string>(), Is.EqualTo("Sales"));
            Assert.That(serialized["model"]!["metrics"]![0]!["backingMeasure"]!["name"]!.GetValue<string>(), Is.EqualTo("YTD"));
        });
    }

    [Test]
    public void Projected_Metric_With_Measure_Backing_RoundTrips()
    {
        var model = new OntologyModel();
        model.Tables.Add(new OntologyTable
        {
            Name = "T",
            Measures = { new OntologyMeasure { Name = "Src", Expression = "1", LineageTag = "source" } }
        });
        model.Metrics.Add(new OntologyProjectedMetric
        {
            Name = "Src",
            SourceLineageTag = "source",
            BackingMeasure = new OntologyMeasureReference { Table = "T", Measure = "Src" },
            Synonyms = { "Revenue" }
        });
        Assert.That(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Metrics[0], Is.TypeOf<OntologyProjectedMetric>());
    }

    [Test]
    public void Projected_Metric_Synonyms_Are_Editable()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"compatibilityLevel":1000000,"model":{
            "tables":[{"name":"T","measures":[{"name":"Src","expression":"1","lineageTag":"source"}]}],
            "metrics":[{"type":"projected","name":"Src","sourceLineageTag":"source",
            "backingMeasure":{"table":"T","measure":"Src"},"synonyms":["Original"]}]}}
            """);
        model.Metrics[0].Synonyms.Add("Revenue");
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        Assert.That(reparsed.Metrics[0].Synonyms.Last(), Is.EqualTo("Revenue"));
    }

    [Test]
    public void Explicit_Split_Metric_Name_Fields_Are_Opaque_Until_The_Name_Is_Edited()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"compatibilityLevel":1000000,"model":{"metrics":[{
            "type":"explicit","name":"ops#M","namespace":"ops","displayName":"M",
            "dataType":"double","future":null}]}}
            """);
        model.Description = "Unrelated edit";
        JsonObject preserved = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(((JsonObject)preserved["model"]!["metrics"]![0]!).ContainsKey("namespace"), Is.True);
        OntologyMetric metric = model.Metrics[0];
        Assert.That(metric.QualifiedName, Is.EqualTo(new OntologyQualifiedName("ops", "M")));
        metric.Name = metric.Name;
        JsonObject edited = (JsonObject)OntologyModelSerializer.SerializeToJsonObject(model)["model"]!["metrics"]![0]!;
        Assert.That(edited.ContainsKey("namespace"), Is.False);
        Assert.That(edited.ContainsKey("displayName"), Is.False);
        Assert.That(edited.ContainsKey("future"), Is.True);
        Assert.That(edited["future"], Is.Null);
    }

    [Test]
    public void Metric_SourceLineageTag_Has_A_Typed_Writing_Path()
    {
        var property = typeof(OntologyMetric).GetProperty("SourceLineageTag")!;
        Assert.That(property.CanWrite, Is.True);
        var metric = new OntologyExplicitMetric { Name = "M" };
        property.SetValue(metric, "source-lineage");
        Assert.That(metric.ToJsonObject()["sourceLineageTag"]!.GetValue<string>(), Is.EqualTo("source-lineage"));
    }

    [Test]
    public void Entity_Partition_With_Only_ExpressionSource_RoundTrips()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"compatibilityLevel":1000000,"model":{
            "expressions":[{"name":"DirectQuery","kind":"m","expression":"let S = Sql.Database(\"s\",\"db\") in S"}],
            "tables":[{"name":"Orders","partitions":[{"name":"Orders-partition",
            "source":{"type":"entity","expressionSource":"DirectQuery"}}]}]}}
            """);
        var source = (OntologyEntityPartitionSource)model.Tables[0].Partitions[0].Source!;
        Assert.That(source.EntityName, Is.Null);
        Assert.That(source.ExpressionSource, Is.EqualTo("DirectQuery"));
        source.SchemaName = "dbo";
        Assert.DoesNotThrow(() => OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)));
    }
}
