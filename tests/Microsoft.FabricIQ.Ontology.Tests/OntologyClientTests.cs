// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure;
using Azure.Core;
using Microsoft.FabricIQ.Ontology.Models;
using Moq;

namespace Microsoft.FabricIQ.Ontology.Tests;

[TestFixture]
public class OntologyClientTests
{
    [Test]
    public void Constructor_Throws_On_Null_Endpoint()
    {
        var credential = new Mock<TokenCredential>().Object;

        Assert.Throws<ArgumentNullException>(() => new OntologyClient(null!, credential));
    }

    [Test]
    public void Constructor_Throws_On_Null_Credential()
    {
        Assert.Throws<ArgumentNullException>(() => new OntologyClient(new Uri("https://api.fabric.microsoft.com"), null!));
    }

    [Test]
    public void Constructor_Accepts_Defaults()
    {
        var credential = new Mock<TokenCredential>().Object;

        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

        Assert.That(client.Endpoint, Is.EqualTo(new Uri("https://api.fabric.microsoft.com")));
    }

    [Test]
    public void Endpoint_Property_Is_Virtual_And_Mockable()
    {
        var expectedUri = new Uri("https://mock.fabric.microsoft.com");
        var mockClient = new Mock<OntologyClient>();
        mockClient.SetupGet(c => c.Endpoint).Returns(expectedUri);

        Assert.That(mockClient.Object.Endpoint, Is.EqualTo(expectedUri));
    }

    [Test]
    public async Task GetOntologyAsync_Is_Virtual_And_Mockable()
    {
        var definition = OntologyModelFactory.OntologyDefinition(
            id: "ont1",
            displayName: "Test Ontology");

        var mockResponse = new Mock<Response>();
        var mockClient = new Mock<OntologyClient>();
        mockClient
            .Setup(c => c.GetOntologyAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(definition, mockResponse.Object));

        Response<OntologyDefinition> result = await mockClient.Object.GetOntologyAsync("ws1", "item1");

        Assert.That(result.Value.Id, Is.EqualTo("ont1"));
        Assert.That(result.Value.DisplayName, Is.EqualTo("Test Ontology"));
    }

    [Test]
    public async Task SaveChangesAsync_Is_Virtual_And_Mockable()
    {
        var mockResponse = new Mock<Response>();
        mockResponse.SetupGet(r => r.Status).Returns(200);

        var mockClient = new Mock<OntologyClient>();
        mockClient
            .Setup(c => c.SaveChangesAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<OntologyDefinition>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockResponse.Object);

        var definition = new OntologyDefinition { DisplayName = "Updated" };

        Response response = await mockClient.Object.SaveChangesAsync("ws1", "item1", definition);

        Assert.That(response.Status, Is.EqualTo(200));
        mockClient.Verify(c => c.SaveChangesAsync("ws1", "item1", definition, default), Times.Once);
    }

    [Test]
    public void GetOntologyAsync_Throws_On_Null_WorkspaceId()
    {
        var credential = new Mock<TokenCredential>().Object;
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

        Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await client.GetOntologyAsync(null!, "item1"));
    }

    [Test]
    public void GetOntologyAsync_Throws_On_Null_ItemId()
    {
        var credential = new Mock<TokenCredential>().Object;
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

        Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await client.GetOntologyAsync("ws1", null!));
    }

    [Test]
    public void SaveChangesAsync_Throws_On_Null_Definition()
    {
        var credential = new Mock<TokenCredential>().Object;
        var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com"), credential);

        Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await client.SaveChangesAsync("ws1", "item1", null!));
    }
}
