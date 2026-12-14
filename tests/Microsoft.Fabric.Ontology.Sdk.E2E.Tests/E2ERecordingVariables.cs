// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

internal static class E2ERecordingVariables
{
    internal static IReadOnlyDictionary<string, string> SanitizedValues { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["WorkspaceId"] = "10000000-0000-0040-8000-000000000000",
            ["LakehouseId"] = "10000001-0000-0040-8000-000000000000",
            ["LakehouseName"] = "E2ELakehouse",
            ["LakehouseTableName"] = "Equipment",
            ["OneLakeDfsEndpoint"] = "https://onelake.dfs.fabric.microsoft.com",
            ["KqlDatabaseId"] = "10000002-0000-0040-8000-000000000000",
            ["KqlDatabaseName"] = "E2EKqlDatabase",
            ["KqlQueryServiceUri"] = "https://example.kusto.fabric.microsoft.com",
            ["KqlTableName"] = "Telemetry",
            ["SemanticModelWorkspaceId"] = "10000000-0000-0040-8000-000000000000",
            ["SemanticModelWorkspaceName"] = "E2EWorkspace",
            ["SemanticModelId"] = "10000003-0000-0040-8000-000000000000",
            ["SemanticModelName"] = "E2ESemanticModel",
            ["SemanticModelServer"] = "powerbi://api.powerbi.com",
            ["SemanticModelTableName"] = "Company"
        };

    public static void Register(RecordedTestSession session, E2EConfiguration configuration)
    {
        Set(session, "WorkspaceId", configuration.WorkspaceId);
        Set(session, "LakehouseId", configuration.LakehouseId);
        Set(session, "LakehouseName", configuration.LakehouseName);
        Set(session, "LakehouseTableName", configuration.LakehouseTableName);
        Set(session, "OneLakeDfsEndpoint", configuration.OneLakeDfsEndpoint);
        Set(session, "KqlDatabaseId", configuration.KqlDatabaseId);
        Set(session, "KqlDatabaseName", configuration.KqlDatabaseName);
        Set(session, "KqlQueryServiceUri", configuration.KqlQueryServiceUri);
        Set(session, "KqlTableName", configuration.KqlTableName);
        Set(session, "SemanticModelWorkspaceId", configuration.SemanticModelWorkspaceId);
        Set(session, "SemanticModelWorkspaceName", configuration.SemanticModelWorkspaceName);
        Set(session, "SemanticModelId", configuration.SemanticModelId);
        Set(session, "SemanticModelName", configuration.SemanticModelName);
        Set(session, "SemanticModelServer", configuration.SemanticModelServer);
        Set(session, "SemanticModelTableName", configuration.SemanticModelTableName);
    }

    private static void Set(RecordedTestSession session, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            session.SetVariable(
                key,
                SanitizedValues.TryGetValue(key, out string? sanitized) ? sanitized : value);
        }
    }
}
