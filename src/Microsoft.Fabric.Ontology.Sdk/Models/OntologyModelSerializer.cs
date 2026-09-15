// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Serializes and deserializes authoritative TMSL++ JSON documents.
/// </summary>
public static class OntologyModelSerializer
{
    /// <summary>
    /// Gets the minimum compatibility level supported by this SDK.
    /// </summary>
    public static readonly int MinimumSupportedCompatibilityLevel = 1700;

    /// <summary>
    /// Gets the preview compatibility level required when authoring ontology constructs.
    /// </summary>
    public static readonly int OntologyPreviewCompatibilityLevel = 1000000;

    /// <summary>
    /// Deserializes a TMSL++ JSON document.
    /// </summary>
    public static OntologyModel Deserialize(string json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }
        JsonNode? node = JsonNode.Parse(json);
        return CreateModel(node);
    }

    /// <summary>
    /// Deserializes a TMSL++ JSON document from a stream.
    /// </summary>
    public static OntologyModel Deserialize(Stream stream)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        JsonNode? node = JsonNode.Parse(stream);
        return CreateModel(node);
    }

    /// <summary>
    /// Deserializes a UTF-8 TMSL++ JSON document.
    /// </summary>
    public static OntologyModel Deserialize(byte[] utf8Json)
    {
        if (utf8Json is null)
        {
            throw new ArgumentNullException(nameof(utf8Json));
        }

        using var stream = new MemoryStream(utf8Json, writable: false);
        return Deserialize(stream);
    }

    /// <summary>
    /// Deserializes a TMSL++ JSON document.
    /// </summary>
    public static OntologyModel Deserialize(JsonDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        return Deserialize(document.RootElement);
    }

    /// <summary>
    /// Deserializes a TMSL++ JSON document.
    /// </summary>
    public static OntologyModel Deserialize(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The ontology definition must be a JSON object.");
        }

        return CreateModel(JsonNode.Parse(element.GetRawText()));
    }

    /// <summary>
    /// Deserializes a TMSL++ JSON object.
    /// </summary>
    public static OntologyModel Deserialize(JsonObject json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }

        return CreateModel(Clone(json));
    }

    /// <summary>
    /// Serializes a model to TMSL++ JSON.
    /// </summary>
    public static string Serialize(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        ValidateForSerialization(model);
        return model.Root.ToJsonString();
    }

    /// <summary>
    /// Serializes a model to a stream as UTF-8 TMSL++ JSON.
    /// </summary>
    public static void Serialize(Stream stream, OntologyModel model)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        ValidateForSerialization(model);
        using var writer = new Utf8JsonWriter(stream);
        model.Root.WriteTo(writer);
    }

    /// <summary>
    /// Serializes a model to UTF-8 TMSL++ JSON.
    /// </summary>
    public static byte[] SerializeToUtf8Bytes(OntologyModel model)
    {
        return Encoding.UTF8.GetBytes(Serialize(model));
    }

    /// <summary>
    /// Serializes a model to an owned JSON object.
    /// </summary>
    public static JsonObject SerializeToJsonObject(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        ValidateForSerialization(model);
        return (JsonObject)Clone(model.Root);
    }

    /// <summary>
    /// Serializes a model to normalized JSON with ordinally sorted object properties.
    /// </summary>
    public static string SerializeNormalized(OntologyModel model)
    {
        return NormalizeToJsonObject(model).ToJsonString();
    }

    /// <summary>
    /// Serializes a model to normalized UTF-8 JSON.
    /// </summary>
    public static byte[] SerializeNormalizedToUtf8Bytes(OntologyModel model)
    {
        return Encoding.UTF8.GetBytes(SerializeNormalized(model));
    }

    /// <summary>
    /// Creates an owned JSON object with object properties sorted ordinally.
    /// </summary>
    public static JsonObject NormalizeToJsonObject(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }

        ValidateForSerialization(model);
        return (JsonObject)Normalize(model.Root)!;
    }

    private static OntologyModel CreateModel(JsonNode? node)
    {
        if (node is not JsonObject root)
        {
            throw new JsonException("The ontology definition must be a JSON object.");
        }

        GuardCompatibilityLevel(root);
        GuardOntologyCompatibilityLevel(root);
        OntologyEntityNameValidator.ValidateDeserializedModel(root);
        return new OntologyModel(root);
    }

    private static JsonNode? Normalize(JsonNode? node)
    {
        if (node is JsonObject valueObject)
        {
            var result = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> property in valueObject.OrderBy(
                property => property.Key,
                StringComparer.Ordinal))
            {
                result[property.Key] = Normalize(property.Value);
            }

            return result;
        }

        if (node is JsonArray valueArray)
        {
            var result = new JsonArray();
            foreach (JsonNode? item in valueArray)
            {
                result.Add(Normalize(item));
            }

            return result;
        }

        return node is null ? null : Clone(node);
    }

    private static JsonNode Clone(JsonNode node) => JsonNodeBackedModel.Clone(node);

    private static void ValidateForSerialization(OntologyModel model)
    {
        GuardOntologyCompatibilityLevel(model.Root);
        OntologyEntityNameValidator.ValidateSerializedModel(model.Root);
    }

    private static void GuardCompatibilityLevel(JsonObject root)
    {
        if (!root.TryGetPropertyValue(JsonPropertyNames.CompatibilityLevel, out JsonNode? node))
        {
            return;
        }

        if (node is not JsonValue value
            || !value.TryGetValue(out int compatibilityLevel))
        {
            throw new JsonException("The compatibility level must be an integer.");
        }

        if (compatibilityLevel < MinimumSupportedCompatibilityLevel)
        {
            throw new NotSupportedException(
                $"Compatibility level {compatibilityLevel} is not supported. "
                + $"The minimum supported compatibility level is "
                + $"{MinimumSupportedCompatibilityLevel}.");
        }
    }

    private static void GuardOntologyCompatibilityLevel(JsonObject root)
    {
        if (root[JsonPropertyNames.Model] is not JsonObject model
            || (model[JsonPropertyNames.Entities] is not JsonArray
                && model[JsonPropertyNames.EntityRelationships] is not JsonArray))
        {
            return;
        }

        if (root[JsonPropertyNames.CompatibilityLevel] is not JsonValue value
            || !value.TryGetValue(out int compatibilityLevel))
        {
            throw new JsonException(
                "A TMSL++ document must declare the ontology preview compatibility level.");
        }

        if (compatibilityLevel < OntologyPreviewCompatibilityLevel)
        {
            throw new NotSupportedException(
                $"Compatibility level {compatibilityLevel} does not support TMSL++ constructs. "
                + $"Use ontology preview compatibility level {OntologyPreviewCompatibilityLevel}.");
        }
    }
}
