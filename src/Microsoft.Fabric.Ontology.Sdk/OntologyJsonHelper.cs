// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Low-level JSON utilities shared by the ontology serialization and deserialization code.
/// </summary>
internal static class OntologyJsonHelper
{
    /// <summary>
    /// Shared <see cref="JsonSerializerOptions"/> used throughout the SDK for serializing
    /// ontology payloads: camel-case property names, null values omitted, no indentation.
    /// </summary>
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    /// <summary>
    /// Serializes each item in <paramref name="items"/> to a JSON string using
    /// <paramref name="serializeItem"/>, concatenates the results into a single JSON array,
    /// and returns the array as a <see cref="JsonElement"/>. Parsing once for the whole array
    /// is more efficient than parsing and cloning one document per item.
    /// </summary>
    /// <remarks>
    /// <paramref name="serializeItem"/> must return a valid JSON object string for each item.
    /// </remarks>
    internal static JsonElement BuildJsonArray<T>(IList<T> items, Func<T, string> serializeItem)
    {
        var sb = new StringBuilder("[");
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append(serializeItem(items[i]));
        }

        sb.Append(']');
        using var doc = JsonDocument.Parse(sb.ToString());
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Serializes <paramref name="knownModel"/> to JSON, then appends any properties from
    /// <paramref name="rawJson"/> whose names are NOT in <paramref name="knownFields"/>.
    /// This preserves service-added unknown properties during round-trips (prevents property shearing).
    /// </summary>
    /// <remarks>
    /// <paramref name="knownFields"/> must use the exact casing that the service returns for each
    /// field name. JSON property names are case-sensitive, so the set uses ordinal comparison.
    /// </remarks>
    internal static string MergeWithRaw(object knownModel, string? rawJson, HashSet<string> knownFields)
    {
        string modelJson = JsonSerializer.Serialize(knownModel, JsonOptions);

        if (rawJson == null)
        {
            return modelJson;
        }

        var ms = new MemoryStream();
        using var writer = new Utf8JsonWriter(ms);

        writer.WriteStartObject();

        using (var modelDoc = JsonDocument.Parse(modelJson))
        {
            foreach (JsonProperty prop in modelDoc.RootElement.EnumerateObject())
            {
                prop.WriteTo(writer);
            }
        }

        using (var rawDoc = JsonDocument.Parse(rawJson))
        {
            if (rawDoc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in rawDoc.RootElement.EnumerateObject())
                {
                    if (!knownFields.Contains(prop.Name))
                    {
                        prop.WriteTo(writer);
                    }
                }
            }
        }

        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>
    /// Parses a BigInt ID from a JSON element that might be encoded as a number or a string.
    /// </summary>
    internal static long? ParseBigIntId(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetInt64();
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            string? str = element.GetString();
            if (str != null && long.TryParse(str, out long val))
            {
                return val;
            }
        }

        return null;
    }
}
