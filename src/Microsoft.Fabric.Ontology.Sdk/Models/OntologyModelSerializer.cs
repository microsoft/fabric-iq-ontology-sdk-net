// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>Reads and writes the owned JSON document without validating a backend authoring contract.</summary>
/// <remarks>
/// Incomplete objects, unknown content, duplicate entity names and incoming compatibility values
/// are retained. Ordinary serialization preserves property and array order. The client prepares
/// a separate update-request clone for compatibility checks and removal of derived name projections.
/// Fabric validates entity names and other semantic authoring rules.
/// </remarks>
public static class OntologyModelSerializer
{
    /// <summary>Gets the minimum compatibility level accepted for outgoing updates, not for offline parsing.</summary>
    public static readonly int MinimumSupportedCompatibilityLevel = 1700;

    /// <summary>Gets the preview level used by new models and required for outgoing Ontology constructs.</summary>
    public static readonly int OntologyPreviewCompatibilityLevel = 1000000;

    /// <summary>Deserializes a JSON document without backend schema or authoring validation.</summary>
    /// <param name="json">The JSON document.</param>
    /// <returns>An editable model that owns the parsed JSON.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    /// <exception cref="JsonException">The JSON is invalid, exceeds the JSON depth limit, or has a non-object root.</exception>
    public static OntologyModel Deserialize(string json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }
        return CreateModel(JsonNode.Parse(json, documentOptions: JsonNodeBackedModel.DocumentOptions));
    }

    /// <summary>Deserializes UTF-8 JSON from a stream without backend schema or authoring validation.</summary>
    /// <param name="stream">The readable stream.</param>
    /// <returns>An editable model that owns the parsed JSON.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="JsonException">The JSON is invalid, exceeds the JSON depth limit, or has a non-object root.</exception>
    public static OntologyModel Deserialize(Stream stream)
    {
        if (stream is null)
        {
            throw new ArgumentNullException(nameof(stream));
        }
        return CreateModel(JsonNode.Parse(stream, documentOptions: JsonNodeBackedModel.DocumentOptions));
    }

    /// <summary>Deserializes UTF-8 JSON without backend schema or authoring validation.</summary>
    /// <param name="utf8Json">The UTF-8 document.</param>
    /// <returns>An editable model that owns the parsed JSON.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="utf8Json"/> is null.</exception>
    /// <exception cref="JsonException">The JSON is invalid, exceeds the JSON depth limit, or has a non-object root.</exception>
    public static OntologyModel Deserialize(byte[] utf8Json)
    {
        if (utf8Json is null)
        {
            throw new ArgumentNullException(nameof(utf8Json));
        }
        using var stream = new MemoryStream(utf8Json, writable: false);
        return Deserialize(stream);
    }

    /// <summary>Copies a JSON document into an editable model without backend validation.</summary>
    /// <param name="document">The document to copy.</param>
    /// <returns>A model backed by an independent JSON copy.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="JsonException">The root is not an object or exceeds the JSON depth limit.</exception>
    public static OntologyModel Deserialize(JsonDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }
        return Deserialize(document.RootElement);
    }

    /// <summary>Copies a JSON element into an editable model without backend validation.</summary>
    /// <param name="element">The object root to copy.</param>
    /// <returns>A model backed by an independent JSON copy.</returns>
    /// <exception cref="JsonException">The root is not an object or exceeds the JSON depth limit.</exception>
    public static OntologyModel Deserialize(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("The ontology definition must be a JSON object.");
        }
        return CreateModel(JsonNode.Parse(element.GetRawText(), documentOptions: JsonNodeBackedModel.DocumentOptions));
    }

    /// <summary>Copies a JSON object into an editable model without backend validation.</summary>
    /// <param name="json">The object to copy.</param>
    /// <returns>A model backed by an independent JSON copy.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
    public static OntologyModel Deserialize(JsonObject json)
    {
        if (json is null)
        {
            throw new ArgumentNullException(nameof(json));
        }
        return new OntologyModel((JsonObject)JsonNodeBackedModel.Clone(json));
    }

    /// <summary>Serializes the complete owned JSON without request preparation or backend validation.</summary>
    /// <param name="model">The model to serialize.</param>
    /// <returns>The JSON document, preserving property order, array order and values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static string Serialize(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        return model.Root.ToJsonString(JsonNodeBackedModel.JsonOptions);
    }

    /// <summary>Writes the complete owned JSON as UTF-8 without request preparation or backend validation.</summary>
    /// <param name="stream">The writable destination.</param>
    /// <param name="model">The model to serialize.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="model"/> is null.</exception>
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
        using var writer = new Utf8JsonWriter(stream);
        model.Root.WriteTo(writer);
    }

    /// <summary>Serializes the owned document to UTF-8 without backend validation.</summary>
    /// <param name="model">The model to serialize.</param>
    /// <returns>The complete UTF-8 document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static byte[] SerializeToUtf8Bytes(OntologyModel model) => Encoding.UTF8.GetBytes(Serialize(model));

    /// <summary>Copies the complete owned JSON without request preparation or backend validation.</summary>
    /// <param name="model">The model to copy.</param>
    /// <returns>An independent JSON object.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static JsonObject SerializeToJsonObject(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        return (JsonObject)JsonNodeBackedModel.Clone(model.Root);
    }

    /// <summary>Serializes with ordinally sorted object properties, without backend validation.</summary>
    /// <param name="model">The model to normalize.</param>
    /// <returns>Normalized JSON with unchanged array order and values. This is not service canonicalization.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static string SerializeNormalized(OntologyModel model) =>
        NormalizeToJsonObject(model).ToJsonString(JsonNodeBackedModel.JsonOptions);

    /// <summary>Serializes normalized UTF-8 JSON without backend validation.</summary>
    /// <param name="model">The model to normalize.</param>
    /// <returns>Normalized UTF-8 JSON, preserving array order and values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static byte[] SerializeNormalizedToUtf8Bytes(OntologyModel model) =>
        Encoding.UTF8.GetBytes(SerializeNormalized(model));

    /// <summary>Copies JSON with ordinally sorted object properties, without backend validation.</summary>
    /// <param name="model">The model to normalize.</param>
    /// <returns>An independent normalized object. Array order and values are unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
    public static JsonObject NormalizeToJsonObject(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
        return (JsonObject)Normalize(model.Root)!;
    }

    private static OntologyModel CreateModel(JsonNode? node) =>
        node is JsonObject root ? new OntologyModel(root)
        : throw new JsonException("The ontology definition must be a JSON object.");

    private static JsonNode? Normalize(JsonNode? node)
    {
        if (node is JsonObject valueObject)
        {
            var result = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> property in valueObject.OrderBy(property => property.Key, StringComparer.Ordinal))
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
        return node is null ? null : JsonNodeBackedModel.Clone(node);
    }
}
