// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.AnalysisServices.Tabular;
using Microsoft.Fabric.Ontology.Sdk.Parsing;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

/// <summary>
/// Demonstrates that the SDK can parse ontology definitions in both TMSL++ and TMDL++ form —
/// including the ontology-layer <c>entities</c>/<c>entityRelationships</c> extensions — using the
/// bundled TOM++-aware Analysis Services engine.
/// </summary>
[TestFixture]
public class OntologyDefinitionParserTests
{
    private static readonly TomOntologyDefinitionParser Parser = TomOntologyDefinitionParser.Instance;

    private static readonly string[] ExpectedSalesProperties = { "OrderId", "Product", "Amount" };

    private static string ReadTestData(string fileName)
    {
        string path = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", fileName);
        return File.ReadAllText(path);
    }

    [Test]
    public void ParseTmsl_RealCapture_ParsesCoreAndEntities()
    {
        Database database = Parser.ParseTmsl(ReadTestData("real-v4-edog.tmsl.json"));
        Model model = database.Model;

        Assert.Multiple(() =>
        {
            Assert.That(model.Tables, Has.Count.EqualTo(1), "core tables");
            Assert.That(model.Relationships, Has.Count.EqualTo(1), "core relationships");
            Assert.That(model.Entities, Has.Count.EqualTo(1), "ontology entities");
        });

        Entity entity = model.Entities.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entity.Name, Is.EqualTo("Holiday"));
            Assert.That(entity.BackingTable?.Name, Is.EqualTo("Holidays"));
            Assert.That(entity.Properties, Has.Count.EqualTo(1));
            Assert.That(entity.Properties.Single().Name, Is.EqualTo("CountryOrRegion"));
        });
    }

    [Test]
    public void ParseTmsl_TomNativeSample_ParsesAllEntityProperties()
    {
        Database database = Parser.ParseTmsl(ReadTestData("sales-demo.tmsl.json"));
        Model model = database.Model;

        Entity entity = model.Entities.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entity.Name, Is.EqualTo("Sales"));
            Assert.That(entity.BackingTable?.Name, Is.EqualTo("Sales"));
            Assert.That(
                entity.Properties.Select(p => p.Name),
                Is.EquivalentTo(ExpectedSalesProperties));
        });
    }

    [Test]
    public void ParseTmsl_NullOrEmpty_Throws()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<System.ArgumentException>(() => Parser.ParseTmsl(null!));
            Assert.Throws<System.ArgumentException>(() => Parser.ParseTmsl("   "));
        });
    }

    [Test]
    public void TmdlRoundTrip_PreservesEntities()
    {
        Database source = Parser.ParseTmsl(ReadTestData("sales-demo.tmsl.json"));

        IReadOnlyDictionary<string, string> parts = Parser.SerializeTmdl(source);

        // TMDL++ emits the ontology entities as their own parts under entities/.
        Assert.That(
            parts.Keys.Where(k => k.StartsWith("entities/", System.StringComparison.Ordinal)),
            Is.Not.Empty,
            "expected TMDL entity parts");

        Database roundTripped = Parser.ParseTmdl(parts);

        Entity entity = roundTripped.Model.Entities.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entity.Name, Is.EqualTo("Sales"));
            Assert.That(entity.Properties, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public void ParseTmdl_EmptyParts_Throws()
    {
        Assert.Throws<System.ArgumentException>(
            () => Parser.ParseTmdl(new Dictionary<string, string>()));
    }
}

/// <summary>
/// Unit tests for the TMSL++ JSON normalization that reshapes the wire document into the form
/// the TOM deserializer accepts.
/// </summary>
[TestFixture]
public class OntologyDefinitionNormalizerTests
{
    [Test]
    public void Normalize_HoistsMaxCompatibilityLevel()
    {
        string input = /*lang=json*/ "{\"compatibilityLevel\":1605,\"model\":{\"tables\":[]}}";

        JsonObject result = JsonNode.Parse(OntologyDefinitionNormalizer.Normalize(input))!.AsObject();

        Assert.That((int)result["compatibilityLevel"]!, Is.EqualTo(int.MaxValue));
    }

    [Test]
    public void Normalize_StripsRulesCollection()
    {
        string input = /*lang=json*/ "{\"model\":{\"tables\":[],\"rules\":[{\"name\":\"r1\"}]}}";

        JsonObject result = JsonNode.Parse(OntologyDefinitionNormalizer.Normalize(input))!.AsObject();

        Assert.That(result["model"]!.AsObject().ContainsKey("rules"), Is.False);
    }

    [Test]
    public void Normalize_ReshapesEntityBackingColumn()
    {
        string input = /*lang=json*/
            "{\"model\":{\"entities\":[{\"name\":\"E\",\"keyProperties\":[\"k\"]," +
            "\"properties\":[{\"name\":\"p\",\"backingColumn\":{\"table\":\"T\",\"column\":\"C\"}}]}]}}";

        JsonObject result = JsonNode.Parse(OntologyDefinitionNormalizer.Normalize(input))!.AsObject();
        JsonObject entity = result["model"]!["entities"]!.AsArray()[0]!.AsObject();
        JsonObject property = entity["properties"]!.AsArray()[0]!.AsObject();

        Assert.Multiple(() =>
        {
            Assert.That(entity.ContainsKey("keyProperties"), Is.False, "keyProperties stripped");
            Assert.That(property.ContainsKey("backingColumn"), Is.False, "backingColumn removed");
            Assert.That(
                property["backingConfiguration"]!["valueColumn"]!["column"]!.GetValue<string>(),
                Is.EqualTo("C"),
                "backingColumn reshaped to backingConfiguration.valueColumn");
        });
    }

    [Test]
    public void Normalize_InvalidJson_Throws()
    {
        Assert.Throws<System.ArgumentException>(() => OntologyDefinitionNormalizer.Normalize("not json"));
    }
}
