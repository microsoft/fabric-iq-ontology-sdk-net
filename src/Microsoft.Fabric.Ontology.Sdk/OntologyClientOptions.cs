// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure.Core;
using Azure.Core.Pipeline;

namespace Microsoft.Fabric.Ontology.Sdk;

/// <summary>
/// Options for configuring the <see cref="OntologyClient"/>.
/// </summary>
public class OntologyClientOptions : ClientOptions
{
    private const ServiceVersion _latestVersion = ServiceVersion.V1;

    private readonly List<(HttpPipelinePolicy Policy, HttpPipelinePosition Position)> _customPolicies = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="OntologyClientOptions"/> class.
    /// </summary>
    /// <param name="version">The service API version to use. Defaults to the latest supported version.</param>
    /// <exception cref="ArgumentException"><paramref name="version"/> is not a valid value.</exception>
    public OntologyClientOptions(ServiceVersion version = _latestVersion)
    {
        if (version == default)
        {
            throw new ArgumentException($"The service version {version} is not supported by this library.", nameof(version));
        }

        Version = version;
    }

    /// <summary>
    /// Gets the service API version used by this client.
    /// </summary>
    public ServiceVersion Version { get; }

    /// <summary>
    /// Adds a <see cref="HttpPipelinePolicy"/> to the client pipeline and records it so that it
    /// can be forwarded to the underlying Fabric client options.
    /// </summary>
    /// <param name="policy">The policy to add.</param>
    /// <param name="position">The position in the pipeline at which the policy should run.</param>
    /// <remarks>
    /// This method shadows <c>ClientOptions.AddPolicy</c> to intercept and record custom policies.
    /// Policies are tracked only when this method is called on an <see cref="OntologyClientOptions"/>
    /// reference. If the instance is cast to <see cref="ClientOptions"/> before calling
    /// <c>AddPolicy</c>, the base implementation will be invoked and the policy will not be forwarded
    /// to the underlying Fabric client. Always call <c>AddPolicy</c> on the
    /// <see cref="OntologyClientOptions"/> reference directly.
    /// </remarks>
    public new void AddPolicy(HttpPipelinePolicy policy, HttpPipelinePosition position)
    {
        base.AddPolicy(policy, position);
        _customPolicies.Add((policy, position));
    }

    /// <summary>
    /// Gets the custom policies that were added via <see cref="AddPolicy"/>.
    /// </summary>
    internal IReadOnlyList<(HttpPipelinePolicy Policy, HttpPipelinePosition Position)> CustomPolicies => _customPolicies;

    /// <summary>
    /// The versions of the Fabric Ontology service supported by this client library.
    /// </summary>
    public enum ServiceVersion
    {
        /// <summary>
        /// Service version "v1" of the Fabric Ontology service.
        /// </summary>
        V1 = 1,
    }
}
