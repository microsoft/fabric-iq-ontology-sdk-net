// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Globalization;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyMBindingExpressionBuilderTests
{
    private const string EscapedValue = "a#(0023)\"\"b";
    private const string ValueToEscape = "a#\"b";
    private static readonly Guid WorkspaceId = Guid.Parse("A1B2C3D4-E5F6-4789-ABCD-0123456789AB");
    private static readonly Guid ItemId = Guid.Parse("01234567-89AB-4CDE-F012-3456789ABCDE");

    [TestCaseSource(nameof(CanonicalExpressions))]
    public void Builds_exact_canonical_expression(Func<string> build, string expected)
    {
        Assert.That(build(), Is.EqualTo(expected));
    }

    [TestCaseSource(nameof(EscapedExpressions))]
    public void Escapes_quotes_and_hashes_in_every_string_position(Func<string> build, string expected)
    {
        Assert.That(build(), Is.EqualTo(expected));
    }

    [Test]
    public void Injection_shaped_value_remains_inside_the_M_literal()
    {
        const string injection = "safe\") in Web.Contents(\"https://attacker\") // #";

        string serverExpression = OntologyMBindingExpressionBuilder.BuildSqlDatabase(injection, "database");
        string queryExpression = OntologyMBindingExpressionBuilder.BuildSqlQuery("server", "database", injection);
        string kustoQueryExpression =
            OntologyMBindingExpressionBuilder.BuildKustoContentsQuery("cluster", "database", injection);

        Assert.Multiple(() =>
        {
            Assert.That(
                serverExpression,
                Is.EqualTo(
                    "let Source = Sql.Database(\"safe\"\") in Web.Contents(\"\"https://attacker\"\") // #(0023)\", \"database\") in Source"));
            Assert.That(
                queryExpression,
                Is.EqualTo(
                    "let Source = Sql.Database(\"server\", \"database\", [Query=\"safe\"\") in Web.Contents(\"\"https://attacker\"\") // #(0023)\"]) in Source"));
            Assert.That(
                kustoQueryExpression,
                Is.EqualTo(
                    "let Source = AzureDataExplorer.Contents(\"cluster\", \"database\", \"safe\"\") in Web.Contents(\"\"https://attacker\"\") // #(0023)\") in Source"));
        });
    }

    [Test]
    public void Nonblank_string_values_preserve_graphic_text_and_escape_controls()
    {
        string sqlExpression = OntologyMBindingExpressionBuilder.BuildSqlTable(
            " server ",
            "\tdatabase \n",
            " schema ",
            " item ");
        string kustoExpression = OntologyMBindingExpressionBuilder.BuildKustoContents(
            " cluster ",
            " database ");
        string oneLakeExpression = OntologyMBindingExpressionBuilder.BuildOneLake(
            " endpoint ",
            WorkspaceId,
            ItemId);

        Assert.Multiple(() =>
        {
            Assert.That(
                sqlExpression,
                Is.EqualTo(
                    "let Source = Sql.Database(\" server \", \"#(tab)database #(lf)\"), Data = Source{[Schema=\" schema \", Item=\" item \"]}[Data] in Data"));
            Assert.That(
                kustoExpression,
                Is.EqualTo("let Source = AzureDataExplorer.Contents(\" cluster \", \" database \") in Source"));
            Assert.That(
                oneLakeExpression,
                Is.EqualTo(
                    "let Source = AzureStorage.DataLake(\" endpoint /a1b2c3d4-e5f6-4789-abcd-0123456789ab/01234567-89ab-4cde-f012-3456789abcde\", [HierarchicalNavigation=true]) in Source"));
        });
    }

    [TestCase("a\rb", "a#(cr)b")]
    [TestCase("a\nb", "a#(lf)b")]
    [TestCase("a\r\nb", "a#(cr)#(lf)b")]
    [TestCase("a\tb", "a#(tab)b")]
    [TestCase("a\0b", "a#(0000)b")]
    [TestCase("a\u0085b", "a#(0085)b")]
    [TestCase("a\u2028b", "a#(2028)b")]
    [TestCase("a\u2029b", "a#(2029)b")]
    [TestCase("a\u200Bb", "a#(200B)b")]
    [TestCase("a\uE000b", "a#(E000)b")]
    [TestCase("a\u0378b", "a#(0378)b")]
    [TestCase("a\U000F0000b", "a#(000F0000)b")]
    [TestCase("a\u03A9b", "a\u03A9b")]
    [TestCase("a\U0001F600b", "a\U0001F600b")]
    public void Encodes_M_text_literal_characters_without_raw_non_graphic_output(
        string value,
        string expected)
    {
        string expression = OntologyMBindingExpressionBuilder.BuildSqlQuery("server", "database", value);

        Assert.Multiple(() =>
        {
            Assert.That(
                expression,
                Is.EqualTo($"let Source = Sql.Database(\"server\", \"database\", [Query=\"{expected}\"]) in Source"));
            Assert.That(ContainsOnlyGraphicCharacters(expression), Is.True);
        });
    }

    [TestCaseSource(nameof(InvalidStringArguments))]
    public void String_arguments_reject_null_empty_and_whitespace_with_parameter_name(
        Func<string, string> build,
        string parameterName)
    {
        ArgumentNullException? nullException = Assert.Throws<ArgumentNullException>(() => { _ = build(null!); });
        ArgumentException? emptyException = Assert.Throws<ArgumentException>(() => { _ = build(string.Empty); });
        ArgumentException? whitespaceException = Assert.Throws<ArgumentException>(() => { _ = build(" \t"); });

        Assert.Multiple(() =>
        {
            Assert.That(nullException!.ParamName, Is.EqualTo(parameterName));
            Assert.That(emptyException!.ParamName, Is.EqualTo(parameterName));
            Assert.That(whitespaceException!.ParamName, Is.EqualTo(parameterName));
        });
    }

    [TestCaseSource(nameof(InvalidStringArguments))]
    public void Malformed_UTF16_rejected_with_parameter_name(
        Func<string, string> build,
        string parameterName)
    {
        ArgumentException? highSurrogate =
            Assert.Throws<ArgumentException>(() => { _ = build("\uD800"); });
        ArgumentException? lowSurrogate =
            Assert.Throws<ArgumentException>(() => { _ = build("\uDC00"); });

        Assert.Multiple(() =>
        {
            Assert.That(highSurrogate!.ParamName, Is.EqualTo(parameterName));
            Assert.That(lowSurrogate!.ParamName, Is.EqualTo(parameterName));
        });
    }

    [Test]
    public void OneLake_rejects_empty_GUIDs_with_parameter_name()
    {
        ArgumentException? workspaceException = Assert.Throws<ArgumentException>(
            () => OntologyMBindingExpressionBuilder.BuildOneLake("https://onelake.example", Guid.Empty, ItemId));
        ArgumentException? itemException = Assert.Throws<ArgumentException>(
            () => OntologyMBindingExpressionBuilder.BuildOneLake("https://onelake.example", WorkspaceId, Guid.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(workspaceException!.ParamName, Is.EqualTo("workspaceId"));
            Assert.That(itemException!.ParamName, Is.EqualTo("itemId"));
        });
    }

    [TestCase("https://onelake.dfs.fabric.microsoft.com")]
    [TestCase("https://onelake.dfs.fabric.microsoft.com/")]
    [TestCase("https://onelake.dfs.fabric.microsoft.com///")]
    public void OneLake_trims_trailing_slashes_and_formats_GUIDs_canonically(string endpoint)
    {
        string expression = OntologyMBindingExpressionBuilder.BuildOneLake(
            endpoint,
            WorkspaceId,
            ItemId);

        Assert.That(
            expression,
            Is.EqualTo(
                "let Source = AzureStorage.DataLake(\"https://onelake.dfs.fabric.microsoft.com/a1b2c3d4-e5f6-4789-abcd-0123456789ab/01234567-89ab-4cde-f012-3456789abcde\", [HierarchicalNavigation=true]) in Source"));
    }

    [Test]
    public void Serializer_round_trip_preserves_named_and_inline_M_expressions()
    {
        string namedExpression = OntologyMBindingExpressionBuilder.BuildSqlDatabase(
            "server#name",
            "database\"name");
        string inlineExpression = OntologyMBindingExpressionBuilder.BuildKustoContentsEntity(
            "https://cluster.kusto.fabric.microsoft.com",
            "Operations",
            "Telemetry");
        var model = new OntologyModel { Name = "BindingRoundTrip" };
        model.Expressions.Add(new OntologyNamedExpression
        {
            Name = "WarehouseSource",
            Kind = "m",
            Expression = namedExpression
        });
        model.Tables.Add(new OntologyTable
        {
            Name = "Equipment",
            Columns = { new OntologyColumn { Name = "EquipmentId", DataType = "string" } },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Equipment",
                    Mode = "directLake",
                    Source = new OntologyEntityPartitionSource
                    {
                        ExpressionSource = "WarehouseSource",
                        SchemaName = "dbo",
                        EntityName = "Equipment"
                    }
                }
            }
        });
        model.Tables.Add(new OntologyTable
        {
            Name = "Telemetry",
            Columns = { new OntologyColumn { Name = "EquipmentId", DataType = "string" } },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Telemetry",
                    Mode = "directQuery",
                    Source = new OntologyMPartitionSource { Expression = inlineExpression }
                }
            }
        });
        model.Entities.Add(CreateEntity("Equipment"));
        model.Entities.Add(CreateEntity("Telemetry"));

        OntologyModel roundTripped =
            OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));

        Assert.Multiple(() =>
        {
            Assert.That(roundTripped.Expressions.Single().Expression, Is.EqualTo(namedExpression));
            Assert.That(
                ((OntologyEntityPartitionSource)roundTripped.Tables.Single(table => table.Name == "Equipment")
                    .Partitions.Single().Source!).ExpressionSource,
                Is.EqualTo("WarehouseSource"));
            Assert.That(
                ((OntologyMPartitionSource)roundTripped.Tables.Single(table => table.Name == "Telemetry")
                    .Partitions.Single().Source!).Expression,
                Is.EqualTo(inlineExpression));
        });
    }

    private static OntologyEntity CreateEntity(string name)
    {
        var entity = new OntologyEntity
        {
            Name = name,
            BackingTable = name
        };
        entity.KeyProperties.Add("EquipmentId");
        entity.Properties.Add(new OntologyEntityProperty
        {
            Name = "EquipmentId",
            DataType = "string",
            BackingColumn = new OntologyColumnReference
            {
                Table = name,
                Column = "EquipmentId"
            }
        });
        return entity;
    }

    private static IEnumerable<TestCaseData> CanonicalExpressions()
    {
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlDatabase),
            () => OntologyMBindingExpressionBuilder.BuildSqlDatabase("server", "database"),
            "let Source = Sql.Database(\"server\", \"database\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlQuery),
            () => OntologyMBindingExpressionBuilder.BuildSqlQuery("server", "database", "SELECT * FROM dbo.Orders"),
            "let Source = Sql.Database(\"server\", \"database\", [Query=\"SELECT * FROM dbo.Orders\"]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlTable),
            () => OntologyMBindingExpressionBuilder.BuildSqlTable("server", "database", "dbo", "Orders"),
            "let Source = Sql.Database(\"server\", \"database\"), Data = Source{[Schema=\"dbo\", Item=\"Orders\"]}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildOneLake),
            () => OntologyMBindingExpressionBuilder.BuildOneLake("https://onelake.example", WorkspaceId, ItemId),
            "let Source = AzureStorage.DataLake(\"https://onelake.example/a1b2c3d4-e5f6-4789-abcd-0123456789ab/01234567-89ab-4cde-f012-3456789abcde\", [HierarchicalNavigation=true]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContents),
            () => OntologyMBindingExpressionBuilder.BuildKustoContents("cluster", "database"),
            "let Source = AzureDataExplorer.Contents(\"cluster\", \"database\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsEntity),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsEntity("cluster", "database", "entity"),
            "let Source = AzureDataExplorer.Contents(\"cluster\", \"database\", \"entity\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsQuery),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsQuery("cluster", "database", "Telemetry | take 10"),
            "let Source = AzureDataExplorer.Contents(\"cluster\", \"database\", \"Telemetry | take 10\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation("cluster", "database", "entity"),
            "let Source = AzureDataExplorer.Contents(\"cluster\", \"database\"), Data = Source{[Name=\"entity\"]}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabase),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabase("cluster", "database"),
            "let Source = AzureDataExplorer.KqlDatabase(\"cluster\", \"database\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity("cluster", "database", "entity"),
            "let Source = AzureDataExplorer.KqlDatabase(\"cluster\", \"database\", \"entity\", [MaxRows = null, MaxSize = null, NoTruncate = null, AdditionalSetStatements = null]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation("cluster", "database", "entity"),
            "let Source = AzureDataExplorer.KqlDatabase(\"cluster\", \"database\"), Data = Source{[Name=\"entity\"]}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSemanticModel),
            () => OntologyMBindingExpressionBuilder.BuildSemanticModel("powerbi://server", "model"),
            "let Source = AnalysisServices.Database(\"powerbi://server\", \"model\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSemanticModelCube),
            () => OntologyMBindingExpressionBuilder.BuildSemanticModelCube("powerbi://server", "model", "cube"),
            "let Source = AnalysisServices.Database(\"powerbi://server\", \"model\"), Cubes = Table.Combine(Source[Data]), Cube = Cubes{[Id=\"cube\", Kind=\"Cube\"]}[Data] in Cube");
    }

    private static IEnumerable<TestCaseData> EscapedExpressions()
    {
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlDatabase),
            () => OntologyMBindingExpressionBuilder.BuildSqlDatabase(ValueToEscape, ValueToEscape),
            $"let Source = Sql.Database(\"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlQuery),
            () => OntologyMBindingExpressionBuilder.BuildSqlQuery(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = Sql.Database(\"{EscapedValue}\", \"{EscapedValue}\", [Query=\"{EscapedValue}\"]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSqlTable),
            () => OntologyMBindingExpressionBuilder.BuildSqlTable(ValueToEscape, ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = Sql.Database(\"{EscapedValue}\", \"{EscapedValue}\"), Data = Source{{[Schema=\"{EscapedValue}\", Item=\"{EscapedValue}\"]}}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildOneLake),
            () => OntologyMBindingExpressionBuilder.BuildOneLake(ValueToEscape, WorkspaceId, ItemId),
            $"let Source = AzureStorage.DataLake(\"{EscapedValue}/a1b2c3d4-e5f6-4789-abcd-0123456789ab/01234567-89ab-4cde-f012-3456789abcde\", [HierarchicalNavigation=true]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContents),
            () => OntologyMBindingExpressionBuilder.BuildKustoContents(ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.Contents(\"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsEntity),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsEntity(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.Contents(\"{EscapedValue}\", \"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsQuery),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsQuery(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.Contents(\"{EscapedValue}\", \"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation),
            () => OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.Contents(\"{EscapedValue}\", \"{EscapedValue}\"), Data = Source{{[Name=\"{EscapedValue}\"]}}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabase),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabase(ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.KqlDatabase(\"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.KqlDatabase(\"{EscapedValue}\", \"{EscapedValue}\", \"{EscapedValue}\", [MaxRows = null, MaxSize = null, NoTruncate = null, AdditionalSetStatements = null]) in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation),
            () => OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AzureDataExplorer.KqlDatabase(\"{EscapedValue}\", \"{EscapedValue}\"), Data = Source{{[Name=\"{EscapedValue}\"]}}[Data] in Data");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSemanticModel),
            () => OntologyMBindingExpressionBuilder.BuildSemanticModel(ValueToEscape, ValueToEscape),
            $"let Source = AnalysisServices.Database(\"{EscapedValue}\", \"{EscapedValue}\") in Source");
        yield return Case(
            nameof(OntologyMBindingExpressionBuilder.BuildSemanticModelCube),
            () => OntologyMBindingExpressionBuilder.BuildSemanticModelCube(ValueToEscape, ValueToEscape, ValueToEscape),
            $"let Source = AnalysisServices.Database(\"{EscapedValue}\", \"{EscapedValue}\"), Cubes = Table.Combine(Source[Data]), Cube = Cubes{{[Id=\"{EscapedValue}\", Kind=\"Cube\"]}}[Data] in Cube");
    }

    private static IEnumerable<TestCaseData> InvalidStringArguments()
    {
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlDatabase), "server", value => OntologyMBindingExpressionBuilder.BuildSqlDatabase(value, "database"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlDatabase), "databaseName", value => OntologyMBindingExpressionBuilder.BuildSqlDatabase("server", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlQuery), "server", value => OntologyMBindingExpressionBuilder.BuildSqlQuery(value, "database", "query"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlQuery), "databaseName", value => OntologyMBindingExpressionBuilder.BuildSqlQuery("server", value, "query"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlQuery), "query", value => OntologyMBindingExpressionBuilder.BuildSqlQuery("server", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlTable), "server", value => OntologyMBindingExpressionBuilder.BuildSqlTable(value, "database", "schema", "table"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlTable), "databaseName", value => OntologyMBindingExpressionBuilder.BuildSqlTable("server", value, "schema", "table"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlTable), "schemaName", value => OntologyMBindingExpressionBuilder.BuildSqlTable("server", "database", value, "table"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSqlTable), "itemName", value => OntologyMBindingExpressionBuilder.BuildSqlTable("server", "database", "schema", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildOneLake), "oneLakeDfsEndpoint", value => OntologyMBindingExpressionBuilder.BuildOneLake(value, WorkspaceId, ItemId));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContents), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKustoContents(value, "database"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContents), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKustoContents("cluster", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsEntity), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKustoContentsEntity(value, "database", "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsEntity), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKustoContentsEntity("cluster", value, "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsEntity), "entityName", value => OntologyMBindingExpressionBuilder.BuildKustoContentsEntity("cluster", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsQuery), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKustoContentsQuery(value, "database", "query"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsQuery), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKustoContentsQuery("cluster", value, "query"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsQuery), "query", value => OntologyMBindingExpressionBuilder.BuildKustoContentsQuery("cluster", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation(value, "database", "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation("cluster", value, "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation), "entityName", value => OntologyMBindingExpressionBuilder.BuildKustoContentsNavigation("cluster", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabase), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKqlDatabase(value, "database"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabase), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKqlDatabase("cluster", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity(value, "database", "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity("cluster", value, "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity), "entityName", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseEntity("cluster", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation), "clusterUri", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation(value, "database", "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation), "databaseName", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation("cluster", value, "entity"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation), "entityName", value => OntologyMBindingExpressionBuilder.BuildKqlDatabaseNavigation("cluster", "database", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSemanticModel), "server", value => OntologyMBindingExpressionBuilder.BuildSemanticModel(value, "model"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSemanticModel), "databaseName", value => OntologyMBindingExpressionBuilder.BuildSemanticModel("server", value));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSemanticModelCube), "server", value => OntologyMBindingExpressionBuilder.BuildSemanticModelCube(value, "model", "cube"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSemanticModelCube), "databaseName", value => OntologyMBindingExpressionBuilder.BuildSemanticModelCube("server", value, "cube"));
        yield return Invalid(nameof(OntologyMBindingExpressionBuilder.BuildSemanticModelCube), "cubeId", value => OntologyMBindingExpressionBuilder.BuildSemanticModelCube("server", "model", value));
    }

    private static TestCaseData Case(string name, Func<string> build, string expected) =>
        new TestCaseData(build, expected).SetName(name);

    private static TestCaseData Invalid(string method, string parameter, Func<string, string> build) =>
        new TestCaseData(build, parameter).SetName($"{method}_{parameter}_validation");

    private static bool ContainsOnlyGraphicCharacters(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (!IsGraphic(CharUnicodeInfo.GetUnicodeCategory(value, index)))
            {
                return false;
            }

            if (char.IsHighSurrogate(value[index]))
            {
                index++;
            }
        }

        return true;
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
}
