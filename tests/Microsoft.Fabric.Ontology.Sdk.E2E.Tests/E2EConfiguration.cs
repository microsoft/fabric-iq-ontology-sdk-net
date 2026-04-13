using Azure.Core;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

internal sealed class E2EConfiguration
{
    private const string DefaultEndpoint = "https://api.fabric.microsoft.com/v1";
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
            Endpoint = EnsureV1BaseEndpoint(endpoint),
            Scope = scope,
            IncludeDefinitionOnCreate = ReadBooleanParameter("IncludeDefinitionOnCreate", defaultValue: true),
            ExistingOntologyId = TestContext.Parameters.Get("ExistingOntologyId", default(string))
        };
    }

    public static TokenCredential BuildCredential(RecordedTestMode mode)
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

        if (!string.IsNullOrWhiteSpace(tenantId)
            && !string.IsNullOrWhiteSpace(clientId)
            && !string.IsNullOrWhiteSpace(clientSecret))
        {
            return new ClientSecretCredential(tenantId, clientId, clientSecret);
        }

        return new DefaultAzureCredential(new DefaultAzureCredentialOptions
        {
            ExcludeManagedIdentityCredential = true
        });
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

        return "DefaultAzureCredential";
    }

    private static string EnsureV1BaseEndpoint(string endpoint)
    {
        var uri = new Uri(endpoint);
        var path = uri.AbsolutePath.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(path))
        {
            var builder = new UriBuilder(uri) { Path = "v1" };
            return builder.Uri.ToString().TrimEnd('/');
        }

        return endpoint.TrimEnd('/');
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
