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
            await ModelContractAssertions.AssertDeletedAsync(client, workspaceId, ontologyId).ConfigureAwait(false);
        }
    }

    [Test]
    [Category("PublicModel")]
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
            Assert.That(firstEdit.Name, Is.EqualTo(displayName));
            firstEdit.Description = "First SDK update";

            Operation<OntologyModel> firstUpdate = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                firstEdit).ConfigureAwait(false);
            Assert.Multiple(() =>
            {
                Assert.That(firstUpdate.Value.Name, Is.EqualTo(displayName));
                Assert.That(firstUpdate.Value.Description, Is.EqualTo("First SDK update"));
            });
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, ontologyId, firstUpdate.Value).ConfigureAwait(false);
            OntologyModel secondEdit = firstUpdate.Value;
            secondEdit.Description = "Second SDK update";

            Operation<OntologyModel> secondUpdate = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                secondEdit).ConfigureAwait(false);
            Assert.Multiple(() =>
            {
                Assert.That(secondUpdate.Value.Name, Is.EqualTo(displayName));
                Assert.That(secondUpdate.Value.Description, Is.EqualTo("Second SDK update"));
            });
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, ontologyId, secondUpdate.Value).ConfigureAwait(false);
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, ontologyId).ConfigureAwait(false);
            await ModelContractAssertions.AssertDeletedAsync(client, workspaceId, ontologyId).ConfigureAwait(false);
        }
    }
}
