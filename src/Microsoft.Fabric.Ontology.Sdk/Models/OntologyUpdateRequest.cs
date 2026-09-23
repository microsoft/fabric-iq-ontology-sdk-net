// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

internal static class OntologyUpdateRequest
{
    internal static OntologyModel Prepare(OntologyModel model)
    {
        OntologyModel request = model.DeepClone();
        ValidateCompatibility(request.Root);
        RemoveDerivedNameFields(request.Root);
        return request;
    }

    private static void ValidateCompatibility(JsonObject root)
    {
        int? level = null;
        if (root.TryGetPropertyValue(JsonPropertyNames.CompatibilityLevel, out JsonNode? node))
        {
            if (node is not JsonValue value || !value.TryGetValue(out int number))
            {
                throw new InvalidOperationException("The update compatibilityLevel must be an integer.");
            }
            level = number;
            if (number < OntologyModelSerializer.MinimumSupportedCompatibilityLevel)
            {
                throw new NotSupportedException(
                    $"Updates require compatibility level {OntologyModelSerializer.MinimumSupportedCompatibilityLevel} or above.");
            }
        }

        if (root[JsonPropertyNames.Model] is not JsonObject model)
        {
            return;
        }

        bool hasOntology = model.Any(property =>
            OntologyModel.IsOntologyCollection(property.Key) && property.Value is JsonArray
            || property.Key == JsonPropertyNames.Relationships && property.Value is JsonArray relationships
                && relationships.OfType<JsonObject>().Any(relationship =>
                    Discriminator.Read(relationship, JsonPropertyNames.Type) == "multiColumn"));
        if (hasOntology && (!level.HasValue || level.Value < OntologyModelSerializer.OntologyPreviewCompatibilityLevel))
        {
            throw new NotSupportedException(
                $"Updates containing TMSL++ constructs require compatibility level {OntologyModelSerializer.OntologyPreviewCompatibilityLevel} or above.");
        }
    }

    private static void RemoveDerivedNameFields(JsonObject root)
    {
        foreach (JsonObject model in root.Where(property =>
            property.Key.Equals(JsonPropertyNames.Model, StringComparison.OrdinalIgnoreCase))
            .Select(property => property.Value).OfType<JsonObject>())
        {
            foreach (KeyValuePair<string, JsonNode?> collection in model)
            {
                if (!RejectsDerivedNameFields(collection.Key) || collection.Value is not JsonArray items)
                {
                    continue;
                }

                foreach (JsonObject item in items.OfType<JsonObject>())
                {
                    if (collection.Key.Equals(JsonPropertyNames.Metrics, StringComparison.OrdinalIgnoreCase)
                        && Discriminator.Read(item, JsonPropertyNames.Type) is not
                            ("explicit" or "enrichment" or "projected"))
                    {
                        continue;
                    }

                    string[] derivedFields = item.Select(property => property.Key).Where(key =>
                        key.Equals(JsonPropertyNames.Namespace, StringComparison.OrdinalIgnoreCase)
                        || key.Equals(JsonPropertyNames.DisplayName, StringComparison.OrdinalIgnoreCase)).ToArray();
                    foreach (string key in derivedFields)
                    {
                        item.Remove(key);
                    }
                }
            }
        }
    }

    private static bool RejectsDerivedNameFields(string collection) =>
        collection.Equals(JsonPropertyNames.Entities, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.EntityRelationships, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.Rules, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.Metrics, StringComparison.OrdinalIgnoreCase);
}
