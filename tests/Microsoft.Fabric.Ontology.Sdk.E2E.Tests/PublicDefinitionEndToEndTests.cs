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
    public async Task Item_Lifecycle_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        E2ERecordingVariables.Register(session, configuration);
        TokenCredential credential = E2EConfiguration.BuildCredential(session.Mode);
        var options = new OntologyClientOptions
        {
            Transport = session.CreateTransport()
        };
        OntologyClient client = configuration.CreateClient(credential, options);
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        string displayName = session.GenerateId("lifecycle_sdk");

        Response<OntologyItem> created = await client.CreateOntologyAsync(
            workspaceId,
            displayName,
            new CreateOntologyOptions
            {
                Description = "Ontology SDK lifecycle E2E"
            }).ConfigureAwait(false);
        Guid ontologyId = created.Value.Id;

        try
        {
            Response<OntologyItem> retrieved = await client.GetOntologyItemAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(created.Value.Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(retrieved.Value.Id, Is.EqualTo(ontologyId));
                Assert.That(retrieved.Value.WorkspaceId, Is.EqualTo(workspaceId));
                Assert.That(retrieved.Value.DisplayName, Is.EqualTo(displayName));
                Assert.That(retrieved.Value.Description, Is.EqualTo("Ontology SDK lifecycle E2E"));
            });
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, ontologyId).ConfigureAwait(false);
        }
    }

    [Test]
    public async Task Expanded_Definition_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        E2ERecordingVariables.Register(session, configuration);
        TokenCredential credential = E2EConfiguration.BuildCredential(session.Mode);
        var options = new OntologyClientOptions
        {
            Transport = session.CreateTransport()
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

            Operation<OntologyModel> firstUpdate = await client.CreateOrReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                firstEdit).ConfigureAwait(false);
            Response<OntologyModel> firstExpanded = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId).ConfigureAwait(false);
            OntologyModel secondEdit = firstExpanded.Value;
            secondEdit.Description = "Second SDK update";

            Operation<OntologyModel> secondUpdate = await client.CreateOrReplaceOntologyModelAsync(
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
                Assert.That(firstUpdate.Value.Description, Is.EqualTo("First SDK update"));
                Assert.That(initialResponse.Value, Is.Not.Null);
            });
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, ontologyId).ConfigureAwait(false);
        }
    }
}
