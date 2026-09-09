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
    public async Task Canonical_And_Expanded_Definition_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        TokenCredential credential = E2EConfiguration.BuildCredential(session.Mode);
        var options = new OntologyClientOptions
        {
            Transport = session.CreateTransport()
        };
        OntologyClient client = configuration.CreateClient(credential, options);
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        string displayName = session.GenerateId("definition-sdk");

        Response<OntologyItem> created = await client.CreateOntologyAsync(
            workspaceId,
            displayName,
            new CreateOntologyOptions { Description = "Definition SDK E2E" }).ConfigureAwait(false);

        try
        {
            Response<OntologyModel> canonicalResponse = await client.GetOntologyModelAsync(
                workspaceId,
                created.Value.Id).ConfigureAwait(false);
            OntologyModel firstEdit = canonicalResponse.Value;
            firstEdit.Description = "First SDK update";

            Operation<OntologyModel> firstUpdate = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                created.Value.Id,
                firstEdit).ConfigureAwait(false);
            OntologyModel secondEdit = firstUpdate.Value;
            secondEdit.Description = "Second SDK update";

            Operation<OntologyModel> secondUpdate = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                created.Value.Id,
                secondEdit).ConfigureAwait(false);
            Response<OntologyModel> finalCanonical = await client.GetOntologyModelAsync(
                workspaceId,
                created.Value.Id).ConfigureAwait(false);
            Response<OntologyModel> expanded = await client.GetOntologyModelAsync(
                workspaceId,
                created.Value.Id,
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
            await client.DeleteOntologyAsync(workspaceId, created.Value.Id).ConfigureAwait(false);
        }
    }
}
