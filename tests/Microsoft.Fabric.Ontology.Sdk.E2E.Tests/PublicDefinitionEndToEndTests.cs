// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;
using FabricCreateOntologyRequest = Microsoft.Fabric.Api.Ontology.Models.CreateOntologyRequest;
using FabricItemsClient = Microsoft.Fabric.Api.Ontology.ItemsClient;
using FabricOntology = Microsoft.Fabric.Api.Ontology.Models.Ontology;
using FabricOntologyClientOptions = Microsoft.Fabric.Api.Ontology.OntologyClientOptions;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[TestFixture]
public class PublicDefinitionEndToEndTests
{
    [Test]
    [Explicit("Requires the Ontology public-definition private preview flight.")]
    public async Task Canonical_And_Expanded_Definition_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        TokenCredential credential = E2EConfiguration.BuildCredential(session.Mode);
        var transport = session.CreateTransport();
        var options = new OntologyClientOptions
        {
            Transport = transport
        };
        OntologyClient client = configuration.CreateClient(credential, options);
        var itemsClient = new FabricItemsClient(
            credential,
            new Uri(configuration.Endpoint + "/v1"),
            new FabricOntologyClientOptions { Transport = transport });
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        string displayName = session.GenerateId("definition_sdk");

        Response<FabricOntology> created = await itemsClient.CreateOntologyAsync(
            workspaceId,
            new FabricCreateOntologyRequest(displayName)
            {
                Description = "Definition SDK E2E"
            }).ConfigureAwait(false);
        Guid ontologyId = created.Value.Id
            ?? throw new InvalidOperationException("The create response did not contain an ontology id.");

        try
        {
            Response<OntologyModel> canonicalResponse = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);
            OntologyModel firstEdit = canonicalResponse.Value;
            firstEdit.Description = "First SDK update";

            Operation<OntologyModel> firstUpdate = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                firstEdit).ConfigureAwait(false);
            OntologyModel secondEdit = firstUpdate.Value;
            secondEdit.Description = "Second SDK update";

            Operation<OntologyModel> secondUpdate = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                secondEdit).ConfigureAwait(false);
            Response<OntologyModel> finalCanonical = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);
            Response<OntologyModel> expanded = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId,
                new GetOntologyModelOptions { Expand = true }).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(secondUpdate.Value.Description, Is.EqualTo("Second SDK update"));
                Assert.That(finalCanonical.Value.Description, Is.EqualTo("Second SDK update"));
                Assert.That(expanded.Value, Is.Not.Null);
            });
        }
        finally
        {
            await itemsClient.DeleteOntologyAsync(workspaceId, ontologyId).ConfigureAwait(false);
        }
    }
}
