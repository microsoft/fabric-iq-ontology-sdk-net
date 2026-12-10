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
        Assert.That(model.Metrics.OfType<OntologyEnrichmentMetric>().Single().Name,
            Is.EqualTo(model.Tables[0].Measures[0].Name));
        Assert.That(truck.BaseEntityType, Is.EqualTo("Vehicle"));
        Assert.That(truck.OverriddenMetadataFields, Does.Contain("description"));
        OntologyEntityProperty owner = truck.Properties.Single(property => property.Name == "Owner");
        Assert.That(owner.Redefines!.Entity, Is.EqualTo("Vehicle"));
        Assert.That(owner.Redefines.Property, Is.EqualTo("Owner"));
        Assert.That(owner.OverriddenMetadataFields, Does.Contain("description"));
        Assert.That(model.Rules[0].Namespace, Is.EqualTo("urn:fleet"));
        Assert.That(((OntologyExplicitMetric)model.Metrics.Last()).FormatStringDefinition!.Expression, Is.EqualTo("\"0.00\""));
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model))), Is.True);
    }

    [Test]
    public void Enrichment_Metric_Writes_Only_Name_And_Common_Metadata()
    {
        var table = new OntologyTable
        {
            Name = "Sales",
            Measures = { new OntologyMeasure { Name = "YTD" } }
        };
        var metric = new OntologyEnrichmentMetric
        {
            Name = table.Measures[0].Name,
            Synonyms = { "Year to Date Revenue" }
        };

        JsonObject json = metric.ToJsonObject();
        Assert.Multiple(() =>
        {
            Assert.That(json.ToJsonString(),
                Is.EqualTo("""{"type":"enrichment","name":"YTD","synonyms":["Year to Date Revenue"]}"""));
            Assert.That(json.ContainsKey("backingMeasure"), Is.False);
        });
    }

    [Test]
    public void Unsupported_Wire_Alternatives_Are_Not_Typed_Authoring_Properties()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(OntologyMetric).GetProperty("BackingTable"), Is.Null);
            Assert.That(typeof(OntologyMetric).GetProperty("BackingMeasure"), Is.Null);
            Assert.That(typeof(OntologyEntity).GetProperty("DisplayNameProperty"), Is.Null);
            Assert.That(typeof(OntologyEntity).GetProperty("DisplayNamePropertyQualifiedName"), Is.Null);
            Assert.That(typeof(OntologyMeasure).GetProperty("FormatStringDefinition"), Is.Null);
            Assert.That(typeof(OntologyMeasure).GetProperty("DataType"), Is.Null);
            Assert.That(typeof(OntologyMetric).GetProperty("FormatStringDefinition"), Is.Null);
            Assert.That(typeof(OntologyExplicitMetric).GetProperty("FormatStringDefinition")!.CanWrite, Is.True);
            Assert.That(typeof(OntologyProjectedMetric).GetProperty("FormatStringDefinition")!.CanWrite, Is.True);
            Assert.That(typeof(OntologyProjectedMetric).GetProperty("DataType")!.CanWrite, Is.True);
            Assert.That(typeof(OntologyProjectedMetric).GetProperty("Expression"), Is.Null);
            Assert.That(typeof(OntologyModel).GetProperty("CompatibilityLevel"), Is.Null);
            Assert.That(typeof(OntologyModelSerializer).GetField("OntologyCompatibilityLevel"), Is.Null);
            Assert.That(typeof(OntologyModelSerializer).GetField("MinimumSupportedCompatibilityLevel"), Is.Null);
            Assert.That(typeof(OntologyAdditionalBackingTable).GetProperty("Annotations"), Is.Null);
            Assert.That(typeof(OntologyEntityRelationshipBackingConfiguration).GetProperty("Annotations"), Is.Null);
            Assert.That(typeof(OntologyModel).GetProperty("Name")!.CanWrite, Is.False);
        });
        foreach (string field in new[] { "Description", "Expression", "DataType", "FormatString", "FormatStringDefinition", "Annotations", "TargetScopes" })
        {
            Assert.That(typeof(OntologyEnrichmentMetric).GetProperty(field), Is.Null, field);
        }
    }

    [Test]
    public void Unsupported_Wire_Fields_Remain_Opaque_During_Local_Editing()
    {
        const string json = """
            {"name":"Server name","compatibilityLevel":1000000,"model":{
            "entities":[{"name":"E","displayNameProperty":"Title","additionalBackingTables":[{"table":"T","annotations":[{"name":"legacy","value":"keep"}]}]}],
            "entityRelationships":[{"name":"R","backingConfiguration":{"type":"relationship","annotations":[{"name":"legacy","value":"keep"}]}}],
            "tables":[{"name":"Sales","measures":[{"name":"YTD","expression":"1","dataType":"double","formatStringDefinition":{"expression":"\"0.0\""}}]}],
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
            Assert.That(serialized["model"]!["entities"]![0]!["additionalBackingTables"]![0]!["annotations"]![0]!["value"]!.GetValue<string>(), Is.EqualTo("keep"));
            Assert.That(serialized["model"]!["entityRelationships"]![0]!["backingConfiguration"]!["annotations"]![0]!["value"]!.GetValue<string>(), Is.EqualTo("keep"));
            Assert.That(serialized["model"]!["tables"]![0]!["measures"]![0]!["dataType"]!.GetValue<string>(), Is.EqualTo("double"));
            Assert.That(serialized["model"]!["tables"]![0]!["measures"]![0]!["formatStringDefinition"]!["expression"]!.GetValue<string>(), Is.EqualTo("\"0.0\""));
            Assert.That(serialized["model"]!["metrics"]![0]!["backingTable"]!.GetValue<string>(), Is.EqualTo("Sales"));
            Assert.That(serialized["model"]!["metrics"]![0]!["backingMeasure"]!["name"]!.GetValue<string>(), Is.EqualTo("YTD"));
        });
    }

    [Test]
    public void Projected_Metric_Binds_By_Name_And_Omits_Absent_Measure_Fields()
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
            LineageTag = "source",
            Synonyms = { "Revenue" }
        });
        var projected = (OntologyProjectedMetric)OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Metrics[0];
        Assert.That(projected.ToJsonObject().ToJsonString(),
            Is.EqualTo("""{"type":"projected","name":"Src","lineageTag":"source","synonyms":["Revenue"]}"""));
    }

    [Test]
    public void Projected_Metric_Synonyms_Are_Editable()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"model":{
            "tables":[{"name":"T","measures":[{"name":"Src","expression":"1","lineageTag":"source"}]}],
            "metrics":[{"type":"projected","name":"Src","lineageTag":"source","synonyms":["Original"]}]}}
            """);
        model.Metrics[0].Synonyms.Add("Revenue");
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        Assert.That(reparsed.Metrics[0].Synonyms.Last(), Is.EqualTo("Revenue"));
    }

    [Test]
    public void Projected_Metric_Return_Type_And_Dynamic_Format_Remain_Writable_Without_Client_Policy()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"model":{"metrics":[{"type":"projected","name":"Revenue","dataType":"Double",
            "formatStringDefinition":{"expression":"\"0.0\""},"backingMeasure":{"table":"Legacy","measure":"Revenue"},"future":null}]}}
            """);
        var projected = (OntologyProjectedMetric)model.Metrics[0];
        projected.DataType = "decimal";
        projected.FormatStringDefinition!.Expression = "\"0.00\"";
        projected.Description = "Returned definition";
        projected.Annotations.Add(new OntologyAnnotation { Name = "unit", Value = "USD" });
        projected.TargetScopes.Add(new OntologyMetricTargetScope { Table = "Sales" });

        var reparsed = (OntologyProjectedMetric)OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Metrics[0];
        Assert.That(reparsed.DataType, Is.EqualTo("decimal"));
        Assert.That(reparsed.FormatStringDefinition!.Expression, Is.EqualTo("\"0.00\""));
        Assert.That(reparsed.Description, Is.EqualTo("Returned definition"));
        Assert.That(reparsed.Annotations[0].Value, Is.EqualTo("USD"));
        Assert.That(reparsed.TargetScopes[0].Table, Is.EqualTo("Sales"));
        JsonObject json = reparsed.ToJsonObject();
        Assert.That(json.ContainsKey("expression"), Is.False);
        Assert.That(json["backingMeasure"]!.ToJsonString(), Is.EqualTo("""{"table":"Legacy","measure":"Revenue"}"""));
        Assert.That(json.ContainsKey("future"), Is.True);
        Assert.That(json["future"], Is.Null);
    }

    [Test]
    public void Fabric_Item_References_Write_The_Common_Reference_Discriminators()
    {
        var model = new OntologyModel
        {
            Entities =
            {
                new OntologyEntity
                {
                    Name = "Customer",
                    ResourceLinks =
                    {
                        new OntologyFabricItemResourceLink
                        {
                            Item = new OntologyFabricItemDirectReference(
                                Guid.Parse("11111111-1111-4111-8111-111111111111"),
                                Guid.Parse("22222222-2222-4222-8222-222222222222"))
                        },
                        new OntologyFabricItemResourceLink
                        {
                            Item = new OntologyFabricItemVariableReference
                            {
                                VariableReference = "$(/**/Environment/CustomerReport)"
                            }
                        }
                    }
                }
            }
        };
        JsonArray links = (JsonArray)model.Entities[0].ToJsonObject()["resourceLinks"]!;
        Assert.That(links[0]!["item"]!.ToJsonString(), Is.EqualTo(
            """{"referenceType":"ById","workspaceId":"11111111-1111-4111-8111-111111111111","itemId":"22222222-2222-4222-8222-222222222222"}"""));
        Assert.That(links[1]!["item"]!.ToJsonString(), Is.EqualTo(
            """{"referenceType":"ByVariable","variableReference":"$(/**/Environment/CustomerReport)"}"""));
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        var direct = (OntologyFabricItemDirectReference)((OntologyFabricItemResourceLink)reparsed.Entities[0].ResourceLinks[0]).Item!;
        var variable = (OntologyFabricItemVariableReference)((OntologyFabricItemResourceLink)reparsed.Entities[0].ResourceLinks[1]).Item!;
        Assert.That(direct.ReferenceType, Is.EqualTo("ById"));
        Assert.That(direct.ItemId, Is.EqualTo(Guid.Parse("22222222-2222-4222-8222-222222222222")));
        Assert.That(variable.ReferenceType, Is.EqualTo("ByVariable"));
        Assert.That(variable.VariableReference, Is.EqualTo("$(/**/Environment/CustomerReport)"));
    }

    [TestCase("""{"type":"Direct","workspaceId":"legacy","future":null}""")]
    [TestCase("""{"referenceType":"Future","payload":[null,1.00]}""")]
    [TestCase("""{"referenceType":null,"payload":true}""")]
    public void Unknown_And_Legacy_Item_References_Are_Not_Reinterpreted(string reference)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize($$$"""
            {"model":{"entities":[{"name":"E","resourceLinks":[{"type":"FabricItem","item":{{{reference}}}}]}]}}
            """);
        var link = (OntologyFabricItemResourceLink)model.Entities[0].ResourceLinks[0];
        Assert.That(link.Item, Is.TypeOf<OntologyUnknownFabricItemReference>());
        link.Description = "Edited";
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model.DeepClone()));
        Assert.That(((OntologyFabricItemResourceLink)reparsed.Entities[0].ResourceLinks[0]).Item!.ToJsonObject().ToJsonString(),
            Is.EqualTo(reference));
    }

    [Test]
    public void Primitive_TimeSeries_Uses_The_Structured_Logical_Type_Without_Required_Backing()
    {
        var model = new OntologyModel
        {
            Entities =
            {
                new OntologyEntity
                {
                    Name = "Device",
                    Properties =
                    {
                        new OntologyEntityProperty
                        {
                            Name = "TemperatureHistory",
                            DataType = "complex",
                            ComplexDataType = new OntologyTimeSeriesDataType
                            {
                                ElementType = new OntologyPrimitiveDataType { DataType = "double" }
                            }
                        }
                    }
                }
            }
        };
        OntologyEntityProperty property = model.Entities[0].Properties[0];
        Assert.That(property.DataType, Is.EqualTo("complex"));
        Assert.That(property.ToJsonObject()["complexDataType"]!.ToJsonString(), Is.EqualTo(
            """{"kind":"timeSeries","elementType":{"kind":"primitive","dataType":"double"}}"""));
        OntologyEntityProperty reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Entities[0].Properties[0];
        var series = (OntologyTimeSeriesDataType)reparsed.ComplexDataType!;
        Assert.That(((OntologyPrimitiveDataType)series.ElementType!).DataType, Is.EqualTo("double"));
        Assert.That(reparsed.ToJsonObject().ContainsKey("backingConfiguration"), Is.False);
    }

    [TestCase("TimeSeries<double>")]
    [TestCase(" double ")]
    [TestCase("FutureLogicalType")]
    public void Incoming_Logical_Type_Strings_Remain_Lossless(string dataType)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize($$$"""
            {"model":{"entities":[{"name":"E","properties":[{"name":"P","dataType":"{{{dataType}}}","future":null}]}]}}
            """);
        model.Entities[0].Description = "Edited";
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        OntologyEntityProperty property = reparsed.Entities[0].Properties[0];
        Assert.That(property.DataType, Is.EqualTo(dataType));
        Assert.That(property.ToJsonObject().ContainsKey("complexDataType"), Is.False);
        Assert.That(property.ToJsonObject().ContainsKey("future"), Is.True);
    }

    [Test]
    public void Explicit_Split_Metric_Name_Fields_Are_Opaque_Until_The_Name_Is_Edited()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize("""
            {"model":{"namespaces":[{"name":"ops"}],"metrics":[{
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
