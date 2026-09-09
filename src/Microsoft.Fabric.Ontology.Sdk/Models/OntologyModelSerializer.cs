// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Serializes and deserializes authoritative TMSL++ JSON documents.
/// </summary>
public static class OntologyModelSerializer
{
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
    /// Serializes a model to TMSL++ JSON.
    /// </summary>
    public static string Serialize(OntologyModel model)
    {
        if (model is null)
        {
            throw new ArgumentNullException(nameof(model));
        }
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
        using var writer = new Utf8JsonWriter(stream);
        model.Root.WriteTo(writer);
    }

    private static OntologyModel CreateModel(JsonNode? node)
    {
        return node is JsonObject root
            ? new OntologyModel(root)
            : throw new JsonException("The ontology definition must be a JSON object.");
    }
}
