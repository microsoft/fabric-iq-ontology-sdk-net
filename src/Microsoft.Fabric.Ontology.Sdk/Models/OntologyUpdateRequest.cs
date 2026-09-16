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
        ValidateEntityNames(request.Root);
        RemoveNameProjections(request.Root);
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

    private static void ValidateEntityNames(JsonObject root)
    {
        if ((root[JsonPropertyNames.Model] as JsonObject)?[JsonPropertyNames.Entities] is not JsonArray entities)
        {
            return;
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < entities.Count; index++)
        {
            if (entities[index] is not JsonObject entity)
            {
                continue;
            }

            string? name = Discriminator.Read(entity, JsonPropertyNames.Name);
            if (!OntologyQualifiedName.TryParse(name, out OntologyQualifiedName qualified))
            {
                throw new InvalidOperationException(
                    $"model.entities[{index}].name must be a non-empty canonical entity name before update.");
            }

            string identity = string.Equals(qualified.Namespace, OntologyQualifiedName.DefaultNamespace, StringComparison.OrdinalIgnoreCase)
                ? new OntologyQualifiedName(OntologyQualifiedName.DefaultNamespace, qualified.DisplayName).ToString()
                : qualified.ToString();
            if (!names.Add(identity))
            {
                throw new InvalidOperationException($"The update contains duplicate canonical entity name '{name}'.");
            }
        }
    }

    private static void RemoveNameProjections(JsonObject root)
    {
        foreach (JsonObject model in root.Where(property =>
            property.Key.Equals(JsonPropertyNames.Model, StringComparison.OrdinalIgnoreCase))
            .Select(property => property.Value).OfType<JsonObject>())
        {
            foreach (KeyValuePair<string, JsonNode?> collection in model)
            {
                if (!RejectsNameProjections(collection.Key) || collection.Value is not JsonArray items)
                {
                    continue;
                }

                foreach (JsonObject item in items.OfType<JsonObject>())
                {
                    string[] projections = item.Select(property => property.Key).Where(key =>
                        key.Equals(JsonPropertyNames.Namespace, StringComparison.OrdinalIgnoreCase)
                        || key.Equals(JsonPropertyNames.DisplayName, StringComparison.OrdinalIgnoreCase)).ToArray();
                    foreach (string key in projections)
                    {
                        item.Remove(key);
                    }
                }
            }
        }
    }

    private static bool RejectsNameProjections(string collection) =>
        collection.Equals(JsonPropertyNames.Entities, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.EntityRelationships, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.Rules, StringComparison.OrdinalIgnoreCase)
        || collection.Equals(JsonPropertyNames.Metrics, StringComparison.OrdinalIgnoreCase);
}
