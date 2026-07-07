// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Fabric.Ontology.Sdk.Tmsl;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class TmslPlusPlusCodecTests
{
    private static readonly string TestDataDir =
        Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "Tmsl");

    private static readonly string[] GoldenSamples =
    [
        "04-tom-native-serdes-demo.json",
    ];

    private static string ReadSample(string fileName) =>
        File.ReadAllText(Path.Combine(TestDataDir, fileName));

    [TestCaseSource(nameof(GoldenSamples))]
    public void Decode_Then_Encode_RoundTrips_Without_Loss(string fileName)
    {
        var codec = new TmslPlusPlusCodec();
        var original = ReadSample(fileName);

        var doc = codec.Decode(original);
        var encoded = codec.Encode(doc);

        using var originalDoc = JsonDocument.Parse(original);
        using var encodedDoc = JsonDocument.Parse(encoded);

        AssertJsonEquivalent(originalDoc.RootElement, encodedDoc.RootElement, "$");
    }

    [TestCaseSource(nameof(GoldenSamples))]
    public void Encode_Is_Stable_Across_A_Second_RoundTrip(string fileName)
    {
        var codec = new TmslPlusPlusCodec();

        var first = codec.Encode(codec.Decode(ReadSample(fileName)));
        var second = codec.Encode(codec.Decode(first));

        Assert.That(second, Is.EqualTo(first), "Encoding must be idempotent after the first round-trip.");
    }

    [Test]
    public void Decode_Real_ModelBim_Maps_Tables_Columns_And_Partitions()
    {
        var doc = new TmslPlusPlusCodec().Decode(ReadSample("04-tom-native-serdes-demo.json"));

        Assert.That(doc.Model, Is.Not.Null);
        Assert.That(doc.Model!.Name, Is.EqualTo("SalesModel"));

        var table = doc.Model.Tables!.Single();
        Assert.That(table.Name, Is.EqualTo("Sales"));
        var columnNames = table.Columns!.Select(c => c.Name).ToList();
        Assert.That(columnNames, Has.Count.EqualTo(3));
        Assert.That(columnNames, Does.Contain("OrderId"));
        Assert.That(columnNames, Does.Contain("Product"));
        Assert.That(columnNames, Does.Contain("Amount"));
        Assert.That(table.Partitions!.Single().Source!.Type, Is.EqualTo("m"));

        // measures are not strongly typed yet — they must survive via extension data.
        Assert.That(table.AdditionalProperties, Is.Not.Null);
        Assert.That(table.AdditionalProperties!.ContainsKey("measures"), Is.True);
    }

    [Test]
    public void Decode_Real_ModelBim_Maps_Entities_With_TomNative_Shape()
    {
        var doc = new TmslPlusPlusCodec().Decode(ReadSample("04-tom-native-serdes-demo.json"));

        var entity = doc.Model!.Entities!.Single();
        Assert.That(entity.Name, Is.EqualTo("Sales"));
        Assert.That(entity.BackingTable, Is.EqualTo("Sales"));

        // TOM serializes DisplayNameProperty as a singular name string.
        Assert.That(entity.DisplayNameProperty, Is.EqualTo("Product"));
        Assert.That(entity.LineageTag, Is.EqualTo("d6205fde-aa1f-4ea6-8b36-28ca517d7c5a"));

        var orderId = entity.Properties!.Single(p => p.Name == "OrderId");
        Assert.That(orderId.DataType, Is.EqualTo("int64"));

        // TOM serializes BackingColumn as an object reference { table, column }.
        Assert.That(orderId.BackingColumn, Is.Not.Null);
        Assert.That(orderId.BackingColumn!.Table, Is.EqualTo("Sales"));
        Assert.That(orderId.BackingColumn.Column, Is.EqualTo("OrderId"));
    }

    [Test]
    public void Decode_Preserves_Unknown_Members_Via_ExtensionData()
    {
        const string json = """
        {
          "model": {
            "tables": [],
            "futureMember": { "nested": true, "count": 3 }
          },
          "topLevelUnknown": "keep-me"
        }
        """;

        var codec = new TmslPlusPlusCodec();
        var encoded = codec.Encode(codec.Decode(json));

        using var parsed = JsonDocument.Parse(encoded);
        Assert.That(parsed.RootElement.TryGetProperty("topLevelUnknown", out var top), Is.True);
        Assert.That(top.GetString(), Is.EqualTo("keep-me"));
        Assert.That(parsed.RootElement.GetProperty("model").TryGetProperty("futureMember", out _), Is.True);
    }

    [Test]
    public void Decode_Rejects_Empty_Payload()
    {
        var codec = new TmslPlusPlusCodec();
        Assert.Throws<System.ArgumentException>(() => codec.Decode(""));
        Assert.Throws<System.ArgumentException>(() => codec.Decode("   "));
    }

    // Recursively compares two JSON elements for semantic equality, ignoring object key
    // ordering and insignificant whitespace. Numbers are compared by their raw text.
    private static void AssertJsonEquivalent(JsonElement expected, JsonElement actual, string path)
    {
        Assert.That(actual.ValueKind, Is.EqualTo(expected.ValueKind), $"Kind mismatch at {path}");

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                var expectedProps = expected.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                var actualProps = actual.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
                Assert.That(
                    actualProps.Keys.OrderBy(k => k, System.StringComparer.Ordinal),
                    Is.EqualTo(expectedProps.Keys.OrderBy(k => k, System.StringComparer.Ordinal)),
                    $"Object keys differ at {path}");
                foreach (var kvp in expectedProps)
                {
                    AssertJsonEquivalent(kvp.Value, actualProps[kvp.Key], $"{path}.{kvp.Key}");
                }

                break;

            case JsonValueKind.Array:
                var expectedItems = expected.EnumerateArray().ToList();
                var actualItems = actual.EnumerateArray().ToList();
                Assert.That(actualItems.Count, Is.EqualTo(expectedItems.Count), $"Array length differs at {path}");
                for (var i = 0; i < expectedItems.Count; i++)
                {
                    AssertJsonEquivalent(expectedItems[i], actualItems[i], $"{path}[{i}]");
                }

                break;

            case JsonValueKind.Number:
                Assert.That(actual.GetRawText(), Is.EqualTo(expected.GetRawText()), $"Number differs at {path}");
                break;

            case JsonValueKind.String:
                Assert.That(actual.GetString(), Is.EqualTo(expected.GetString()), $"String differs at {path}");
                break;

            default:
                Assert.That(actual.GetRawText(), Is.EqualTo(expected.GetRawText()), $"Value differs at {path}");
                break;
        }
    }
}
