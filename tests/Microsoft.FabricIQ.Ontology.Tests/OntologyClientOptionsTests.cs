// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.FabricIQ.Ontology.Tests;

[TestFixture]
public class OntologyClientOptionsTests
{
    [Test]
    public void Default_Version_Is_Latest()
    {
        var options = new OntologyClientOptions();

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V2025_01));
    }

    [Test]
    public void Can_Specify_Version()
    {
        var options = new OntologyClientOptions(OntologyClientOptions.ServiceVersion.V2025_01);

        Assert.That(options.Version, Is.EqualTo(OntologyClientOptions.ServiceVersion.V2025_01));
    }

    [Test]
    public void Throws_On_Invalid_Version()
    {
        Assert.Throws<ArgumentException>(() => new OntologyClientOptions(default));
    }
}
