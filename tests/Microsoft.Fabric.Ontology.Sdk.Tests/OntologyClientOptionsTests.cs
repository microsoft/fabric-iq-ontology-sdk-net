// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure.Core;
using Azure.Core.Pipeline;
using Moq;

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

    [Test]
    public void AddPolicy_Records_Policy_In_CustomPolicies()
    {
        var options = new OntologyClientOptions();
        var policy = new Mock<HttpPipelinePolicy>().Object;

        options.AddPolicy(policy, HttpPipelinePosition.PerCall);

        Assert.That(options.CustomPolicies, Has.Count.EqualTo(1));
        Assert.That(options.CustomPolicies[0].Policy, Is.SameAs(policy));
        Assert.That(options.CustomPolicies[0].Position, Is.EqualTo(HttpPipelinePosition.PerCall));
    }

    [Test]
    public void AddPolicy_Records_Multiple_Policies_In_Order()
    {
        var options = new OntologyClientOptions();
        var perCallPolicy = new Mock<HttpPipelinePolicy>().Object;
        var perRetryPolicy = new Mock<HttpPipelinePolicy>().Object;

        options.AddPolicy(perCallPolicy, HttpPipelinePosition.PerCall);
        options.AddPolicy(perRetryPolicy, HttpPipelinePosition.PerRetry);

        Assert.That(options.CustomPolicies, Has.Count.EqualTo(2));
        Assert.That(options.CustomPolicies[0].Policy, Is.SameAs(perCallPolicy));
        Assert.That(options.CustomPolicies[0].Position, Is.EqualTo(HttpPipelinePosition.PerCall));
        Assert.That(options.CustomPolicies[1].Policy, Is.SameAs(perRetryPolicy));
        Assert.That(options.CustomPolicies[1].Position, Is.EqualTo(HttpPipelinePosition.PerRetry));
    }

    [Test]
    public void CustomPolicies_Is_Empty_When_No_Policies_Added()
    {
        var options = new OntologyClientOptions();

        Assert.That(options.CustomPolicies, Is.Empty);
    }
}
