// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Parsing;

/// <summary>
/// Normalizes an ontology TMSL++ (<c>model.bim</c>) JSON payload into the exact shape the
/// bundled Analysis Services Tabular Object Model (TOM) deserializer accepts.
/// </summary>
/// <remarks>
/// <para>
/// The ontology definition on the wire carries the ontology-layer extensions
/// (<c>entities</c>, <c>entityRelationships</c>) plus domain-only members that the current
/// TOM object model does not yet model. Two adjustments are required before TOM will parse it,
/// mirroring the backend workload's <c>ToTOMppDatabase</c> bridge:
/// </para>
/// <list type="number">
/// <item><description>
/// TOM's TMSL deserializer selects its object-model schema from the root
/// <c>compatibilityLevel</c> <em>before</em> it reads <c>model</c>. The ontology collections
/// only light up at the newest schema, so a <c>compatibilityLevel</c> of
/// <see cref="int.MaxValue"/> is injected ahead of <c>model</c>.
/// </description></item>
/// <item><description>
/// Collections and members TOM still rejects are stripped, and entity properties are reshaped
/// from the wire's <c>backingColumn</c> to TOM's <c>backingConfiguration.valueColumn</c>.
/// These members survive on the domain document; they simply do not round-trip through TOM.
/// </description></item>
/// </list>
/// <para>
/// This normalization is intentionally lossy for the TOM projection — it exists to demonstrate
/// that the SDK can parse TMDL++/TMSL++ definitions using the shared TOM++ engine, not to
/// preserve full domain fidelity.
/// </para>
/// </remarks>
internal static class OntologyDefinitionNormalizer
{
    private const string CompatibilityLevelPropertyName = "compatibilityLevel";
    private const string ModelPropertyName = "model";

    // Ontology-layer collections TOM does not accept at any compatibility level yet.
    private static readonly string[] UnsupportedModelCollections = { "rules" };

    // Entity members the current TOM Entity type does not expose.
    private static readonly string[] UnsupportedEntityMembers =
        { "description", "keyProperties", "additionalBackingTables", "annotations", "synonyms" };

    // Entity-property members the current TOM Property type does not expose.
    private static readonly string[] UnsupportedPropertyMembers =
        { "description", "propertyType", "annotations", "synonyms" };

    // EntityRelationship members the current TOM EntityRelationship type does not expose.
    private static readonly string[] UnsupportedEntityRelationshipMembers =
        { "annotations", "synonyms" };

    /// <summary>
    /// Rewrites the supplied <c>model.bim</c> JSON into a TOM-parseable payload.
    /// </summary>
    /// <param name="modelBimJson">The raw ontology TMSL++ JSON.</param>
    /// <returns>The normalized JSON string.</returns>
    /// <exception cref="ArgumentException">The payload is null, empty, or not a JSON object.</exception>
    public static string Normalize(string modelBimJson)
    {
        if (string.IsNullOrWhiteSpace(modelBimJson))
        {
            throw new ArgumentException("The model.bim payload must not be null or empty.", nameof(modelBimJson));
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(modelBimJson);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new ArgumentException("The model.bim payload is not valid JSON.", nameof(modelBimJson), ex);
        }

        if (parsed is not JsonObject root)
        {
            throw new ArgumentException("The model.bim payload must be a JSON object.", nameof(modelBimJson));
        }

        if (root[ModelPropertyName] is JsonObject model)
        {
            NormalizeModel(model);
        }

        return HoistMaxCompatibilityLevel(root).ToJsonString();
    }

    private static void NormalizeModel(JsonObject model)
    {
        foreach (var collection in UnsupportedModelCollections)
        {
            model.Remove(collection);
        }

        if (model["entities"] is JsonArray entities)
        {
            foreach (var node in entities.OfType<JsonObject>())
            {
                NormalizeEntity(node);
            }
        }

        if (model["entityRelationships"] is JsonArray entityRelationships)
        {
            foreach (var node in entityRelationships.OfType<JsonObject>())
            {
                NormalizeEntityRelationship(node);
            }
        }
    }

    private static void NormalizeEntity(JsonObject entity)
    {
        foreach (var member in UnsupportedEntityMembers)
        {
            entity.Remove(member);
        }

        if (entity["properties"] is JsonArray properties)
        {
            foreach (var node in properties.OfType<JsonObject>())
            {
                NormalizeEntityProperty(node);
            }
        }
    }

    private static void NormalizeEntityProperty(JsonObject property)
    {
        foreach (var member in UnsupportedPropertyMembers)
        {
            property.Remove(member);
        }

        // The wire models the backing column as `backingColumn`; the current TOM object model
        // nests it under `backingConfiguration.valueColumn`. Reshape so TOM accepts it.
        if (property["backingColumn"] is JsonNode backingColumn)
        {
            var valueColumn = backingColumn.DeepClone();
            property.Remove("backingColumn");
            property["backingConfiguration"] = new JsonObject { ["valueColumn"] = valueColumn };
        }
    }

    private static void NormalizeEntityRelationship(JsonObject entityRelationship)
    {
        foreach (var member in UnsupportedEntityRelationshipMembers)
        {
            entityRelationship.Remove(member);
        }

        if (entityRelationship["backingConfiguration"] is JsonObject backingConfiguration)
        {
            backingConfiguration.Remove("annotations");
        }
    }

    // Rebuilds the root with compatibilityLevel = int.MaxValue positioned first, because TOM's
    // forward-only deserializer selects the schema from compatibilityLevel before reading `model`.
    private static JsonObject HoistMaxCompatibilityLevel(JsonObject root)
    {
        var payload = new JsonObject { [CompatibilityLevelPropertyName] = int.MaxValue };
        foreach (var pair in root.ToList())
        {
            if (string.Equals(pair.Key, CompatibilityLevelPropertyName, StringComparison.Ordinal))
            {
                continue;
            }

            root.Remove(pair.Key);
            payload[pair.Key] = pair.Value;
        }

        return payload;
    }
}
