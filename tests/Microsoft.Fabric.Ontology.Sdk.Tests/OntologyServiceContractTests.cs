// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyServiceContractTests
{
    [Test]
    public void Service_Profile_RoundTrips_Without_Optional_Extended_Fields()
    {
        OntologyModel model = OntologyContractFixture.CreateServiceProfile();
        JsonObject json = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject reusable = (JsonObject)json["model"]!["reusableProperties"]![0]!;
        Assert.That(reusable.ContainsKey("annotations"), Is.False);
        Assert.That(reusable.ContainsKey("synonyms"), Is.False);
        Assert.That(model.Entities.SelectMany(entity => entity.Properties).All(property => property.ComplexDataType is null), Is.True);
        Assert.That(model.Tables.SelectMany(table => table.Measures).All(measure => measure.FormatStringDefinition is null), Is.True);
        Assert.That(model.Metrics.OfType<OntologyEnrichmentMetric>().All(metric => metric.Name is null && metric.BackingMeasure is not null), Is.True);
        Assert.That(model.Entities.All(entity => entity.BaseEntityType is null && entity.OverriddenMetadataFields.Count == 0), Is.True);
        Assert.That(model.Entities.SelectMany(entity => entity.Properties)
            .All(property => property.Redefines is null && property.OverriddenMetadataFields.Count == 0), Is.True);
        Assert.That(model.Rules.All(rule => rule.Namespace == OntologyQualifiedName.DefaultNamespace), Is.True);
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model))), Is.True);
    }

    [Test]
    public void Metric_Backing_Measure_Name_And_Table_Have_A_Typed_Writing_Path()
    {
        var metric = new OntologyEnrichmentMetric
        {
            BackingMeasure = new OntologyMeasureReference { Name = "YTD" },
            BackingTable = "Sales",
            Synonyms = { "Year to Date Revenue" }
        };

        JsonObject json = metric.ToJsonObject();
        Assert.Multiple(() =>
        {
            Assert.That(json["backingMeasure"]!["name"]!.GetValue<string>(), Is.EqualTo("YTD"));
            Assert.That(json["backingTable"]!.GetValue<string>(), Is.EqualTo("Sales"));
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
