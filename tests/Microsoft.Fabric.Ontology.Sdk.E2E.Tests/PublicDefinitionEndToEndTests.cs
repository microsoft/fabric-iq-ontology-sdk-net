// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[TestFixture]
public class PublicDefinitionEndToEndTests
{
    [Test]
    [Explicit("Requires the Ontology public-definition private preview flight.")]
    public async Task Expanded_Definition_RoundTrip()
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
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        string displayName = session.GenerateId("definition_sdk");

        Response<OntologyItem> created = await client.CreateOntologyAsync(
            workspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "Definition SDK E2E"
            }).ConfigureAwait(false);
        Guid ontologyId = created.Value.Id;

        try
        {
            Response<OntologyModel> initialResponse = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);
            OntologyModel firstEdit = initialResponse.Value;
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
            Response<OntologyModel> finalResponse = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(secondUpdate.Value.Description, Is.EqualTo("Second SDK update"));
                Assert.That(finalResponse.Value.Description, Is.EqualTo("Second SDK update"));
                Assert.That(initialResponse.Value, Is.Not.Null);
            });
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, ontologyId).ConfigureAwait(false);
        }
    }
}
