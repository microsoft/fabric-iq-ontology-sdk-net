// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

internal static class OntologyModelRequestSerializer
{
    internal static string Serialize(OntologyModel model)
    {
        OntologyModel requestModel = model.DeepClone();
        foreach (JsonObject modelBody in requestModel.Root
            .Where(property => property.Key.Equals(
                JsonPropertyNames.Model,
                StringComparison.OrdinalIgnoreCase))
            .Select(property => property.Value)
            .OfType<JsonObject>())
        {
            RemoveSplitQualifiedNameFields(modelBody);
        }

        return OntologyModelSerializer.Serialize(requestModel);
    }

    private static void RemoveSplitQualifiedNameFields(JsonObject modelBody)
    {
        foreach (KeyValuePair<string, JsonNode?> property in modelBody)
        {
            if (property.Value is not JsonArray collection)
            {
                continue;
            }

            if (property.Key.Equals(JsonPropertyNames.Metrics, StringComparison.OrdinalIgnoreCase))
            {
                RemoveSplitMetricQualifiedNameFields(collection);
                continue;
            }

            if (!HasQualifiedNames(property.Key))
            {
                continue;
            }

            foreach (JsonObject item in collection.OfType<JsonObject>())
            {
                RemoveExplicitSplitNameProperties(item);
            }
        }
    }

    private static void RemoveSplitMetricQualifiedNameFields(JsonArray metrics)
    {
        foreach (JsonNode? node in metrics)
        {
            if (node is not JsonObject metric
                || metric[JsonPropertyNames.Type] is not JsonValue typeValue
                || !typeValue.TryGetValue(out string? type)
                || !IsKnownMetricType(type))
            {
                continue;
            }

            RemoveExplicitSplitNameProperties(metric);
        }
    }

    private static bool HasQualifiedNames(string collectionName) =>
        collectionName.Equals(JsonPropertyNames.Entities, StringComparison.OrdinalIgnoreCase)
        || collectionName.Equals(JsonPropertyNames.EntityRelationships, StringComparison.OrdinalIgnoreCase)
        || collectionName.Equals(JsonPropertyNames.Rules, StringComparison.OrdinalIgnoreCase);

    private static bool IsKnownMetricType(string type) =>
        string.Equals(type, "explicit", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "enrichment", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "projected", StringComparison.OrdinalIgnoreCase);

    private static void RemoveExplicitSplitNameProperties(JsonObject item)
    {
        foreach (string propertyName in item.Select(property => property.Key).ToArray())
        {
            if (string.Equals(
                    propertyName,
                    JsonPropertyNames.Namespace,
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    propertyName,
                    JsonPropertyNames.DisplayName,
                    StringComparison.OrdinalIgnoreCase))
            {
                item.Remove(propertyName);
            }
        }
    }
}
