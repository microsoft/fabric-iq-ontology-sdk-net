// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class SchemaCoverageTests
{
    private static JsonObject Inventory => (JsonObject)JsonNode.Parse(
        File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "schema-coverage.json")))!;

    public static IEnumerable<string> ContractObjects =>
        ((JsonArray)Inventory["objects"]!).Select(node => node!["id"]!.GetValue<string>());

    [TestCaseSource(nameof(ContractObjects))]
    public void Every_Contract_Member_Has_A_Public_Typed_Path(string id)
    {
        JsonObject inventory = Inventory;
        JsonObject entry = (JsonObject)((JsonArray)inventory["objects"]!)
            .Single(node => node!["id"]!.GetValue<string>() == id)!;
        string name = entry["api"]!.GetValue<string>();
        Type? type = typeof(OntologyModel).Assembly.GetType($"Microsoft.Fabric.Ontology.Sdk.Models.{name}");

        Assert.That(type, Is.Not.Null, $"Missing public model {name} for {entry["path"]}");
        Assert.That(type!.IsPublic, Is.True);
        Assert.That(inventory["sources"]![entry["source"]!.GetValue<string>()], Is.Not.Null);

        foreach (string access in new[] { "editable", "readOnly" })
        {
            if (entry[access] is not JsonObject members)
            {
                continue;
            }

            foreach (KeyValuePair<string, JsonNode?> member in members)
            {
                string apiName = member.Value!.GetValue<string>();
                PropertyInfo? property = type.GetProperty(apiName);
                Assert.That(property, Is.Not.Null, $"{name}.{apiName} must cover {member.Key}");
                Assert.That(property!.GetMethod?.IsPublic, Is.True);
                Assert.That(property.PropertyType, Is.Not.EqualTo(typeof(JsonObject)));
                Assert.That(property.PropertyType, Is.Not.EqualTo(typeof(JsonNode)));
                if (access == "editable")
                {
                    bool isMutableCollection = property.PropertyType.IsGenericType
                        && property.PropertyType.GetGenericTypeDefinition() == typeof(IList<>);
                    Assert.That(property.SetMethod?.IsPublic == true || isMutableCollection,
                        Is.True, $"{name}.{apiName} is not editable");
                }
            }
        }
    }

    [Test]
    public void Coverage_Inventory_Has_No_Unclassified_Authoring_Entries()
    {
        JsonObject inventory = Inventory;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonObject entry in ((JsonArray)inventory["objects"]!).Cast<JsonObject>())
        {
            Assert.That(ids.Add(entry["id"]!.GetValue<string>()), Is.True);
            Assert.That(entry["editable"], Is.InstanceOf<JsonObject>());
            Assert.That(entry["path"]!.GetValue<string>(), Is.Not.Empty);
            Assert.That(entry["api"]!.GetValue<string>(), Is.Not.Empty);
        }

        foreach (JsonObject exclusion in ((JsonArray)inventory["exclusions"]!).Cast<JsonObject>())
        {
            Assert.That(exclusion["access"]!.GetValue<string>(), Is.AnyOf("outOfScope", "serviceOwned"));
            Assert.That(exclusion["reason"]!.GetValue<string>(), Is.Not.Empty);
            Assert.That(inventory["sources"]![exclusion["source"]!.GetValue<string>()], Is.Not.Null);
        }

        foreach (KeyValuePair<string, JsonNode?> variant in (JsonObject)inventory["unknownVariants"]!)
        {
            Type? type = typeof(OntologyModel).Assembly.GetType(
                $"Microsoft.Fabric.Ontology.Sdk.Models.{variant.Value!.GetValue<string>()}");
            Assert.That(type, Is.Not.Null, $"Missing explicit unknown variant for {variant.Key}");
        }
    }
}
