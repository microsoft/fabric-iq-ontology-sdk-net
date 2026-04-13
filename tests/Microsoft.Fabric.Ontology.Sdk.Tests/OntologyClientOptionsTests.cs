// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyClientOptionsTests
{
    [Test]
    public void Default_Version_Is_Latest()
    {
        var options = new OntologyClientOptions();

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V1));
    }

    [Test]
    public void Can_Specify_Version()
    {
        var options = new OntologyClientOptions(OntologyClientOptions.ServiceVersion.V1);

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V1));
    }

    [Test]
    public void Throws_On_Invalid_Version()
    {
        _ = Assert.Throws<ArgumentException>(() => new OntologyClientOptions(default));
    }
}
