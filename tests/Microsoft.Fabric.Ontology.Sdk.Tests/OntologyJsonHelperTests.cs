// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyJsonHelperTests
{
    // ─── JsonOptions tests ──────────────────────────────────────────────

    [Test]
    public void JsonOptions_Uses_CamelCase_Naming_Policy()
    {
        Assert.That(OntologyJsonHelper.JsonOptions.PropertyNamingPolicy,
            Is.EqualTo(JsonNamingPolicy.CamelCase));
    }

    [Test]
    public void JsonOptions_Is_Case_Insensitive_For_Deserialization()
    {
        Assert.That(OntologyJsonHelper.JsonOptions.PropertyNameCaseInsensitive, Is.True);
    }

    [Test]
    public void JsonOptions_Omits_Null_Values()
    {
        Assert.That(OntologyJsonHelper.JsonOptions.DefaultIgnoreCondition,
            Is.EqualTo(JsonIgnoreCondition.WhenWritingNull));
    }

    [Test]
    public void JsonOptions_Does_Not_Indent_Output()
    {
        Assert.That(OntologyJsonHelper.JsonOptions.WriteIndented, Is.False);
    }

    [Test]
    public void JsonOptions_MaxDepth_Is_10()
    {
        Assert.That(OntologyJsonHelper.JsonOptions.MaxDepth, Is.EqualTo(10));
    }

    [Test]
    public void JsonOptions_MaxDepth_Throws_On_Payloads_Deeper_Than_10()
    {
        // Build a JSON string that is 11 levels deep.
        string tooDeep = new string('[', 11) + "1" + new string(']', 11);
        Assert.That(
            () => JsonDocument.Parse(tooDeep, new JsonDocumentOptions { MaxDepth = OntologyJsonHelper.JsonOptions.MaxDepth }),
            Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void JsonOptions_Accepts_Payloads_At_Depth_10_Or_Less()
    {
        // Build a JSON string that is exactly 10 levels deep.
        string atLimit = new string('[', 10) + "1" + new string(']', 10);
        Assert.DoesNotThrow(() => JsonDocument.Parse(atLimit, new JsonDocumentOptions { MaxDepth = OntologyJsonHelper.JsonOptions.MaxDepth }));
    }

    [Test]
    public void JsonOptions_Serializes_Properties_In_CamelCase()
    {
        var model = new { MyProperty = "value", AnotherField = 42 };
        string json = JsonSerializer.Serialize(model, OntologyJsonHelper.JsonOptions);

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.TryGetProperty("myProperty", out _), Is.True,
            "Property should be serialized as 'myProperty' (camelCase).");
        Assert.That(doc.RootElement.TryGetProperty("anotherField", out _), Is.True,
            "Property should be serialized as 'anotherField' (camelCase).");
    }

    [Test]
    public void JsonOptions_Omits_Null_Properties_In_Serialized_Output()
    {
        var model = new { Name = "test", NullValue = (string?)null };
        string json = JsonSerializer.Serialize(model, OntologyJsonHelper.JsonOptions);

        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.TryGetProperty("nullValue", out _), Is.False,
            "Null property should be omitted from serialized output.");
    }

    // ─── BuildJsonArray tests ───────────────────────────────────────────

    [Test]
    public void BuildJsonArray_Empty_List_Returns_Empty_Array()
    {
        JsonElement result = OntologyJsonHelper.BuildJsonArray(
            new List<string>(),
            item => $"{{\"v\":\"{item}\"}}");

        Assert.That(result.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(result.GetArrayLength(), Is.EqualTo(0));
    }

    [Test]
    public void BuildJsonArray_Single_Item_Returns_Single_Element_Array()
    {
        JsonElement result = OntologyJsonHelper.BuildJsonArray(
            new List<string> { "hello" },
            item => $"{{\"v\":\"{item}\"}}");

        Assert.That(result.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(result.GetArrayLength(), Is.EqualTo(1));
        Assert.That(result[0].GetProperty("v").GetString(), Is.EqualTo("hello"));
    }

    [Test]
    public void BuildJsonArray_Multiple_Items_Preserves_Order()
    {
        var items = new List<int> { 10, 20, 30 };
        JsonElement result = OntologyJsonHelper.BuildJsonArray(
            items,
            item => $"{{\"n\":{item}}}");

        Assert.That(result.GetArrayLength(), Is.EqualTo(3));

        int index = 0;
        foreach (JsonElement element in result.EnumerateArray())
        {
            Assert.That(element.GetProperty("n").GetInt32(), Is.EqualTo(items[index]));
            index++;
        }
    }

    [Test]
    public void BuildJsonArray_Result_Is_Cloned_And_Independent()
    {
        // The result must be a standalone clone (not dependent on a disposed JsonDocument).
        JsonElement result = OntologyJsonHelper.BuildJsonArray(
            new List<string> { "a", "b" },
            item => $"{{\"key\":\"{item}\"}}");

        // Force GC to verify there are no dangling references to disposed documents.
        GC.Collect();
        GC.WaitForPendingFinalizers();

        // Should still be readable without throwing.
        Assert.That(result.GetArrayLength(), Is.EqualTo(2));
        Assert.That(result[0].GetProperty("key").GetString(), Is.EqualTo("a"));
        Assert.That(result[1].GetProperty("key").GetString(), Is.EqualTo("b"));
    }

    // ─── MergeWithRaw tests ─────────────────────────────────────────────

    [Test]
    public void MergeWithRaw_Null_RawJson_Returns_Only_Model_Json()
    {
        var model = new { Name = "test", Value = 42 };
        string result = OntologyJsonHelper.MergeWithRaw(model, null);

        using var doc = JsonDocument.Parse(result);
        Assert.That(doc.RootElement.TryGetProperty("name", out JsonElement nameEl), Is.True);
        Assert.That(nameEl.GetString(), Is.EqualTo("test"));
        Assert.That(doc.RootElement.TryGetProperty("value", out JsonElement valEl), Is.True);
        Assert.That(valEl.GetInt32(), Is.EqualTo(42));
    }

    [Test]
    public void MergeWithRaw_Appends_Unknown_Fields_From_RawJson()
    {
        var model = new { Name = "test" };
        const string rawJson = """{"name":"original","unknownField":"extra-value","anotherExtra":99}""";

        string result = OntologyJsonHelper.MergeWithRaw(model, rawJson);

        using var doc = JsonDocument.Parse(result);

        // Model fields present.
        Assert.That(doc.RootElement.TryGetProperty("name", out JsonElement nameEl), Is.True);
        Assert.That(nameEl.GetString(), Is.EqualTo("test"),
            "Model's own 'name' field should take precedence over rawJson.");

        // Unknown fields from rawJson appended.
        Assert.That(doc.RootElement.TryGetProperty("unknownField", out JsonElement unknownEl), Is.True,
            "Unknown field from rawJson should be appended.");
        Assert.That(unknownEl.GetString(), Is.EqualTo("extra-value"));

        Assert.That(doc.RootElement.TryGetProperty("anotherExtra", out JsonElement anotherEl), Is.True,
            "Second unknown field from rawJson should be appended.");
        Assert.That(anotherEl.GetInt32(), Is.EqualTo(99));
    }

    [Test]
    public void MergeWithRaw_Known_Fields_Are_Not_Duplicated_From_RawJson()
    {
        var model = new { Name = "model-value", Count = 5 };
        const string rawJson = """{"name":"raw-value","count":999,"extra":"preserved"}""";

        string result = OntologyJsonHelper.MergeWithRaw(model, rawJson);

        using var doc = JsonDocument.Parse(result);

        // Check that 'name' appears exactly once and has the model value.
        int nameCount = 0;
        string? nameValue = null;
        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Name == "name")
            {
                nameCount++;
                nameValue = prop.Value.GetString();
            }
        }

        Assert.That(nameCount, Is.EqualTo(1), "'name' should appear exactly once in the merged output.");
        Assert.That(nameValue, Is.EqualTo("model-value"),
            "Model value should take precedence over rawJson value for known fields.");

        // 'extra' should be preserved.
        Assert.That(doc.RootElement.TryGetProperty("extra", out _), Is.True);
    }

    [Test]
    public void MergeWithRaw_RawJson_That_Is_Not_An_Object_Is_Ignored()
    {
        var model = new { Name = "test" };

        // rawJson is a JSON array, not an object — unknown properties cannot be extracted.
        string result = OntologyJsonHelper.MergeWithRaw(model, """[1,2,3]""");

        using var doc = JsonDocument.Parse(result);
        Assert.That(doc.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(doc.RootElement.TryGetProperty("name", out JsonElement nameEl), Is.True);
        Assert.That(nameEl.GetString(), Is.EqualTo("test"));

        // No spurious extra properties.
        int propCount = 0;
        foreach (JsonProperty _ in doc.RootElement.EnumerateObject())
        {
            propCount++;
        }

        Assert.That(propCount, Is.EqualTo(1), "No extra properties should be injected when rawJson is not an object.");
    }

    [Test]
    public void MergeWithRaw_Null_Valued_Model_Property_Prevents_Raw_Injection()
    {
        // Even though 'description' is null in the model (and omitted from the serialized JSON),
        // it is still a "known field" — so the raw value must NOT be injected.
        var model = new { Name = "test", Description = (string?)null };
        const string rawJson = """{"name":"raw","description":"should-not-appear"}""";

        string result = OntologyJsonHelper.MergeWithRaw(model, rawJson);

        using var doc = JsonDocument.Parse(result);
        Assert.That(doc.RootElement.TryGetProperty("description", out _), Is.False,
            "'description' is a known field (even though null), so its raw value must not be re-injected.");
    }

    [Test]
    public void MergeWithRaw_Preserves_Unknown_Nested_Object_From_RawJson()
    {
        var model = new { Id = 1 };
        const string rawJson = """{"id":99,"nestedObject":{"key":"value","num":7}}""";

        string result = OntologyJsonHelper.MergeWithRaw(model, rawJson);

        using var doc = JsonDocument.Parse(result);
        Assert.That(doc.RootElement.TryGetProperty("nestedObject", out JsonElement nested), Is.True);
        Assert.That(nested.ValueKind, Is.EqualTo(JsonValueKind.Object));
        Assert.That(nested.GetProperty("key").GetString(), Is.EqualTo("value"));
        Assert.That(nested.GetProperty("num").GetInt32(), Is.EqualTo(7));
    }

    [Test]
    public void MergeWithRaw_Preserves_Unknown_Array_Field_From_RawJson()
    {
        var model = new { Name = "test" };
        const string rawJson = """{"name":"raw","tags":["a","b","c"]}""";

        string result = OntologyJsonHelper.MergeWithRaw(model, rawJson);

        using var doc = JsonDocument.Parse(result);
        Assert.That(doc.RootElement.TryGetProperty("tags", out JsonElement tags), Is.True);
        Assert.That(tags.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(tags.GetArrayLength(), Is.EqualTo(3));
    }

    // ─── ParseBigIntId tests ────────────────────────────────────────────

    [Test]
    public void ParseBigIntId_Number_Element_Returns_Long()
    {
        using var doc = JsonDocument.Parse("42");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.EqualTo(42L));
    }

    [Test]
    public void ParseBigIntId_Large_Number_Element_Returns_Long()
    {
        long expected = long.MaxValue;
        using var doc = JsonDocument.Parse(expected.ToString(CultureInfo.InvariantCulture));
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ParseBigIntId_String_Element_With_Valid_Long_Returns_Long()
    {
        using var doc = JsonDocument.Parse("""{"id":"12345"}""");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement.GetProperty("id"));

        Assert.That(result, Is.EqualTo(12345L));
    }

    [Test]
    public void ParseBigIntId_String_Element_With_Non_Numeric_Value_Returns_Null()
    {
        using var doc = JsonDocument.Parse("""{"id":"not-a-number"}""");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement.GetProperty("id"));

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_String_Element_With_Empty_String_Returns_Null()
    {
        using var doc = JsonDocument.Parse("""{"id":""}""");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement.GetProperty("id"));

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_Null_Element_Returns_Null()
    {
        using var doc = JsonDocument.Parse("null");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_Boolean_Element_Returns_Null()
    {
        using var doc = JsonDocument.Parse("true");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_Object_Element_Returns_Null()
    {
        using var doc = JsonDocument.Parse("""{"key":"value"}""");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_Array_Element_Returns_Null()
    {
        using var doc = JsonDocument.Parse("[1,2,3]");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ParseBigIntId_Zero_Returns_Zero()
    {
        using var doc = JsonDocument.Parse("0");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.EqualTo(0L));
    }

    [Test]
    public void ParseBigIntId_Negative_Number_Returns_Negative_Long()
    {
        using var doc = JsonDocument.Parse("-100");
        long? result = OntologyJsonHelper.ParseBigIntId(doc.RootElement);

        Assert.That(result, Is.EqualTo(-100L));
    }

    [Test]
    public void ParseBigIntId_String_Encoding_Of_Large_Id_Matches_Number_Encoding()
    {
        // Service may encode the same ID as either a number or a quoted string.
        const long id = 9007199254740993L; // > Number.MAX_SAFE_INTEGER in JS
        using var numDoc = JsonDocument.Parse(id.ToString(CultureInfo.InvariantCulture));
        using var strDoc = JsonDocument.Parse($"\"{id.ToString(CultureInfo.InvariantCulture)}\"");

        long? fromNumber = OntologyJsonHelper.ParseBigIntId(numDoc.RootElement);
        long? fromString = OntologyJsonHelper.ParseBigIntId(strDoc.RootElement);

        Assert.That(fromNumber, Is.EqualTo(id));
        Assert.That(fromString, Is.EqualTo(id));
        Assert.That(fromNumber, Is.EqualTo(fromString));
    }
}
