// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure.Core;

namespace Microsoft.FabricIQ.Ontology;

/// <summary>
/// Options for configuring the <see cref="OntologyClient"/>.
/// </summary>
public class OntologyClientOptions : ClientOptions
{
    private const ServiceVersion LatestVersion = ServiceVersion.V2025_01;

    /// <summary>
    /// Initializes a new instance of the <see cref="OntologyClientOptions"/> class.
    /// </summary>
    /// <param name="version">The service API version to use. Defaults to the latest supported version.</param>
    /// <exception cref="ArgumentException"><paramref name="version"/> is not a valid value.</exception>
    public OntologyClientOptions(ServiceVersion version = LatestVersion)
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
    /// The versions of the Fabric Ontology service supported by this client library.
    /// </summary>
    public enum ServiceVersion
    {
        /// <summary>
        /// The 2025-01 version of the Fabric Ontology service.
        /// </summary>
        V2025_01 = 1,
    }
}
