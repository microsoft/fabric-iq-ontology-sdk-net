using System.Security.Cryptography.X509Certificates;
using Azure.Core;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

internal sealed class E2EConfiguration
{
    private const string DefaultEndpoint = "https://api.fabric.microsoft.com";
    private const string DefaultScope = "https://api.fabric.microsoft.com/.default";
    private const string PlaybackWorkspaceId = "00000000-0000-0000-0000-000000000000";

    public required string WorkspaceId { get; init; }
    public required string Endpoint { get; init; }
    public required string Scope { get; init; }
    public bool IncludeDefinitionOnCreate { get; init; } = true;
    public string? ExistingOntologyId { get; init; }

    public static E2EConfiguration Load(RecordedTestMode mode, IReadOnlyDictionary<string, string>? playbackVariables = null)
    {
        var configuredWorkspaceId = TestContext.Parameters.Get("WorkspaceId", default(string));
        var workspaceId = mode == RecordedTestMode.Playback
            ? TryGetPlaybackVariable(playbackVariables, "WorkspaceId") ?? configuredWorkspaceId ?? PlaybackWorkspaceId
            : configuredWorkspaceId;

        if (string.IsNullOrWhiteSpace(workspaceId))
        {
            throw new InvalidOperationException(
                "Missing workspace id. Set TestRunParameters WorkspaceId in runsettings.");
        }

        _ = Guid.Parse(workspaceId);

        var endpoint = TestContext.Parameters.Get("Endpoint", DefaultEndpoint);

        var scope = TestContext.Parameters.Get("Scope", DefaultScope);

        return new E2EConfiguration
        {
            WorkspaceId = workspaceId,
            Endpoint = endpoint.TrimEnd('/'),
            Scope = scope,
            IncludeDefinitionOnCreate = ReadBooleanParameter("IncludeDefinitionOnCreate", defaultValue: true),
            ExistingOntologyId = TestContext.Parameters.Get("ExistingOntologyId", default(string))
        };
    }

    public static TokenCredential BuildCredential(RecordedTestMode mode, string? scopeOverride = null)
    {
        if (mode == RecordedTestMode.Playback)
        {
            return new StaticBearerTokenCredential("playback-token");
        }

        var bearer = TestContext.Parameters.Get("BearerToken", default(string));

        if (!string.IsNullOrWhiteSpace(bearer))
        {
            return new StaticBearerTokenCredential(bearer);
        }

        var tenantId = TestContext.Parameters.Get("TenantId", default(string));
        var clientId = TestContext.Parameters.Get("ClientId", default(string));
        var clientSecret = TestContext.Parameters.Get("ClientSecret", default(string));
        var authorityHost = TestContext.Parameters.Get("AuthorityHost", default(string));

        TokenCredential inner;

        if (!string.IsNullOrWhiteSpace(tenantId)
            && !string.IsNullOrWhiteSpace(clientId)
            && !string.IsNullOrWhiteSpace(clientSecret))
        {
            var options = new ClientSecretCredentialOptions();
            if (!string.IsNullOrWhiteSpace(authorityHost))
            {
                options.AuthorityHost = new Uri(authorityHost);
            }

            inner = new ClientSecretCredential(tenantId, clientId, clientSecret, options);
        }
        else if (!string.IsNullOrWhiteSpace(tenantId)
            && !string.IsNullOrWhiteSpace(clientId)
            && (!string.IsNullOrWhiteSpace(TestContext.Parameters.Get("CertificatePath", default(string)))
                || !string.IsNullOrWhiteSpace(TestContext.Parameters.Get("CertificateThumbprint", default(string)))))
        {
            var certPath = TestContext.Parameters.Get("CertificatePath", default(string));
            var certThumbprint = TestContext.Parameters.Get("CertificateThumbprint", default(string));

            var certOptions = new ClientCertificateCredentialOptions();
            if (!string.IsNullOrWhiteSpace(authorityHost))
            {
                certOptions.AuthorityHost = new Uri(authorityHost);
            }

            if (!string.IsNullOrWhiteSpace(certPath))
            {
                inner = new ClientCertificateCredential(tenantId, clientId, certPath, certOptions);
            }
            else
            {
                using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                store.Open(OpenFlags.ReadOnly);
                var certs = store.Certificates.Find(X509FindType.FindByThumbprint, certThumbprint!, validOnly: false);
                if (certs.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"Certificate with thumbprint '{certThumbprint}' not found in CurrentUser\\My store.");
                }

                inner = new ClientCertificateCredential(tenantId, clientId, certs[0], certOptions);
            }
        }
        else if (!string.IsNullOrWhiteSpace(tenantId) && !string.IsNullOrWhiteSpace(clientId))
        {
            var useDeviceCode = string.Equals(
                TestContext.Parameters.Get("UseDeviceCode", default(string)),
                "true",
                StringComparison.OrdinalIgnoreCase);

            if (useDeviceCode)
            {
                var deviceCodeOptions = new DeviceCodeCredentialOptions
                {
                    TenantId = tenantId,
                    ClientId = clientId,
                    DeviceCodeCallback = (context, cancellation) =>
                    {
                        Console.Error.WriteLine();
                        Console.Error.WriteLine("========== DEVICE CODE AUTH ==========");
                        Console.Error.WriteLine(context.Message);
                        Console.Error.WriteLine("======================================");
                        Console.Error.WriteLine();
                        return Task.CompletedTask;
                    },
                };
                if (!string.IsNullOrWhiteSpace(authorityHost))
                {
                    deviceCodeOptions.AuthorityHost = new Uri(authorityHost);
                }

                inner = new DeviceCodeCredential(deviceCodeOptions);
            }
            else
            {
                var redirectUri = TestContext.Parameters.Get("RedirectUri", default(string));

                var interactiveOptions = new InteractiveBrowserCredentialOptions
                {
                    TenantId = tenantId,
                    ClientId = clientId,
                    RedirectUri = new Uri(string.IsNullOrWhiteSpace(redirectUri) ? "http://localhost" : redirectUri),
                };
                if (!string.IsNullOrWhiteSpace(authorityHost))
                {
                    interactiveOptions.AuthorityHost = new Uri(authorityHost);
                }

                inner = new InteractiveBrowserCredential(interactiveOptions);
            }
        }
        else
        {
            inner = new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ExcludeManagedIdentityCredential = true
            });
        }

        // When a non-default scope is configured (e.g. for EDOG/PPE environments), wrap the
        // credential so the configured scope is used instead of the scope that the Fabric API
        // client library requests (which is hardcoded to the production resource).
        if (!string.IsNullOrWhiteSpace(scopeOverride)
            && !string.Equals(scopeOverride, DefaultScope, StringComparison.OrdinalIgnoreCase))
        {
            return new ScopeOverrideCredential(inner, scopeOverride);
        }

        return inner;
    }

    public OntologyClient CreateClient(TokenCredential credential, OntologyClientOptions? options = null)
    {
        return new OntologyClient(new Uri(Endpoint), credential, options);
    }

    public static string DescribeAuthMode()
    {
        var bearer = TestContext.Parameters.Get("BearerToken", default(string));

        if (!string.IsNullOrWhiteSpace(bearer))
        {
            return "BearerToken";
        }

        var tenantId = TestContext.Parameters.Get("TenantId", default(string));
        var clientId = TestContext.Parameters.Get("ClientId", default(string));
        var clientSecret = TestContext.Parameters.Get("ClientSecret", default(string));

        if (!string.IsNullOrWhiteSpace(tenantId)
            && !string.IsNullOrWhiteSpace(clientId)
            && !string.IsNullOrWhiteSpace(clientSecret))
        {
            return "ServicePrincipal";
        }

        var certPath = TestContext.Parameters.Get("CertificatePath", default(string));
        var certThumbprint = TestContext.Parameters.Get("CertificateThumbprint", default(string));

        if (!string.IsNullOrWhiteSpace(tenantId)
            && !string.IsNullOrWhiteSpace(clientId)
            && (!string.IsNullOrWhiteSpace(certPath) || !string.IsNullOrWhiteSpace(certThumbprint)))
        {
            return "CertificateCredential";
        }

        if (!string.IsNullOrWhiteSpace(tenantId) && !string.IsNullOrWhiteSpace(clientId))
        {
            var useDeviceCode = string.Equals(
                TestContext.Parameters.Get("UseDeviceCode", default(string)),
                "true",
                StringComparison.OrdinalIgnoreCase);
            return useDeviceCode ? "DeviceCode" : "InteractiveBrowser";
        }

        return "DefaultAzureCredential";
    }

    private static bool ReadBooleanParameter(string name, bool defaultValue)
    {
        var value = TestContext.Parameters.Get(name, default(string));
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return bool.TryParse(value, out var parsed) ? parsed : defaultValue;
    }

    private static string? TryGetPlaybackVariable(IReadOnlyDictionary<string, string>? variables, string key)
    {
        if (variables is null)
        {
            return null;
        }

        return variables.TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>
    /// Wraps an inner credential and replaces the requested scopes with a fixed scope.
    /// This is needed for non-production environments (e.g. EDOG) where the Fabric API
    /// resource principal does not exist and a different scope must be used.
    /// </summary>
    private sealed class ScopeOverrideCredential : TokenCredential
    {
        private readonly TokenCredential _inner;
        private readonly string[] _scopes;

        public ScopeOverrideCredential(TokenCredential inner, string scope)
        {
            _inner = inner;
            _scopes = new[] { scope };
        }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => _inner.GetToken(new TokenRequestContext(_scopes, requestContext.ParentRequestId, requestContext.Claims, requestContext.TenantId, requestContext.IsCaeEnabled), cancellationToken);

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => _inner.GetTokenAsync(new TokenRequestContext(_scopes, requestContext.ParentRequestId, requestContext.Claims, requestContext.TenantId, requestContext.IsCaeEnabled), cancellationToken);
    }

    private sealed class StaticBearerTokenCredential : TokenCredential
    {
        private readonly string _token;

        public StaticBearerTokenCredential(string token)
        {
            _token = token;
        }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => new(_token, DateTimeOffset.UtcNow.AddMinutes(55));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
            => ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
