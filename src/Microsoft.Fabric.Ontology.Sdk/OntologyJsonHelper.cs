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
    /// ontology payloads: camel-case property names, null values omitted, no indentation,
    /// and a max-depth guard against unreasonably deep payloads.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The deepest ontology part JSON observed in session recordings has a depth of 2
    /// (e.g. <c>properties[].id</c>, <c>metadata.type</c>). The most deeply-nested
    /// structure produced by the SDK is depth 3 (e.g. data-binding configuration's
    /// <c>sourceTableProperties.workspaceId</c>). A limit of 10 gives roughly 3× that
    /// maximum, providing comfortable headroom for future schema additions while still
    /// rejecting pathologically deep payloads that would indicate malformed data.
    /// </para>
    /// </remarks>
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
        MaxDepth = 10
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
        var stringBuilder = new StringBuilder("[");
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                stringBuilder.Append(',');
            }

            stringBuilder.Append(serializeItem(items[i]));
        }

        stringBuilder.Append(']');
        using var doc = JsonDocument.Parse(stringBuilder.ToString());
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Serializes <paramref name="knownModel"/> to JSON, then appends any properties from
    /// <paramref name="rawJson"/> that are not defined on <paramref name="knownModel"/>'s type.
    /// This preserves service-added unknown properties during round-trips (prevents property shearing).
    /// The set of "known" fields is derived automatically from <paramref name="knownModel"/>'s
    /// reflected property names using the shared camel-case naming policy, so it stays in sync
    /// with the anonymous object without any manually-maintained lists.
    /// </summary>
    internal static string MergeWithRaw(object knownModel, string? rawJson)
    {
        string modelJson = JsonSerializer.Serialize(knownModel, JsonOptions);

        if (rawJson == null)
        {
            return modelJson;
        }

        // Derive known field names from the model's reflected properties using the same camel-case
        // naming policy applied during serialization. Reflection returns all properties regardless of
        // their runtime value, so null-valued fields are correctly treated as "owned by the model"
        // and are not re-injected from rawJson.
        var knownFields = new HashSet<string>(StringComparer.Ordinal);
        foreach (System.Reflection.PropertyInfo prop in knownModel.GetType().GetProperties())
        {
            knownFields.Add(JsonNamingPolicy.CamelCase.ConvertName(prop.Name));
        }

        using var ms = new MemoryStream();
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
