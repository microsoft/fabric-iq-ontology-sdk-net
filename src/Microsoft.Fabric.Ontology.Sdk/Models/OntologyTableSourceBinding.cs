// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Contains the low-level objects for one supported table source binding.
/// Factory methods fix the compatible partition mode and wire shape for each source.
/// </summary>
public sealed class OntologyTableSourceBinding
{
    private const string DirectLake = "directLake";
    private const string DirectQuery = "directQuery";

    private OntologyTableSourceBinding(
        OntologyPartition partition,
        OntologyNamedExpression? namedExpression,
        OntologyFabricItemResourceLink? resourceLink)
    {
        Partition = partition;
        NamedExpression = namedExpression;
        ResourceLink = resourceLink;
    }

    /// <summary>Gets the authored table partition.</summary>
    public OntologyPartition Partition { get; }

    /// <summary>Gets the shared named M expression required by the partition, if any.</summary>
    public OntologyNamedExpression? NamedExpression { get; }

    /// <summary>Gets optional Fabric item metadata associated with the source.</summary>
    public OntologyFabricItemResourceLink? ResourceLink { get; }

    /// <summary>Creates a Direct Lake binding to a Lakehouse table through OneLake.</summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="expressionName">The shared M expression name.</param>
    /// <param name="oneLakeDfsEndpoint">The environment-specific OneLake DFS endpoint.</param>
    /// <param name="workspaceId">The Lakehouse workspace ID.</param>
    /// <param name="itemId">The Lakehouse item ID.</param>
    /// <param name="schemaName">The source schema name.</param>
    /// <param name="tableName">The source table name.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The partition, named expression, and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">
    /// A required string is empty, whitespace, or malformed UTF-16, or a GUID is empty.
    /// </exception>
    public static OntologyTableSourceBinding CreateLakehouseTable(
        string partitionName,
        string expressionName,
        string oneLakeDfsEndpoint,
        Guid workspaceId,
        Guid itemId,
        string schemaName,
        string tableName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        ValidateName(expressionName, nameof(expressionName));
        ValidateName(schemaName, nameof(schemaName));
        ValidateName(tableName, nameof(tableName));
        string expression = OntologyMBindingExpressionBuilder.BuildOneLake(
            oneLakeDfsEndpoint,
            workspaceId,
            itemId);
        return CreateNamedTableBinding(
            partitionName,
            DirectLake,
            expressionName,
            expression,
            schemaName,
            tableName,
            itemReference);
    }

    /// <summary>
    /// Creates a Direct Query binding to an Eventhouse or Kusto table or zero-parameter function.
    /// </summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="clusterUri">The Kusto query service or cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The inline M partition and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateEventhouseTable(
        string partitionName,
        string clusterUri,
        string databaseName,
        string tableOrFunctionName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        string expression = OntologyMBindingExpressionBuilder.BuildKustoContentsTable(
            clusterUri,
            databaseName,
            tableOrFunctionName);
        return CreateInlineBinding(partitionName, expression, itemReference);
    }

    /// <summary>Creates a Direct Query binding to an Eventhouse or Kusto native query.</summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="clusterUri">The Kusto query service or cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="query">The native KQL query.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The inline M partition and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateEventhouseQuery(
        string partitionName,
        string clusterUri,
        string databaseName,
        string query,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        string expression = OntologyMBindingExpressionBuilder.BuildKustoContentsQuery(
            clusterUri,
            databaseName,
            query);
        return CreateInlineBinding(partitionName, expression, itemReference);
    }

    /// <summary>
    /// Creates a Direct Query binding to a KQL database table or zero-parameter function.
    /// </summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="clusterUri">The Kusto query service or cluster URI.</param>
    /// <param name="databaseName">The KQL database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The inline M partition and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateKqlDatabaseTable(
        string partitionName,
        string clusterUri,
        string databaseName,
        string tableOrFunctionName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        string expression = OntologyMBindingExpressionBuilder.BuildKqlDatabaseTable(
            clusterUri,
            databaseName,
            tableOrFunctionName);
        return CreateInlineBinding(partitionName, expression, itemReference);
    }

    /// <summary>Creates a Direct Query binding to a SQL table or view.</summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="server">The SQL server name or endpoint.</param>
    /// <param name="databaseName">The SQL database name.</param>
    /// <param name="schemaName">The source schema name.</param>
    /// <param name="tableName">The source table or view name.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The inline M partition and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateSqlTable(
        string partitionName,
        string server,
        string databaseName,
        string schemaName,
        string tableName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        ValidateName(schemaName, nameof(schemaName));
        ValidateName(tableName, nameof(tableName));
        string expression = OntologyMBindingExpressionBuilder.BuildSqlTable(
            server,
            databaseName,
            schemaName,
            tableName);
        return CreateInlineBinding(partitionName, expression, itemReference);
    }

    /// <summary>
    /// Creates a Direct Lake binding to a Fabric Warehouse table through a shared
    /// <c>Sql.Database</c> expression.
    /// </summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="expressionName">The shared M expression name.</param>
    /// <param name="server">The Fabric Warehouse SQL endpoint.</param>
    /// <param name="databaseName">The Fabric Warehouse database name.</param>
    /// <param name="schemaName">The source schema name.</param>
    /// <param name="tableName">The source table or view name.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The partition, named expression, and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateFabricWarehouseTable(
        string partitionName,
        string expressionName,
        string server,
        string databaseName,
        string schemaName,
        string tableName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        ValidateName(expressionName, nameof(expressionName));
        ValidateName(schemaName, nameof(schemaName));
        ValidateName(tableName, nameof(tableName));
        string expression = OntologyMBindingExpressionBuilder.BuildSqlDatabase(server, databaseName);
        return CreateNamedTableBinding(
            partitionName,
            DirectLake,
            expressionName,
            expression,
            schemaName,
            tableName,
            itemReference);
    }

    /// <summary>Creates a Direct Query SQL binding with an inline native query.</summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="server">The SQL server name or endpoint.</param>
    /// <param name="databaseName">The SQL database name.</param>
    /// <param name="query">The native SQL query.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The inline M partition and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateSqlQuery(
        string partitionName,
        string server,
        string databaseName,
        string query,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        string expression = OntologyMBindingExpressionBuilder.BuildSqlQuery(server, databaseName, query);
        return CreateInlineBinding(partitionName, expression, itemReference);
    }

    /// <summary>
    /// Creates a Direct Query binding to a table exposed by a Semantic Model cube.
    /// </summary>
    /// <param name="partitionName">The partition name.</param>
    /// <param name="expressionName">The shared M expression name.</param>
    /// <param name="server">The Analysis Services or Power BI server URL.</param>
    /// <param name="databaseName">The Semantic Model database name.</param>
    /// <param name="cubeId">The cube identifier selected from the Semantic Model.</param>
    /// <param name="tableName">The source table name exposed by the selected cube.</param>
    /// <param name="itemReference">An optional Fabric item reference returned as separate metadata.</param>
    /// <returns>The partition, named expression, and optional resource link.</returns>
    /// <exception cref="ArgumentNullException">A required string is null.</exception>
    /// <exception cref="ArgumentException">A required string is empty, whitespace, or malformed UTF-16.</exception>
    public static OntologyTableSourceBinding CreateSemanticModelTable(
        string partitionName,
        string expressionName,
        string server,
        string databaseName,
        string cubeId,
        string tableName,
        OntologyFabricItemReference? itemReference = null)
    {
        ValidateName(partitionName, nameof(partitionName));
        ValidateName(expressionName, nameof(expressionName));
        ValidateName(tableName, nameof(tableName));
        string expression = OntologyMBindingExpressionBuilder.BuildSemanticModelCube(
            server,
            databaseName,
            cubeId);
        return CreateNamedTableBinding(
            partitionName,
            DirectQuery,
            expressionName,
            expression,
            null,
            tableName,
            itemReference);
    }

    private static OntologyTableSourceBinding CreateNamedTableBinding(
        string partitionName,
        string mode,
        string expressionName,
        string expression,
        string? schemaName,
        string tableName,
        OntologyFabricItemReference? itemReference)
    {
        var namedExpression = new OntologyNamedExpression
        {
            Name = expressionName,
            Kind = "m",
            Expression = expression
        };
        var source = new OntologyEntityPartitionSource
        {
            ExpressionSource = expressionName,
            EntityName = tableName
        };
        if (schemaName is not null)
        {
            source.SchemaName = schemaName;
        }

        var partition = new OntologyPartition
        {
            Name = partitionName,
            Mode = mode,
            Source = source
        };
        return new OntologyTableSourceBinding(
            partition,
            namedExpression,
            CreateResourceLink(itemReference));
    }

    private static OntologyTableSourceBinding CreateInlineBinding(
        string partitionName,
        string expression,
        OntologyFabricItemReference? itemReference)
    {
        var partition = new OntologyPartition
        {
            Name = partitionName,
            Mode = DirectQuery,
            Source = new OntologyMPartitionSource { Expression = expression }
        };
        return new OntologyTableSourceBinding(
            partition,
            null,
            CreateResourceLink(itemReference));
    }

    private static OntologyFabricItemResourceLink? CreateResourceLink(
        OntologyFabricItemReference? itemReference) =>
        itemReference is null
            ? null
            : new OntologyFabricItemResourceLink { Item = itemReference };

    private static void ValidateName(string value, string paramName) =>
        OntologyMBindingExpressionBuilder.ValidateRequiredString(value, paramName);
}
