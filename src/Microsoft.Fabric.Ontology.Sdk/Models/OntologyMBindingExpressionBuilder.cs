// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Globalization;
using System.Text;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Builds canonical, single-line Power Query M connector expressions for the supported
/// Ontology binding scenarios represented by its methods. This class validates required values and encodes
/// M string literals without raw non-graphic characters; Fabric validates endpoint policy and external identities.
/// </summary>
public static class OntologyMBindingExpressionBuilder
{
    private const string KqlDatabaseOptions =
        "[MaxRows = null, MaxSize = null, NoTruncate = null, AdditionalSetStatements = null]";

    /// <summary>
    /// Builds a <c>Sql.Database(server, databaseName)</c> source expression.
    /// Required strings are validated without endpoint or database existence checks.
    /// </summary>
    /// <param name="server">The SQL server name or endpoint.</param>
    /// <param name="databaseName">The database name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="server"/> or <paramref name="databaseName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="server"/> or <paramref name="databaseName"/> is empty, whitespace, or contains malformed UTF-16.
    /// </exception>
    public static string BuildSqlDatabase(string server, string databaseName)
    {
        server = ValidateString(server, nameof(server));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        return $"let Source = Sql.Database(\"{Escape(server, nameof(server))}\", \"{Escape(databaseName, nameof(databaseName))}\") in Source";
    }

    /// <summary>
    /// Builds a <c>Sql.Database</c> native query expression with a fixed <c>Query</c> option.
    /// Required strings are validated without endpoint or database existence checks.
    /// </summary>
    /// <param name="server">The SQL server name or endpoint.</param>
    /// <param name="databaseName">The database name.</param>
    /// <param name="query">The native SQL query.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildSqlQuery(string server, string databaseName, string query)
    {
        server = ValidateString(server, nameof(server));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        query = ValidateString(query, nameof(query));
        return $"let Source = Sql.Database(\"{Escape(server, nameof(server))}\", \"{Escape(databaseName, nameof(databaseName))}\", [Query=\"{Escape(query, nameof(query))}\"]) in Source";
    }

    /// <summary>
    /// Builds a <c>Sql.Database</c> source followed by a schema and item navigation expression.
    /// Required strings are validated without endpoint, schema, or item existence checks.
    /// </summary>
    /// <param name="server">The SQL server name or endpoint.</param>
    /// <param name="databaseName">The database name.</param>
    /// <param name="schemaName">The table schema.</param>
    /// <param name="itemName">The table or view name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildSqlTable(string server, string databaseName, string schemaName, string itemName)
    {
        server = ValidateString(server, nameof(server));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        schemaName = ValidateString(schemaName, nameof(schemaName));
        itemName = ValidateString(itemName, nameof(itemName));
        return $"let Source = Sql.Database(\"{Escape(server, nameof(server))}\", \"{Escape(databaseName, nameof(databaseName))}\"), Data = Source{{[Schema=\"{Escape(schemaName, nameof(schemaName))}\", Item=\"{Escape(itemName, nameof(itemName))}\"]}}[Data] in Data";
    }

    /// <summary>
    /// Builds an <c>AzureStorage.DataLake</c> source with hierarchical navigation enabled and the workspace
    /// and item IDs appended to the endpoint. The endpoint is preserved except for trailing slash removal;
    /// no endpoint policy or item existence checks are performed.
    /// </summary>
    /// <param name="oneLakeDfsEndpoint">The environment-specific OneLake DFS endpoint.</param>
    /// <param name="workspaceId">The source workspace ID.</param>
    /// <param name="itemId">The source item ID.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="oneLakeDfsEndpoint"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="oneLakeDfsEndpoint"/> is empty, whitespace, or contains malformed UTF-16, or a GUID argument is empty.
    /// </exception>
    public static string BuildOneLake(string oneLakeDfsEndpoint, Guid workspaceId, Guid itemId)
    {
        oneLakeDfsEndpoint = ValidateString(oneLakeDfsEndpoint, nameof(oneLakeDfsEndpoint));
        ValidateGuid(workspaceId, nameof(workspaceId));
        ValidateGuid(itemId, nameof(itemId));

        string path = $"{oneLakeDfsEndpoint.TrimEnd('/')}/{workspaceId:D}/{itemId:D}";
        return $"let Source = AzureStorage.DataLake(\"{Escape(path, nameof(oneLakeDfsEndpoint))}\", [HierarchicalNavigation=true]) in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.Contents(clusterUri, databaseName)</c> source expression.
    /// Required strings are validated without endpoint or database existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="clusterUri"/> or <paramref name="databaseName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="clusterUri"/> or <paramref name="databaseName"/> is empty, whitespace, or contains malformed UTF-16.
    /// </exception>
    public static string BuildKustoContents(string clusterUri, string databaseName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        return $"let Source = AzureDataExplorer.Contents(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\") in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.Contents(clusterUri, databaseName, tableOrFunctionName)</c>
    /// source expression. Required strings are validated without endpoint, database, table, or
    /// function existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildKustoContentsTable(
        string clusterUri,
        string databaseName,
        string tableOrFunctionName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        tableOrFunctionName = ValidateString(tableOrFunctionName, nameof(tableOrFunctionName));
        return $"let Source = AzureDataExplorer.Contents(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\", \"{Escape(tableOrFunctionName, nameof(tableOrFunctionName))}\") in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.Contents</c> native query expression with the query in the connector's
    /// third argument. Required strings are validated without endpoint or source existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="query">The native KQL query.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildKustoContentsQuery(string clusterUri, string databaseName, string query)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        query = ValidateString(query, nameof(query));
        return $"let Source = AzureDataExplorer.Contents(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\", \"{Escape(query, nameof(query))}\") in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.Contents</c> source followed by table or function navigation
    /// through its <c>Name</c> and <c>Data</c> fields. Required strings are validated without source
    /// existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildKustoContentsNavigation(
        string clusterUri,
        string databaseName,
        string tableOrFunctionName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        tableOrFunctionName = ValidateString(tableOrFunctionName, nameof(tableOrFunctionName));
        return $"let Source = AzureDataExplorer.Contents(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\"), Data = Source{{[Name=\"{Escape(tableOrFunctionName, nameof(tableOrFunctionName))}\"]}}[Data] in Data";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.KqlDatabase(clusterUri, databaseName)</c> source expression.
    /// Required strings are validated without endpoint or database existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="clusterUri"/> or <paramref name="databaseName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="clusterUri"/> or <paramref name="databaseName"/> is empty, whitespace, or contains malformed UTF-16.
    /// </exception>
    public static string BuildKqlDatabase(string clusterUri, string databaseName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        return $"let Source = AzureDataExplorer.KqlDatabase(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\") in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.KqlDatabase</c> expression that selects a table or
    /// zero-parameter function in the connector call with the fixed option record whose values are
    /// null. Required strings are validated without source existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <returns>The canonical single-line M expression, including the required option record.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildKqlDatabaseTable(
        string clusterUri,
        string databaseName,
        string tableOrFunctionName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        tableOrFunctionName = ValidateString(tableOrFunctionName, nameof(tableOrFunctionName));
        return $"let Source = AzureDataExplorer.KqlDatabase(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\", \"{Escape(tableOrFunctionName, nameof(tableOrFunctionName))}\", {KqlDatabaseOptions}) in Source";
    }

    /// <summary>
    /// Builds an <c>AzureDataExplorer.KqlDatabase</c> source followed by table or function navigation
    /// through its <c>Name</c> and <c>Data</c> fields. Required strings are validated without source
    /// existence checks.
    /// </summary>
    /// <param name="clusterUri">The Kusto cluster URI.</param>
    /// <param name="databaseName">The Kusto database name.</param>
    /// <param name="tableOrFunctionName">The table or zero-parameter function name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildKqlDatabaseNavigation(
        string clusterUri,
        string databaseName,
        string tableOrFunctionName)
    {
        clusterUri = ValidateString(clusterUri, nameof(clusterUri));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        tableOrFunctionName = ValidateString(tableOrFunctionName, nameof(tableOrFunctionName));
        return $"let Source = AzureDataExplorer.KqlDatabase(\"{Escape(clusterUri, nameof(clusterUri))}\", \"{Escape(databaseName, nameof(databaseName))}\"), Data = Source{{[Name=\"{Escape(tableOrFunctionName, nameof(tableOrFunctionName))}\"]}}[Data] in Data";
    }

    /// <summary>
    /// Builds an <c>AnalysisServices.Database(server, databaseName)</c> semantic model source expression.
    /// Required strings are validated without endpoint or semantic model existence checks.
    /// </summary>
    /// <param name="server">The Analysis Services or Power BI server URL.</param>
    /// <param name="databaseName">The semantic model database name.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="server"/> or <paramref name="databaseName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="server"/> or <paramref name="databaseName"/> is empty, whitespace, or contains malformed UTF-16.
    /// </exception>
    public static string BuildSemanticModel(string server, string databaseName)
    {
        server = ValidateString(server, nameof(server));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        return $"let Source = AnalysisServices.Database(\"{Escape(server, nameof(server))}\", \"{Escape(databaseName, nameof(databaseName))}\") in Source";
    }

    /// <summary>
    /// Builds an <c>AnalysisServices.Database</c> source, combines its data, and selects a cube by ID and kind.
    /// Required strings are validated without endpoint, semantic model, or cube existence checks.
    /// </summary>
    /// <param name="server">The Analysis Services or Power BI server URL.</param>
    /// <param name="databaseName">The semantic model database name.</param>
    /// <param name="cubeId">The cube identifier selected from the combined source data.</param>
    /// <returns>The canonical single-line M expression.</returns>
    /// <exception cref="ArgumentNullException">A string argument is null.</exception>
    /// <exception cref="ArgumentException">A string argument is empty, whitespace, or contains malformed UTF-16.</exception>
    public static string BuildSemanticModelCube(string server, string databaseName, string cubeId)
    {
        server = ValidateString(server, nameof(server));
        databaseName = ValidateString(databaseName, nameof(databaseName));
        cubeId = ValidateString(cubeId, nameof(cubeId));
        return $"let Source = AnalysisServices.Database(\"{Escape(server, nameof(server))}\", \"{Escape(databaseName, nameof(databaseName))}\"), Cubes = Table.Combine(Source[Data]), Cube = Cubes{{[Id=\"{Escape(cubeId, nameof(cubeId))}\", Kind=\"Cube\"]}}[Data] in Cube";
    }

    internal static string ValidateRequiredString(string value, string paramName)
    {
        value = ValidateString(value, paramName);
        _ = Escape(value, paramName);
        return value;
    }

    private static string ValidateString(string value, string paramName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("The value cannot be empty or whitespace.", paramName);
        }

        return value;
    }

    private static void ValidateGuid(Guid value, string paramName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("The value cannot be an empty GUID.", paramName);
        }
    }

    private static string Escape(string value, string paramName)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            char character = value[index];
            if (char.IsHighSurrogate(character))
            {
                if (index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]))
                {
                    throw new ArgumentException("The value contains malformed UTF-16.", paramName);
                }

                int codePoint = char.ConvertToUtf32(character, value[index + 1]);
                if (IsGraphic(CharUnicodeInfo.GetUnicodeCategory(value, index)))
                {
                    builder.Append(character);
                    builder.Append(value[index + 1]);
                }
                else
                {
                    AppendCharacterEscape(builder, codePoint);
                }

                index++;
                continue;
            }

            if (char.IsLowSurrogate(character))
            {
                throw new ArgumentException("The value contains malformed UTF-16.", paramName);
            }

            switch (character)
            {
                case '#':
                    builder.Append("#(0023)");
                    break;
                case '"':
                    builder.Append("\"\"");
                    break;
                case '\r':
                    builder.Append("#(cr)");
                    break;
                case '\n':
                    builder.Append("#(lf)");
                    break;
                case '\t':
                    builder.Append("#(tab)");
                    break;
                default:
                    if (IsGraphic(CharUnicodeInfo.GetUnicodeCategory(value, index)))
                    {
                        builder.Append(character);
                    }
                    else
                    {
                        AppendCharacterEscape(builder, character);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    private static bool IsGraphic(UnicodeCategory category) =>
        category == UnicodeCategory.UppercaseLetter
        || category == UnicodeCategory.LowercaseLetter
        || category == UnicodeCategory.TitlecaseLetter
        || category == UnicodeCategory.ModifierLetter
        || category == UnicodeCategory.OtherLetter
        || category == UnicodeCategory.NonSpacingMark
        || category == UnicodeCategory.SpacingCombiningMark
        || category == UnicodeCategory.EnclosingMark
        || category == UnicodeCategory.DecimalDigitNumber
        || category == UnicodeCategory.LetterNumber
        || category == UnicodeCategory.OtherNumber
        || category == UnicodeCategory.ConnectorPunctuation
        || category == UnicodeCategory.DashPunctuation
        || category == UnicodeCategory.OpenPunctuation
        || category == UnicodeCategory.ClosePunctuation
        || category == UnicodeCategory.InitialQuotePunctuation
        || category == UnicodeCategory.FinalQuotePunctuation
        || category == UnicodeCategory.OtherPunctuation
        || category == UnicodeCategory.MathSymbol
        || category == UnicodeCategory.CurrencySymbol
        || category == UnicodeCategory.ModifierSymbol
        || category == UnicodeCategory.OtherSymbol
        || category == UnicodeCategory.SpaceSeparator;

    private static void AppendCharacterEscape(StringBuilder builder, int codePoint)
    {
        builder.Append("#(");
        builder.Append(codePoint.ToString(codePoint <= char.MaxValue ? "X4" : "X8", CultureInfo.InvariantCulture));
        builder.Append(')');
    }
}
