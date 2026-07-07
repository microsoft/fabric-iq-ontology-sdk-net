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
        "01-minimal-auto-projected.json",
        "02-explicit-full.json",
        "03-timeseries.json",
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
    public void Decode_Minimal_Sample_Maps_Tables_And_Relationships()
    {
        var doc = new TmslPlusPlusCodec().Decode(ReadSample("01-minimal-auto-projected.json"));

        Assert.That(doc.Model, Is.Not.Null);
        Assert.That(doc.Model!.Tables, Is.Not.Null.And.Not.Empty);
        Assert.That(doc.Model.Tables!.All(t => !string.IsNullOrEmpty(t.Name)), Is.True);
    }

    [Test]
    public void Decode_Explicit_Sample_Maps_Entities_With_Name_Based_References()
    {
        var doc = new TmslPlusPlusCodec().Decode(ReadSample("02-explicit-full.json"));

        Assert.That(doc.Model, Is.Not.Null);
        Assert.That(doc.Model!.Entities, Is.Not.Null.And.Not.Empty);

        var entity = doc.Model.Entities![0];
        Assert.That(entity.Name, Is.Not.Null.And.Not.Empty);
        Assert.That(entity.BackingTable, Is.Not.Null.And.Not.Empty);
        // v2 references properties by name (lists), not integer ids.
        Assert.That(entity.KeyProperties, Is.Not.Null.And.Not.Empty);
        Assert.That(entity.DisplayNameProperties, Is.Not.Null);
        Assert.That(entity.Properties, Is.Not.Null.And.Not.Empty);
        Assert.That(entity.Properties!.All(p => !string.IsNullOrEmpty(p.Name)), Is.True);
    }

    [Test]
    public void Decode_TimeSeries_Sample_Maps_AdditionalBackingTables()
    {
        var doc = new TmslPlusPlusCodec().Decode(ReadSample("03-timeseries.json"));

        var entities = doc.Model?.Entities;
        Assert.That(entities, Is.Not.Null.And.Not.Empty);

        var abt = entities!
            .Where(e => e.AdditionalBackingTables is not null)
            .SelectMany(e => e.AdditionalBackingTables!)
            .ToList();

        Assert.That(abt, Is.Not.Empty, "Expected at least one additionalBackingTables entry.");
        Assert.That(abt.Any(a => string.Equals(a.Type, "TimeSeries", System.StringComparison.Ordinal)), Is.True);

        var hasTimeSeriesProperty = entities!
            .Where(e => e.Properties is not null)
            .SelectMany(e => e.Properties!)
            .Any(p => string.Equals(p.PropertyType, "TimeSeries", System.StringComparison.Ordinal));
        Assert.That(hasTimeSeriesProperty, Is.True);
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
