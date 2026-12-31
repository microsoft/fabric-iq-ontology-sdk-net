// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FsCheck.NUnit;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
[Properties(MaxTest = 50, EndSize = 16)]
public class OntologyContractTests
{
    private static string FixtureText => File.ReadAllText(
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "complete-ontology.json"));

    private static JsonObject PublicContract => (JsonObject)JsonNode.Parse(File.ReadAllText(
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "public-model-contract.json")))!;

    public static IEnumerable<string> PublicContractObjects =>
        ((JsonArray)PublicContract["objects"]!).Select(node => node!["id"]!.GetValue<string>());

    private static readonly string[] s_emptyOverrideFields = { "annotations", "description" };

    [Test]
    public void Complete_Document_Is_Authored_Without_Json_And_Matches_The_Contract_Fixture()
    {
        OntologyModel authored = OntologyContractFixture.CreateCompleteModel();
        OntologyModel expected = OntologyModelSerializer.Deserialize(FixtureText);
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(authored));

        Assert.That(authored.JsonStructurallyEquals(expected), Is.True);
        Assert.That(reparsed.JsonStructurallyEquals(expected), Is.True);
        Assert.That(reparsed.Entities[1].Properties[3].ComplexDataType, Is.TypeOf<OntologyTimeSeriesDataType>());
        Assert.That(reparsed.Metrics[0], Is.TypeOf<OntologyEnrichmentMetric>());
        Assert.That(reparsed.Metrics[0].Name, Is.EqualTo(reparsed.Tables[0].Measures[0].Name));
        Assert.That(reparsed.Tables[0].Partitions[0].Source, Is.TypeOf<OntologyEntityPartitionSource>());
    }

    [FsCheck.NUnit.Property]
    public void Complete_Models_Round_Trip_With_Generated_Metadata(string description, bool hidden, string[] labels)
    {
        OntologyModel model = OntologyContractFixture.CreateCompleteModel();
        JsonObject expected = JsonNode.Parse(FixtureText)!.AsObject();
        model.Description = description;
        expected["description"] = description;
        model.Tables[0].IsHidden = hidden;
        expected["model"]!["tables"]![0]!["isHidden"] = hidden;
        JsonArray annotations = expected["model"]!["annotations"]!.AsArray();
        for (int i = 0; i < labels.Length; i++)
        {
            string name = $"label{i}";
            model.Annotations.Add(new OntologyAnnotation { Name = name, Value = labels[i] });
            annotations.Add(new JsonObject { ["name"] = name, ["value"] = labels[i] });
        }

        OntologyModel roundTrip = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        Assert.That(JsonNode.DeepEquals(expected, roundTrip.ToJsonObject()), Is.True);
    }

    [FsCheck.NUnit.Property]
    public void Description_Edit_Preserves_Lineage_And_Nested_Unknown_Fields(
        byte tableSeed, byte columnSeed, bool editColumn, string description, int[] values)
    {
        JsonObject expected = JsonNode.Parse(FixtureText)!.AsObject();
        JsonArray tables = expected["model"]!["tables"]!.AsArray();
        int tableIndex = tableSeed % tables.Count;
        JsonNode table = tables[tableIndex]!;
        JsonArray columns = table["columns"]!.AsArray();
        int columnIndex = columnSeed % columns.Count;
        JsonNode target = editColumn ? columns[columnIndex]! : table;
        target["lineageTag"] = $"lineage-{tableSeed}-{columnSeed}";
        target["sourceLineageTag"] = $"source-{tableSeed}-{columnSeed}";
        target[$"future{columnSeed}"] = new JsonArray(null, new JsonObject
        {
            ["values"] = JsonSerializer.SerializeToNode(values),
            ["enabled"] = editColumn
        });

        OntologyModel model = OntologyModelSerializer.Deserialize(expected.ToJsonString());
        if (editColumn)
        {
            model.Tables[tableIndex].Columns[columnIndex].Description = description;
        }
        else
        {
            model.Tables[tableIndex].Description = description;
        }
        target["description"] = description;

        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(expected.ToJsonString()));
    }

    [FsCheck.NUnit.Property]
    public void Normalization_Ignores_Object_Key_Order_But_Preserves_Array_Order(string[] keys, int[] values)
    {
        string[] names = keys.Append("Z").Append("a").Distinct(StringComparer.Ordinal).ToArray();

        JsonObject Document(IEnumerable<string> fieldNames)
        {
            var fields = new JsonObject();
            foreach (string name in fieldNames)
            {
                fields[name] = name;
            }
            var items = new JsonArray(fields, null, JsonSerializer.SerializeToNode(values));
            return new JsonObject { ["model"] = new JsonObject { ["future"] = items } };
        }

        OntologyModel original = OntologyModelSerializer.Deserialize(Document(names));
        OntologyModel permuted = OntologyModelSerializer.Deserialize(Document(names.Reverse()));
        string expected = Document(names.Order(StringComparer.Ordinal)).ToJsonString();

        Assert.That(OntologyModelSerializer.SerializeNormalized(original), Is.EqualTo(expected));
        Assert.That(OntologyModelSerializer.SerializeNormalized(permuted), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(PublicContractObjects))]
    public void Every_Editable_Member_Writes_Its_Exact_Wire_Key_And_Preserves_Unrelated_Content(string id)
    {
        JsonObject contract = (JsonObject)((JsonArray)PublicContract["objects"]!)
            .Single(node => node!["id"]!.GetValue<string>() == id)!;
        foreach (KeyValuePair<string, JsonNode?> member in (JsonObject)contract["editable"]!)
        {
            OntologyModel model = ModelFor(id);
            JsonNodeBackedModel target = Objects(model)
                .First(item => item.GetType().Name == contract["api"]!.GetValue<string>());
            if (id == "timeSeriesBinding" && member.Key == "valueColumn")
            {
                target = Objects(model).OfType<OntologyTimeSeriesPropertyBackingConfiguration>()
                    .First(binding => binding.ValueColumn is not null);
            }
            PropertyInfo property = target.GetType().GetProperty(member.Value!.GetValue<string>())!;
            target.Node["futureSibling"] = JsonNode.Parse("""{"ordered":[null,1.00,{"future":true}]}""");
            target.Node["futureNull"] = null;
            List<object> path = PathOf(target.Node);
            JsonObject expected = OntologyModelSerializer.SerializeToJsonObject(model);
            JsonObject expectedTarget = (JsonObject)At(expected, path)!;
            string[] keys = member.Key.Split('.');
            foreach (string key in keys.Take(keys.Length - 1))
            {
                expectedTarget = (JsonObject)expectedTarget[key]!;
            }
            string wireKey = keys[keys.Length - 1];

            if (target is OntologyMultiColumnRelationship && member.Key is "fromColumns" or "toColumns")
            {
                ((IList<string>)property.GetValue(target)!)[0] = "Edited";
                expectedTarget[wireKey]![0] = "Edited";
            }
            else if (property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(IList<>))
            {
                Type elementType = property.PropertyType.GetGenericArguments()[0];
                object value = elementType == typeof(string)
                    ? "Additional value"
                    : CopySample(model, elementType);
                if (value is JsonNodeBackedModel child)
                {
                    PropertyInfo? name = child.GetType().GetProperty("Name");
                    name?.SetValue(child, "AddedForPublicContract");
                }

                Type collection = typeof(ICollection<>).MakeGenericType(elementType);
                collection.GetMethod("Add")!.Invoke(property.GetValue(target), new[] { value });
                JsonArray expectedArray = expectedTarget[wireKey] as JsonArray ?? new JsonArray();
                if (expectedArray.Parent is null)
                {
                    expectedTarget[wireKey] = expectedArray;
                }
                expectedArray.Add(ValueNode(value));
            }
            else
            {
                object value = property.PropertyType == typeof(string) ? "Edited"
                    : property.PropertyType == typeof(bool?) ? true
                    : property.PropertyType == typeof(int?) ? 1000001
                    : property.PropertyType == typeof(Guid?) ? Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")
                    : CopySample(model, property.PropertyType);
                property.SetValue(target, value);
                expectedTarget[wireKey] = ValueNode(value);
            }

            string actual = OntologyModelSerializer.Serialize(model);
            Assert.That(actual, Is.EqualTo(expected.ToJsonString(JsonNodeBackedModel.JsonOptions)),
                $"{contract["api"]}.{property.Name} must edit only {member.Key}, preserving order and unknown siblings.");
            Assert.DoesNotThrow(() => OntologyModelSerializer.Deserialize(actual));
        }
    }

    [Test]
    public void Unknown_Variants_Stay_Visible_And_Lossless_Across_Edit_Clone_And_Reparse()
    {
        JsonObject json = (JsonObject)JsonNode.Parse(FixtureText)!;
        JsonObject body = (JsonObject)json["model"]!;
        JsonObject truck = (JsonObject)body["entities"]![1]!;
        truck["properties"]![0]!["backingConfiguration"] = Future("type", "futureBinding");
        truck["properties"]![3]!["complexDataType"] = Future("kind", "futureLogical");
        truck["properties"]![3]!["backingConfiguration"]!["valueBackingConfiguration"] = Future("type", "futureRecursiveBinding");
        body["entityRelationships"]![0]!["backingConfiguration"] = Future("type", "futureRelationshipBinding");
        ((JsonArray)body["metrics"]!).Insert(0, Future("type", "futureMetric"));
        ((JsonArray)truck["resourceLinks"]!).Add(Future("type", "futureResource"));
        truck["resourceLinks"]![1]!["item"] = Future("referenceType", "futureItemReference");
        ((JsonArray)body["tables"]![0]!["columns"]!).Add(Future("type", "futureColumn"));
        body["tables"]![0]!["partitions"]![0]!["source"] = Future("type", "futurePartitionSource");
        ((JsonArray)body["relationships"]!).Add(Future("type", "futureTableRelationship"));
        ((JsonArray)body["namespaces"]!).Insert(0, JsonValue.Create(42));
        ((JsonArray)truck["properties"]!).Add(null);
        json["futureRoot"] = JsonNode.Parse("""{"x":null,"list":[1,true,"keep"]}""");

        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.Multiple(() =>
        {
            Assert.That(model.Entities[1].Properties[0].BackingConfiguration, Is.TypeOf<OntologyUnknownPropertyBackingConfiguration>());
            Assert.That(model.Entities[1].Properties[3].ComplexDataType, Is.TypeOf<OntologyUnknownDataType>());
            Assert.That(model.EntityRelationships[0].BackingConfiguration, Is.TypeOf<OntologyUnknownEntityRelationshipBackingConfiguration>());
            Assert.That(model.Metrics[0], Is.TypeOf<OntologyUnknownMetric>());
            Assert.That(model.Entities[1].ResourceLinks[2], Is.TypeOf<OntologyUnknownResourceLink>());
            Assert.That(((OntologyFabricItemResourceLink)model.Entities[1].ResourceLinks[1]).Item, Is.TypeOf<OntologyUnknownFabricItemReference>());
            Assert.That(model.Tables[0].Columns.Last(), Is.TypeOf<OntologyUnknownColumn>());
            Assert.That(model.Tables[0].Partitions[0].Source, Is.TypeOf<OntologyUnknownPartitionSource>());
            Assert.That(model.Relationships.Last(), Is.TypeOf<OntologyUnknownTableRelationship>());
        });
        model.Tables[0].Description = "Edited";
        body["tables"]![0]!["description"] = "Edited";

        string expected = json.ToJsonString(JsonNodeBackedModel.JsonOptions);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(expected));
        Assert.That(OntologyModelSerializer.Serialize(model.DeepClone()), Is.EqualTo(expected));
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.SerializeToUtf8Bytes(model));
        Assert.That(OntologyModelSerializer.Serialize(reparsed), Is.EqualTo(expected));
    }

    [Test]
    public void Owned_Bindings_And_Recursive_Types_Clone_While_Reassigning_The_Same_Child_Is_A_NoOp()
    {
        OntologyModel first = OntologyContractFixture.CreateCompleteModel();
        OntologyModel second = first.DeepClone();
        OntologyEntityProperty source = first.Entities[1].Properties[3];
        OntologyEntityProperty destination = second.Entities[1].Properties[3];
        source.BackingConfiguration!.Node["future"] = new JsonObject { ["keep"] = true };

        destination.BackingConfiguration = source.BackingConfiguration;
        destination.ComplexDataType = source.ComplexDataType;
        var sourceBinding = (OntologyTimeSeriesPropertyBackingConfiguration)source.BackingConfiguration;
        source.BackingConfiguration = sourceBinding;
        sourceBinding.OrderingColumn!.Column = "Changed";
        var sourceType = (OntologyTimeSeriesDataType)source.ComplexDataType!;
        ((OntologyPrimitiveDataType)((OntologyStructDataType)sourceType.ElementType!).Fields[0].Type!).DataType = "decimal";

        Assert.That(((OntologyTimeSeriesPropertyBackingConfiguration)source.BackingConfiguration).OrderingColumn!.Column, Is.EqualTo("Changed"));
        Assert.That(((OntologyTimeSeriesPropertyBackingConfiguration)destination.BackingConfiguration!).OrderingColumn!.Column, Is.EqualTo("Ts"));
        Assert.That(((OntologyPrimitiveDataType)((OntologyStructDataType)((OntologyTimeSeriesDataType)destination.ComplexDataType!).ElementType!).Fields[0].Type!).DataType, Is.EqualTo("double"));
        Assert.That(destination.BackingConfiguration.ToJsonObject()["future"]!["keep"]!.GetValue<bool>(), Is.True);
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(first));
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(second));
    }

    [Test]
    public void New_Objects_Are_Adopted_And_Already_Owned_Collection_Entries_Are_Copied()
    {
        var first = new OntologyModel();
        var second = new OntologyModel();
        var reusable = new OntologyReusableProperty { Name = "Owner", Description = "Initial" };
        first.ReusableProperties.Add(reusable);
        reusable.Description = "Adopted";
        second.ReusableProperties.Add(reusable);
        reusable.Description = "First only";

        Assert.That(first.ReusableProperties[0].Description, Is.EqualTo("First only"));
        Assert.That(second.ReusableProperties[0].Description, Is.EqualTo("Adopted"));
        Assert.That(second.ReusableProperties.Remove(reusable), Is.False);
        Assert.That(second.ReusableProperties.Remove(second.ReusableProperties[0]), Is.True);
    }

    [Test]
    public void Projected_Metric_Definition_Edits_And_Paired_Renames_Are_Explicit()
    {
        OntologyModel model = ModelFor("projectedMetric");
        var projected = (OntologyProjectedMetric)model.Metrics.Last();
        OntologyMeasure measure = model.Tables[0].Measures[0];
        measure.Name = "Renamed Measure";
        projected.Name = measure.Name;
        measure.Description = "Updated description";
        projected.Description = measure.Description;
        measure.Annotations[0].Value = "vehicles";
        projected.Annotations[0].Value = measure.Annotations[0].Value;
        projected.Synonyms.Add("Fleet");

        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        Assert.That(reparsed.Metrics.Last(), Is.TypeOf<OntologyProjectedMetric>());
        Assert.That(reparsed.Metrics.Last().IsReadOnly, Is.False);
        Assert.That(reparsed.Metrics.Last().Name, Is.EqualTo(reparsed.Tables[0].Measures[0].Name));
        Assert.That(reparsed.Metrics.Last().Synonyms.Last(), Is.EqualTo("Fleet"));
        Assert.That(reparsed.Tables[0].Measures[0].Annotations[0].Value, Is.EqualTo("vehicles"));
        Assert.That(((OntologyProjectedMetric)reparsed.Metrics.Last()).Annotations[0].Value, Is.EqualTo("vehicles"));
        Assert.That(projected.ToJsonObject().ContainsKey("backingMeasure"), Is.False);
        Assert.That(model.DeepClone().Metrics.Last().IsReadOnly, Is.False);
    }

    [TestCase("none")]
    [TestCase("all")]
    [TestCase("futureScope")]
    public void Rule_Scopes_Stay_Open_And_Do_Not_Create_Properties_When_Read(string scope)
    {
        var model = new OntologyModel();
        model.Rules.Add(new OntologyRule
        {
            Name = "R",
            Statement = "A policy",
            ReferencedEntities = { new OntologyRuleEntityReference { Entity = "E", PropertyScope = scope } }
        });
        Assert.That(model.Rules[0].ReferencedEntities[0].Properties, Is.Empty);
        JsonObject json = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(((JsonObject)json["model"]!["rules"]![0]!["referencedEntities"]![0]!).ContainsKey("properties"), Is.False);
        Assert.That(OntologyModelSerializer.Deserialize(json).Rules[0].ReferencedEntities[0].PropertyScope, Is.EqualTo(scope));
    }

    [TestCase("DAX")]
    [TestCase("KQL")]
    [TestCase("SQL")]
    [TestCase("Generic")]
    [TestCase("NaturalLanguage")]
    [TestCase("FutureDialect")]
    public void Metric_Dialects_Are_Preserved_Without_Client_Semantic_Validation(string dialect)
    {
        var model = new OntologyModel();
        model.Metrics.Add(new OntologyExplicitMetric
        {
            Name = "M",
            DataType = "futureScalar",
            Expression = new OntologyMetricExpression { Dialect = dialect, Expression = "body" }
        });
        var metric = (OntologyExplicitMetric)OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Metrics[0];
        Assert.That(metric.Expression!.Dialect, Is.EqualTo(dialect));
    }

    [Test]
    public void Measure_Bound_Metrics_Write_Names_Without_Backing_References()
    {
        var model = new OntologyModel();
        model.Metrics.Add(new OntologyEnrichmentMetric { Name = "Named Measure", Synonyms = { "Named" } });
        model.Metrics.Add(new OntologyProjectedMetric
        {
            Name = "Service Measure",
            Synonyms = { "Service" }
        });
        JsonArray metrics = (JsonArray)OntologyModelSerializer.SerializeToJsonObject(model)["model"]!["metrics"]!;
        Assert.That(((JsonObject)metrics[0]!).ContainsKey("backingMeasure"), Is.False);
        Assert.That(((JsonObject)metrics[1]!).ContainsKey("backingMeasure"), Is.False);
        Assert.That(metrics[0]!["name"]!.GetValue<string>(), Is.EqualTo("Named Measure"));
        Assert.That(metrics[1]!["name"]!.GetValue<string>(), Is.EqualTo("Service Measure"));
        Assert.That(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Metrics, Has.Count.EqualTo(2));
    }

    [Test]
    public void All_Ontology_Root_Collections_And_MultiColumn_Joins_Leave_The_Envelope_Unchanged()
    {
        Action<OntologyModel>[] writes =
        {
            model => model.Namespaces.Add(new OntologyNamespace { Name = "n" }),
            model => model.Entities.Add(new OntologyEntity { Name = "E" }),
            model => model.EntityRelationships.Add(new OntologyEntityRelationship { Name = "R" }),
            model => model.ReusableProperties.Add(new OntologyReusableProperty { Name = "P" }),
            model => model.Rules.Add(new OntologyRule { Name = "R", Statement = "Rule" }),
            model => model.Metrics.Add(new OntologyExplicitMetric { Name = "M" }),
            model => model.Relationships.Add(new OntologyMultiColumnRelationship
            {
                Name = "Join", FromColumns = { "A", "B" }, ToColumns = { "A", "B" }
            })
        };
        foreach (Action<OntologyModel> write in writes)
        {
            foreach (string json in new[] { """{"model":{}}""", """{"compatibilityLevel":1700,"model":{}}""" })
            {
                OntologyModel model = OntologyModelSerializer.Deserialize(json);
                JsonObject expectedEnvelope = model.ToJsonObject();
                expectedEnvelope.Remove("model");
                write(model);
                JsonObject actualEnvelope = OntologyModelSerializer.SerializeToJsonObject(model);
                actualEnvelope.Remove("model");
                Assert.That(actualEnvelope.ToJsonString(), Is.EqualTo(expectedEnvelope.ToJsonString()));
            }
        }
    }

    [Test]
    public void Explicit_Nulls_Empty_Collections_And_Line_Array_Expressions_Survive_Unrelated_Edits()
    {
        const string json = """
            {"compatibilityLevel":1000000,"description":null,"model":{"namespaces":null,"reusableProperties":[],
            "rules":null,"metrics":null,"annotations":null,"tables":[{"name":"T","isHidden":null,
            "columns":[],"partitions":[{"name":"P","source":{"type":"m","expression":["let","    x = 1","in x"],"future":null}}],
            "measures":[{"name":"M","expression":["COUNTROWS(","T)"],"future":null}]}],
            "expressions":[{"name":"E","kind":"m","expression":["let x = 1","in x"]}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Namespaces, Is.Empty);
        Assert.That(model.Rules, Is.Empty);
        Assert.That(model.Metrics, Is.Empty);
        Assert.That(model.Annotations, Is.Empty);
        Assert.That(model.Tables[0].Partitions[0].SourceExpression, Is.EqualTo("let\n    x = 1\nin x"));
        Assert.That(model.Tables[0].Measures[0].Expression, Is.EqualTo("COUNTROWS(\nT)"));
        model.Tables[0].Name = "Edited";
        JsonObject expected = (JsonObject)JsonNode.Parse(json)!;
        expected["model"]!["tables"]![0]!["name"] = "Edited";
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(expected.ToJsonString()));

        model.Tables[0].Partitions[0].SourceExpression = "let\n    x = 2\nin x";
        model.Tables[0].Measures[0].Expression = "COUNTROWS(\nEdited)";
        model.Expressions[0].Expression = "let x = 2\nin x";
        JsonObject edited = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(edited["model"]!["tables"]![0]!["partitions"]![0]!["source"]!["expression"], Is.TypeOf<JsonArray>());
        Assert.That(edited["model"]!["tables"]![0]!["measures"]![0]!["expression"], Is.TypeOf<JsonArray>());
        Assert.That(edited["model"]!["expressions"]![0]!["expression"], Is.TypeOf<JsonArray>());
        Assert.That(edited["model"]!["namespaces"], Is.Null);
        Assert.That(edited["model"]!["tables"]![0]!["isHidden"], Is.Null);
    }

    [Test]
    public void Partition_SourceExpression_Uses_The_Wire_Field_For_Each_Known_Source_Type()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {"model":{"tables":[{"name":"T","partitions":[
            {"name":"M","source":{"type":"m","expression":"let x = 1 in x"}},
            {"name":"Entity","source":{"type":"entity","expressionSource":"WarehouseSource","entityName":"T"}}
            ]}]}}
            """);
        OntologyPartition mPartition = model.Tables[0].Partitions[0];
        OntologyPartition entityPartition = model.Tables[0].Partitions[1];

        Assert.Multiple(() =>
        {
            Assert.That(mPartition.SourceExpression, Is.EqualTo("let x = 1 in x"));
            Assert.That(entityPartition.SourceExpression, Is.EqualTo("WarehouseSource"));
        });

        mPartition.SourceExpression = "let x = 2 in x";
        entityPartition.SourceExpression = "LakehouseSource";
        JsonObject json = OntologyModelSerializer.SerializeToJsonObject(model);
        JsonObject mSource = (JsonObject)json["model"]!["tables"]![0]!["partitions"]![0]!["source"]!;
        JsonObject entitySource = (JsonObject)json["model"]!["tables"]![0]!["partitions"]![1]!["source"]!;

        Assert.Multiple(() =>
        {
            Assert.That(mSource["expression"]!.GetValue<string>(), Is.EqualTo("let x = 2 in x"));
            Assert.That(entitySource["expressionSource"]!.GetValue<string>(), Is.EqualTo("LakehouseSource"));
            Assert.That(entitySource.ContainsKey("expression"), Is.False);
            Assert.That(entitySource["entityName"]!.GetValue<string>(), Is.EqualTo("T"));
        });
    }

    [Test]
    public void Partition_SourceExpression_Remains_Valid_When_SourceType_Is_Assigned_Later()
    {
        var partition = new OntologyPartition
        {
            SourceExpression = "WarehouseSource",
            SourceType = "entity"
        };

        JsonObject source = (JsonObject)partition.ToJsonObject()["source"]!;
        Assert.Multiple(() =>
        {
            Assert.That(partition.SourceExpression, Is.EqualTo("WarehouseSource"));
            Assert.That(source["expressionSource"]!.GetValue<string>(), Is.EqualTo("WarehouseSource"));
            Assert.That(source.ContainsKey("expression"), Is.False);
        });
    }

    [Test]
    public void Changing_M_Source_To_Entity_Does_Not_Reinterpret_Inline_M()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {"model":{"tables":[{"name":"T","partitions":[
            {"name":"P","source":{"type":"m","expression":"let Source = Sql.Database(\"server\", \"db\") in Source"}}
            ]}]}}
            """);
        OntologyPartition partition = model.Tables[0].Partitions[0];

        partition.SourceType = "entity";

        JsonObject source = (JsonObject)partition.ToJsonObject()["source"]!;
        Assert.Multiple(() =>
        {
            Assert.That(partition.SourceExpression, Is.Null);
            Assert.That(
                source["expression"]!.GetValue<string>(),
                Is.EqualTo("let Source = Sql.Database(\"server\", \"db\") in Source"));
            Assert.That(source.ContainsKey("expressionSource"), Is.False);
        });
    }

    [Test]
    public void Partition_SourceExpression_Preserves_ExpressionSource_Only_M_Shape()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """
            {"model":{"tables":[{"name":"T","partitions":[
            {"name":"P","source":{"type":"m","expressionSource":"SharedExpression"}}
            ]}]}}
            """);
        OntologyPartition partition = model.Tables[0].Partitions[0];

        Assert.That(partition.SourceExpression, Is.EqualTo("SharedExpression"));
        partition.SourceExpression = partition.SourceExpression;

        JsonObject source = (JsonObject)partition.ToJsonObject()["source"]!;
        Assert.Multiple(() =>
        {
            Assert.That(source["expressionSource"]!.GetValue<string>(), Is.EqualTo("SharedExpression"));
            Assert.That(source.ContainsKey("expression"), Is.False);
        });
    }

    [Test]
    public void Partition_SourceExpression_Does_Not_Reinterpret_Unknown_Source_Types()
    {
        const string json = """
            {"model":{"tables":[{"name":"T","partitions":[
            {"name":"P","source":{"type":"futureSource","expression":"future","payload":{"keep":true}}}
            ]}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        OntologyPartition partition = model.Tables[0].Partitions[0];
        string original = OntologyModelSerializer.Serialize(model);

        Assert.That(partition.SourceExpression, Is.Null);
        Assert.Throws<NotSupportedException>(() => partition.SourceExpression = "changed");
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(original));
    }

    [Test]
    public void Empty_Metadata_Overrides_And_Reverts_Need_No_Json_Editing()
    {
        var entity = new OntologyEntity
        {
            Name = "Derived",
            BaseEntityType = "Base",
            Description = "Local",
            Synonyms = { "Local alias" }
        };
        entity.OverrideSynonyms(System.Array.Empty<string>());
        entity.OverrideDescription("Local");
        Assert.That(entity.ToJsonObject().ContainsKey("synonyms"), Is.False);
        Assert.That(entity.Description, Is.EqualTo("Local"));
        entity.RevertMetadataOverride("description");
        Assert.That(entity.ToJsonObject().ContainsKey("description"), Is.False);
        Assert.That(entity.OverriddenMetadataFields.Single(), Is.EqualTo("synonyms"));
        Assert.Throws<ArgumentException>(() => entity.RevertMetadataOverride("name"));
        Assert.Throws<ArgumentNullException>(() => entity.RevertMetadataOverride(null!));
        Assert.That(entity.Name, Is.EqualTo("Derived"));

        var property = new OntologyEntityProperty
        {
            Name = "Owner",
            DataType = "string",
            Description = "Local",
            ReusableProperty = "Owner",
            OverriddenMetadataFields = { "description" },
            Annotations = { new OntologyAnnotation { Name = "local", Value = "value" } }
        };
        property.RevertMetadataOverride("description");
        Assert.That(property.ToJsonObject().ContainsKey("description"), Is.False);
        Assert.That(property.ReusableProperty, Is.EqualTo("Owner"));
        Assert.That(property.OverriddenMetadataFields, Is.Empty);
        property.OverrideAnnotations(System.Array.Empty<OntologyAnnotation>());
        Assert.That(property.ToJsonObject().ContainsKey("annotations"), Is.False);
        Assert.That(property.OverriddenMetadataFields.Single(), Is.EqualTo("annotations"));
        property.OverrideDescription("Local again");
        property.OverrideDescription("");
        Assert.That(property.ToJsonObject().ContainsKey("description"), Is.False);
        Assert.That(property.OverriddenMetadataFields, Is.EqualTo(s_emptyOverrideFields));
        var model = new OntologyModel { Entities = { entity } };
        entity.Properties.Add(property);
        OntologyEntityProperty reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model)).Entities[0].Properties[0];
        Assert.That(reparsed.ToJsonObject().ContainsKey("annotations"), Is.False);
        Assert.That(reparsed.ToJsonObject().ContainsKey("description"), Is.False);
        Assert.That(reparsed.OverriddenMetadataFields, Is.EqualTo(s_emptyOverrideFields));
        string original = property.ToJsonObject().ToJsonString();
        Assert.Throws<ArgumentException>(() => property.OverrideAnnotations(new OntologyAnnotation[] { null! }));
        Assert.That(property.ToJsonObject().ToJsonString(), Is.EqualTo(original));
    }

    [Test]
    public void Collection_Self_Assignment_Preserves_Incomplete_State_And_CopyTo_Follows_IList_Bounds()
    {
        var model = new OntologyModel();
        model.Rules.Add(new OntologyRule { Name = "R", Statement = "Policy" });
        OntologyRule rule = model.Rules[0];
        model.Rules[0] = rule;
        rule.Statement = null;
        model.Rules[0] = rule;
        Assert.That(model.Rules[0].Statement, Is.Null);
        rule.Statement = "Restored";
        Assert.Throws<ArgumentNullException>(() => model.Rules.CopyTo(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Rules.CopyTo(new OntologyRule[1], -1));
        Assert.Throws<ArgumentException>(() => model.Rules.CopyTo(System.Array.Empty<OntologyRule>(), 0));
        var copied = new OntologyRule[2];
        model.Rules.CopyTo(copied, 1);
        copied[1].Statement = "Shared";
        Assert.That(model.Rules[0].Statement, Is.EqualTo("Shared"));
    }

    [Test]
    public void Explicit_Null_Discriminators_Are_Visible_As_Unknown_Not_Rewritten_To_Defaults()
    {
        const string json = """
            {"compatibilityLevel":1000000,"model":{"entities":[{"name":"E","properties":[
            {"name":"P","dataType":"complex","complexDataType":{"kind":null,"future":true},
            "backingConfiguration":{"type":null,"future":true}}]}],
            "metrics":[{"type":null,"future":true}]}}
            """;
        OntologyModel model = OntologyModelSerializer.Deserialize(json);
        Assert.That(model.Entities[0].Properties[0].ComplexDataType, Is.TypeOf<OntologyUnknownDataType>());
        Assert.That(model.Entities[0].Properties[0].BackingConfiguration, Is.TypeOf<OntologyUnknownPropertyBackingConfiguration>());
        Assert.That(model.Metrics[0], Is.TypeOf<OntologyUnknownMetric>());
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(JsonNode.Parse(json)!.ToJsonString()));
    }

    [TestCase("""{"metrics":[{}]}""")]
    [TestCase("""{"entities":[{"name":"E","resourceLinks":[{}]}]}""")]
    [TestCase("""{"tables":[{"name":"T","partitions":[{"name":"P","source":{}}]}]}""")]
    public void Missing_Polymorphic_Discriminators_Are_Preserved_Without_Client_Policy(string body)
    {
        string json = $$"""{"compatibilityLevel":1000000,"model":{{body}}}""";
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(json)), Is.EqualTo(json));
    }

    [Test]
    public void Refreshed_Root_Snapshots_And_Multiline_Descriptions_Use_The_Current_Owned_Node()
    {
        var model = new OntologyModel { Description = "Old" };
        model.Refresh((JsonObject)JsonNode.Parse("""{"description":["Current","description"],"model":{}}""")!);
        Assert.That(model.Description, Is.EqualTo("Current\ndescription"));
        model.Description = "New\ndescription";
        Assert.That(model.ToJsonObject()["description"]![0]!.GetValue<string>(), Is.EqualTo("New"));
        Assert.That(OntologyModelSerializer.SerializeToJsonObject(model)["description"]![0]!.GetValue<string>(), Is.EqualTo("New"));
    }

    [Test]
    public void TimeSeries_Editing_Preserves_Direct_And_Recursive_Value_Bindings()
    {
        OntologyModel model = OntologyContractFixture.CreateCompleteModel();
        var binding = (OntologyTimeSeriesPropertyBackingConfiguration)model.Entities[1].Properties[2].BackingConfiguration!;
        binding.ValueBackingConfiguration = new OntologyDefaultPropertyBackingConfiguration
        {
            ValueColumn = new OntologyColumnReference { Table = "Telemetry", Column = "Temperature" }
        };
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(model));
        Assert.That(binding.ValueColumn, Is.Not.Null);
        Assert.That(binding.ValueBackingConfiguration, Is.Not.Null);
        binding.ValueColumn = null;
        Assert.DoesNotThrow(() => OntologyModelSerializer.Serialize(model));
        Assert.That(OntologyModelSerializer.SerializeToJsonObject(model)["model"]!["entities"]![1]!["properties"]![2]!["backingConfiguration"]!["valueColumn"], Is.Null);
    }

    [Test]
    public void Deep_Recursive_Models_RoundTrip_Through_All_Codecs()
    {
        var model = new OntologyModel();
        var property = new OntologyEntityProperty { Name = "P", DataType = "complex", ComplexDataType = NestedType(32) };
        model.Entities.Add(new OntologyEntity { Name = "E", Properties = { property } });
        string json = OntologyModelSerializer.Serialize(model);
        using var stream = new MemoryStream();
        OntologyModelSerializer.Serialize(stream, model);
        stream.Position = 0;

        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(stream)), Is.True);
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(Encoding.UTF8.GetBytes(json))), Is.True);
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.SerializeToJsonObject(model))), Is.True);
        Assert.That(model.JsonStructurallyEquals(model.DeepClone()), Is.True);
        property.ComplexDataType = NestedType(33);
        Assert.That(model.JsonStructurallyEquals(OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model))), Is.True);
    }

    private static OntologyComplexDataType NestedType(int depth)
    {
        OntologyComplexDataType result = new OntologyPrimitiveDataType { DataType = "string" };
        for (int index = 1; index < depth; index++)
        {
            result = new OntologyStructDataType
            {
                Fields = { new OntologyStructField { Name = "f", Type = result } }
            };
        }
        return result;
    }

    private static JsonObject Future(string discriminator, string value) =>
        new() { ["payload"] = JsonNode.Parse("""{"nullable":null,"values":[1.00,{"keep":true}]}"""), [discriminator] = value };

    private static OntologyModel ModelFor(string id)
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(FixtureText);
        if (id == "relationshipBinding")
        {
            model.EntityRelationships.Add(new OntologyEntityRelationship
            {
                Name = "Direct",
                FromEntity = "urn:fleet#Truck",
                ToEntity = "Depot",
                BackingConfiguration = new OntologyRelationshipBackingConfiguration { Relationship = "TruckAssignment" }
            });
        }
        if (id == "projectedMetric")
        {
            model.Metrics.RemoveAt(0);
            ((JsonArray)model.Root["model"]!["metrics"]!).Add(JsonNode.Parse("""
                {"type":"projected","name":"Truck Count","description":"Number of trucks","lineageTag":"measure-trucks",
                "sourceLineageTag":"source-measure-trucks","formatString":"0",
                "targetScopes":[{"table":"Trucks"}],"annotations":[{"name":"unit","value":"trucks"}],
                "synonyms":["Fleet size"]}
                """));
            model = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        }
        return model;
    }

    private static object CopySample(OntologyModel model, Type type)
    {
        JsonNodeBackedModel source = Objects(model).First(item => type.IsInstanceOfType(item));
        JsonObject json = source.ToJsonObject();
        json["newChildMarker"] = "preserved";
        return Activator.CreateInstance(source.GetType(), BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, args: new object[] { json }, culture: null)!;
    }

    private static JsonNode ValueNode(object value) =>
        value is JsonNodeBackedModel model ? model.ToJsonObject() : JsonSerializer.SerializeToNode(value)!;

    private static IEnumerable<JsonNodeBackedModel> Objects(JsonNodeBackedModel root)
    {
        var seen = new HashSet<JsonObject>();
        var remaining = new Stack<JsonNodeBackedModel>();
        remaining.Push(root);
        while (remaining.Count > 0)
        {
            JsonNodeBackedModel item = remaining.Pop();
            if (!seen.Add(item.Node))
            {
                continue;
            }
            yield return item;
            foreach (PropertyInfo property in item.GetType().GetProperties())
            {
                if (typeof(JsonNodeBackedModel).IsAssignableFrom(property.PropertyType)
                    && property.GetValue(item) is JsonNodeBackedModel child)
                {
                    remaining.Push(child);
                }
                else if (property.PropertyType.IsGenericType
                    && property.PropertyType.GetGenericTypeDefinition() == typeof(IList<>))
                {
                    foreach (object entry in (IEnumerable)property.GetValue(item)!)
                    {
                        if (entry is JsonNodeBackedModel model)
                        {
                            remaining.Push(model);
                        }
                    }
                }
            }
        }
    }

    private static List<object> PathOf(JsonNode node)
    {
        var result = new List<object>();
        while (node.Parent is JsonNode parent)
        {
            result.Add(parent is JsonArray array
                ? array.IndexOf(node)
                : ((JsonObject)parent).First(pair => ReferenceEquals(pair.Value, node)).Key);
            node = parent;
        }
        result.Reverse();
        return result;
    }

    private static JsonNode? At(JsonNode root, IEnumerable<object> path) =>
        path.Aggregate<object, JsonNode?>(root, (node, segment) =>
            segment is int index ? node![index] : node![(string)segment]);

}
