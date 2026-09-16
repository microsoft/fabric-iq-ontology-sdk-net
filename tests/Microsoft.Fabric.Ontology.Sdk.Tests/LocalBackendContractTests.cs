// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class LocalBackendContractTests
{
    [Test]
    public void Every_Local_WholeDefinition_Dto_Member_Has_An_Inventory_Mapping()
    {
        JsonObject inventory = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(
            TestContext.CurrentContext.TestDirectory, "Fixtures", "schema-coverage.json")))!;
        var objects = ((JsonArray)inventory["objects"]!).OfType<JsonObject>()
            .ToDictionary(entry => entry["id"]!.GetValue<string>(), StringComparer.Ordinal);
        Assert.That(inventory["implementationAuthority"]!["commit"]!.GetValue<string>(),
            Is.EqualTo("9ddf48ffa998f5916cf74bde952583e8e69370e9"));
        foreach (JsonObject dto in ((JsonArray)inventory["localRestDtoCoverage"]!).OfType<JsonObject>())
        {
            string prefix = dto["prefix"]?.GetValue<string>() ?? "";
            foreach (JsonNode? property in (JsonArray)dto["properties"]!)
            {
                string wire = prefix + property!.GetValue<string>();
                bool mapped = ((JsonArray)dto["objects"]!).Any(id =>
                {
                    JsonObject entry = objects[id!.GetValue<string>()];
                    return (entry["editable"] as JsonObject)?.ContainsKey(wire) == true
                        || (entry["readOnly"] as JsonObject)?.ContainsKey(wire) == true;
                });
                Assert.That(mapped, Is.True, $"{dto["dto"]}.{wire} is not covered.");
            }
        }
    }

    [Test]
    public void Current_Rest_Profile_Is_Authored_Without_EngineOnly_Fields()
    {
        OntologyModel model = CompleteOntologyFactory.CreateRest();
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
    public void Current_Metamodel_Metric_Identity_Has_A_Typed_Writing_Path()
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
    public void Projected_Metric_Can_Be_Authored_For_The_Current_Rest_Write_Contract()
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
    public void Projected_Metric_Enrichment_Is_Editable_In_The_Local_Rest_Contract()
    {
        // MetricBindingRule.ValidateProjectionMatches deliberately excludes synonyms from source matching.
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
    public void Local_Metric_Response_Projections_Are_Preserved_Until_An_Explicit_Name_Edit()
    {
        // TmslDocumentMappingExtensions currently calls MetricMappingExtensions.ToDto, which
        // emits these fields even though CompositeNameProjectionRequestValidator rejects them.
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"compatibilityLevel":1000000,"model":{"metrics":[{
            "type":"explicit","name":"ops#M","namespace":"ops","displayName":"M",
            "dataType":"double","future":null}]}}
            """);
        model.Description = "Unrelated edit";
        JsonObject preserved = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(((JsonObject)preserved["model"]!["metrics"]![0]!).ContainsKey("namespace"), Is.True);
        OntologyMetric metric = model.Metrics[0];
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
        // MetricDto and MetricMappingExtensions.ToDomainModel carry this field on the request.
        var property = typeof(OntologyMetric).GetProperty("SourceLineageTag")!;
        Assert.That(property.CanWrite, Is.True);
        var metric = new OntologyExplicitMetric { Name = "M" };
        property.SetValue(metric, "source-lineage");
        Assert.That(metric.ToJsonObject()["sourceLineageTag"]!.GetValue<string>(), Is.EqualTo("source-lineage"));
    }

    [Test]
    public void Entity_Partition_With_Only_ExpressionSource_Is_Not_Hidden_Or_Rejected()
    {
        // OntologyDefinitionControllerTests.GetOntologyAsync_ReturnsStoredPartitionIdentityAnnotationsAsync
        // returns an entity source with no entityName. The DTO does not require it.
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
