// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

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
    public string? LakehouseId { get; init; }
    public string? LakehouseName { get; init; }
    public string? LakehouseTableName { get; init; }
    public string? OneLakeDfsEndpoint { get; init; }
    public string? KqlDatabaseId { get; init; }
    public string? KqlDatabaseName { get; init; }
    public string? KqlQueryServiceUri { get; init; }
    public string? KqlTableName { get; init; }
    public string? SemanticModelWorkspaceId { get; init; }
    public string? SemanticModelWorkspaceName { get; init; }
    public string? SemanticModelId { get; init; }
    public string? SemanticModelName { get; init; }
    public string? SemanticModelServer { get; init; }
    public string? SemanticModelTableName { get; init; }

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
            ExistingOntologyId = TestContext.Parameters.Get("ExistingOntologyId", default(string)),
            LakehouseId = ReadSourceValue(mode, playbackVariables, "LakehouseId"),
            LakehouseName = ReadSourceValue(mode, playbackVariables, "LakehouseName"),
            LakehouseTableName = ReadSourceValue(mode, playbackVariables, "LakehouseTableName"),
            OneLakeDfsEndpoint = ReadSourceValue(mode, playbackVariables, "OneLakeDfsEndpoint"),
            KqlDatabaseId = ReadSourceValue(mode, playbackVariables, "KqlDatabaseId"),
            KqlDatabaseName = ReadSourceValue(mode, playbackVariables, "KqlDatabaseName"),
            KqlQueryServiceUri = ReadSourceValue(mode, playbackVariables, "KqlQueryServiceUri"),
            KqlTableName = ReadSourceValue(mode, playbackVariables, "KqlTableName"),
            SemanticModelWorkspaceId = ReadSourceValue(mode, playbackVariables, "SemanticModelWorkspaceId"),
            SemanticModelWorkspaceName = ReadSourceValue(mode, playbackVariables, "SemanticModelWorkspaceName"),
            SemanticModelId = ReadSourceValue(mode, playbackVariables, "SemanticModelId"),
            SemanticModelName = ReadSourceValue(mode, playbackVariables, "SemanticModelName"),
            SemanticModelServer = ReadSourceValue(mode, playbackVariables, "SemanticModelServer"),
            SemanticModelTableName = ReadSourceValue(mode, playbackVariables, "SemanticModelTableName")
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

    private static string? ReadSourceValue(
        RecordedTestMode mode,
        IReadOnlyDictionary<string, string>? playbackVariables,
        string name)
    {
        return mode == RecordedTestMode.Playback
            ? TryGetPlaybackVariable(playbackVariables, name)
            : TestContext.Parameters.Get(name, default(string));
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
