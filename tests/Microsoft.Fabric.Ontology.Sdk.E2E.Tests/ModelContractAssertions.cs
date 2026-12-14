// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

internal static class ModelContractAssertions
{
    public static async Task AssertPersistedAsync(
        OntologyClient client,
        Guid workspaceId,
        Guid ontologyId,
        OntologyModel committed)
    {
        Response<OntologyModel> persisted = await client.GetOntologyModelAsync(
            workspaceId, ontologyId).ConfigureAwait(false);
        Assert.That(
            OntologyModelSerializer.SerializeNormalized(persisted.Value),
            Is.EqualTo(OntologyModelSerializer.SerializeNormalized(committed)),
            "An independent GET must return the committed model.");
        AssertExpandedResponse(committed);
        AssertExpandedResponse(persisted.Value);
    }

    public static void AssertExpandedResponse(OntologyModel model)
    {
        JsonObject document = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(document.ContainsKey("compatibilityLevel"), Is.False);
        JsonObject content = document["model"]!.AsObject();
        foreach (string collection in new[] { "entities", "entityRelationships", "rules", "metrics" })
        {
            foreach (JsonNode? item in content[collection]!.AsArray())
            {
                Assert.That(item!["namespace"]?.GetValue<string>(), Is.Not.Null.And.Not.Empty,
                    $"{collection} response must include namespace.");
                Assert.That(item["displayName"]?.GetValue<string>(), Is.Not.Null.And.Not.Empty,
                    $"{collection} response must include displayName.");
            }
        }
    }

    public static async Task AssertDeletedAsync(OntologyClient client, Guid workspaceId, Guid ontologyId)
    {
        try
        {
            await client.GetOntologyItemAsync(workspaceId, ontologyId).ConfigureAwait(false);
            Assert.Fail("Deleted ontology is still readable.");
        }
        catch (RequestFailedException error)
        {
            Assert.That(error.Status, Is.EqualTo(404));
        }
    }
}
