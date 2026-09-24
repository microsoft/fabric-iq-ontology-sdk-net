// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyTableSourceBindingTests
{
    private static readonly Guid WorkspaceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ItemId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly string[] FactoryNames =
    {
        "CreateLakehouseTable",
        "CreateEventhouseTable",
        "CreateEventhouseQuery",
        "CreateKqlDatabaseTable",
        "CreateSqlTable",
        "CreateFabricWarehouseTable",
        "CreateSqlQuery",
        "CreateSemanticModelTable"
    };

    [Test]
    public void Lakehouse_table_uses_named_OneLake_expression_and_directLake_entity_partition()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateLakehouseTable(
            "EquipmentPartition",
            "LakehouseSource",
            "https://onelake.dfs.fabric.microsoft.com",
            WorkspaceId,
            ItemId,
            "dbo",
            "Equipment");

        AssertBinding(
            binding,
            "EquipmentPartition",
            "directLake",
            "LakehouseSource",
            "let Source = AzureStorage.DataLake(\"https://onelake.dfs.fabric.microsoft.com/11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222\", [HierarchicalNavigation=true]) in Source",
            "dbo",
            "Equipment");
    }

    [Test]
    public void Eventhouse_table_uses_inline_canonical_M_and_directQuery()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateEventhouseTable(
            "TelemetryPartition",
            "https://cluster.kusto.fabric.microsoft.com",
            "Operations",
            "Telemetry");

        AssertInlineBinding(
            binding,
            "TelemetryPartition",
            "let Source = AzureDataExplorer.Contents(\"https://cluster.kusto.fabric.microsoft.com\", \"Operations\", \"Telemetry\") in Source");
    }

    [Test]
    public void Eventhouse_query_uses_inline_canonical_M_and_directQuery()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateEventhouseQuery(
            "TelemetryPartition",
            "https://cluster.kusto.fabric.microsoft.com",
            "Operations",
            "Telemetry | take 10");

        AssertInlineBinding(
            binding,
            "TelemetryPartition",
            "let Source = AzureDataExplorer.Contents(\"https://cluster.kusto.fabric.microsoft.com\", \"Operations\", \"Telemetry | take 10\") in Source");
    }

    [Test]
    public void Kql_database_table_uses_inline_canonical_M_and_directQuery()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateKqlDatabaseTable(
            "TelemetryPartition",
            "https://cluster.kusto.fabric.microsoft.com",
            "Operations",
            "Telemetry");

        AssertInlineBinding(
            binding,
            "TelemetryPartition",
            "let Source = AzureDataExplorer.KqlDatabase(\"https://cluster.kusto.fabric.microsoft.com\", \"Operations\", \"Telemetry\", [MaxRows = null, MaxSize = null, NoTruncate = null, AdditionalSetStatements = null]) in Source");
    }

    [Test]
    public void Sql_table_uses_inline_table_navigation_and_directQuery()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateSqlTable(
            "EquipmentPartition",
            "server.database.windows.net",
            "Operations",
            "dbo",
            "Equipment");

        AssertInlineBinding(
            binding,
            "EquipmentPartition",
            "let Source = Sql.Database(\"server.database.windows.net\", \"Operations\"), Data = Source{[Schema=\"dbo\", Item=\"Equipment\"]}[Data] in Data");
    }

    [Test]
    public void Fabric_Warehouse_table_uses_named_database_expression_and_directLake_entity_partition()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateFabricWarehouseTable(
            "EquipmentPartition",
            "WarehouseSource",
            "server.datawarehouse.fabric.microsoft.com",
            "Operations",
            "dbo",
            "Equipment");

        AssertBinding(
            binding,
            "EquipmentPartition",
            "directLake",
            "WarehouseSource",
            "let Source = Sql.Database(\"server.datawarehouse.fabric.microsoft.com\", \"Operations\") in Source",
            "dbo",
            "Equipment");
    }

    [Test]
    public void Sql_query_uses_inline_canonical_M_and_directQuery()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateSqlQuery(
            "OrdersPartition",
            "server.datawarehouse.fabric.microsoft.com",
            "Operations",
            "SELECT * FROM dbo.Orders");

        AssertInlineBinding(
            binding,
            "OrdersPartition",
            "let Source = Sql.Database(\"server.datawarehouse.fabric.microsoft.com\", \"Operations\", [Query=\"SELECT * FROM dbo.Orders\"]) in Source");
    }

    [Test]
    public void Semantic_model_table_uses_named_cube_expression_and_directQuery_entity_partition()
    {
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateSemanticModelTable(
            "CompanyPartition",
            "SemanticModelSource",
            "powerbi://api.powerbi.com/v1.0/myorg/Operations",
            "OperationsModel",
            "Model",
            "Company");

        AssertBinding(
            binding,
            "CompanyPartition",
            "directQuery",
            "SemanticModelSource",
            "let Source = AnalysisServices.Database(\"powerbi://api.powerbi.com/v1.0/myorg/Operations\", \"OperationsModel\"), Cubes = Table.Combine(Source[Data]), Cube = Cubes{[Id=\"Model\", Kind=\"Cube\"]}[Data] in Cube",
            null,
            "Company");
    }

    [Test]
    public void Optional_item_reference_is_wrapped_as_separate_resource_link_metadata()
    {
        var reference = new OntologyFabricItemDirectReference(WorkspaceId, ItemId);

        OntologyTableSourceBinding withLink = OntologyTableSourceBinding.CreateEventhouseTable(
            "TelemetryPartition",
            "cluster",
            "database",
            "Telemetry",
            reference);
        OntologyTableSourceBinding withoutLink = OntologyTableSourceBinding.CreateEventhouseTable(
            "TelemetryPartition",
            "cluster",
            "database",
            "Telemetry");

        Assert.Multiple(() =>
        {
            Assert.That(withLink.ResourceLink, Is.Not.Null);
            Assert.That(withLink.ResourceLink!.Type, Is.EqualTo("FabricItem"));
            Assert.That(withLink.ResourceLink.Item, Is.TypeOf<OntologyFabricItemDirectReference>());
            Assert.That(
                ((OntologyFabricItemDirectReference)withLink.ResourceLink.Item!).WorkspaceId,
                Is.EqualTo(WorkspaceId));
            Assert.That(
                ((OntologyFabricItemDirectReference)withLink.ResourceLink.Item!).ItemId,
                Is.EqualTo(ItemId));
            Assert.That(withoutLink.ResourceLink, Is.Null);
            Assert.That(withLink.Partition.ToJsonObject().ContainsKey("resourceLink"), Is.False);
        });
    }

    [Test]
    public void Compilation_result_has_a_private_constructor_and_get_only_outputs()
    {
        System.Reflection.MethodInfo[] factories = typeof(OntologyTableSourceBinding)
            .GetMethods(System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.DeclaredOnly);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(OntologyTableSourceBinding).GetConstructors(), Is.Empty);
            Assert.That(typeof(OntologyTableSourceBinding).GetProperty("Partition")!.CanWrite, Is.False);
            Assert.That(typeof(OntologyTableSourceBinding).GetProperty("NamedExpression")!.CanWrite, Is.False);
            Assert.That(typeof(OntologyTableSourceBinding).GetProperty("ResourceLink")!.CanWrite, Is.False);
            Assert.That(
                factories.Select(method => method.Name),
                Is.EquivalentTo(FactoryNames));
            Assert.That(
                factories.SelectMany(method => method.GetParameters()).Select(parameter => parameter.Name),
                Has.None.EqualTo("mode"));
            Assert.That(typeof(OntologyTableSourceBinding).GetMethod("Apply"), Is.Null);
        });
    }

    [TestCaseSource(nameof(RequiredStringArguments))]
    public void Required_strings_reject_null_blank_and_malformed_UTF16_with_parameter_name(
        Func<string, OntologyTableSourceBinding> create,
        string parameterName)
    {
        ArgumentNullException? nullException = Assert.Throws<ArgumentNullException>(() => create(null!));
        ArgumentException? emptyException = Assert.Throws<ArgumentException>(() => create(string.Empty));
        ArgumentException? whitespaceException = Assert.Throws<ArgumentException>(() => create(" \t"));
        ArgumentException? malformedException = Assert.Throws<ArgumentException>(() => create("\uD800"));

        Assert.Multiple(() =>
        {
            Assert.That(nullException!.ParamName, Is.EqualTo(parameterName));
            Assert.That(emptyException!.ParamName, Is.EqualTo(parameterName));
            Assert.That(whitespaceException!.ParamName, Is.EqualTo(parameterName));
            Assert.That(malformedException!.ParamName, Is.EqualTo(parameterName));
        });
    }

    [Test]
    public void Lakehouse_rejects_empty_GUIDs_with_parameter_name()
    {
        ArgumentException? workspaceException = Assert.Throws<ArgumentException>(() =>
            OntologyTableSourceBinding.CreateLakehouseTable(
                "Partition",
                "Source",
                "endpoint",
                Guid.Empty,
                ItemId,
                "dbo",
                "Table"));
        ArgumentException? itemException = Assert.Throws<ArgumentException>(() =>
            OntologyTableSourceBinding.CreateLakehouseTable(
                "Partition",
                "Source",
                "endpoint",
                WorkspaceId,
                Guid.Empty,
                "dbo",
                "Table"));

        Assert.Multiple(() =>
        {
            Assert.That(workspaceException!.ParamName, Is.EqualTo("workspaceId"));
            Assert.That(itemException!.ParamName, Is.EqualTo("itemId"));
        });
    }

    [Test]
    public void Binding_outputs_round_trip_through_the_existing_serializer()
    {
        var reference = new OntologyFabricItemDirectReference(WorkspaceId, ItemId);
        OntologyTableSourceBinding binding = OntologyTableSourceBinding.CreateFabricWarehouseTable(
            "EquipmentPartition",
            "WarehouseSource",
            "server",
            "database",
            "dbo",
            "Equipment",
            reference);
        var model = new OntologyModel();
        model.Expressions.Add(binding.NamedExpression!);
        model.Tables.Add(new OntologyTable
        {
            Name = "Equipment",
            Partitions = { binding.Partition }
        });
        model.Entities.Add(new OntologyEntity
        {
            Name = "Equipment",
            ResourceLinks = { binding.ResourceLink! }
        });

        OntologyModel roundTripped =
            OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));

        Assert.Multiple(() =>
        {
            Assert.That(roundTripped.Expressions.Single().Name, Is.EqualTo("WarehouseSource"));
            Assert.That(roundTripped.Tables.Single().Partitions.Single().Mode, Is.EqualTo("directLake"));
            Assert.That(
                roundTripped.Tables.Single().Partitions.Single().Source,
                Is.TypeOf<OntologyEntityPartitionSource>());
            Assert.That(
                ((OntologyEntityPartitionSource)roundTripped.Tables.Single().Partitions.Single().Source!)
                    .ExpressionSource,
                Is.EqualTo("WarehouseSource"));
            Assert.That(
                ((OntologyFabricItemDirectReference)((OntologyFabricItemResourceLink)roundTripped.Entities
                    .Single().ResourceLinks.Single()).Item!).ItemId,
                Is.EqualTo(ItemId));
        });
    }

    [Test]
    public void Low_level_models_still_represent_future_modes_and_shapes()
    {
        OntologyModel model = OntologyModelSerializer.Deserialize(
            """{"model":{"tables":[{"name":"Future","partitions":[{"name":"P","mode":"futureMode","source":{"type":"futureSource","payload":{"keep":true}}}]}]}}""");

        model.Tables[0].Description = "Edited";

        JsonObject serialized = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.Multiple(() =>
        {
            Assert.That(model.Tables[0].Partitions[0].Mode, Is.EqualTo("futureMode"));
            Assert.That(model.Tables[0].Partitions[0].Source, Is.TypeOf<OntologyUnknownPartitionSource>());
            Assert.That(
                serialized["model"]!["tables"]![0]!["partitions"]![0]!["source"]!["payload"]!["keep"]!
                    .GetValue<bool>(),
                Is.True);
        });
    }

    private static IEnumerable<TestCaseData> RequiredStringArguments()
    {
        yield return Invalid("Lakehouse_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateLakehouseTable(value, "Source", "endpoint", WorkspaceId, ItemId, "dbo", "Table"));
        yield return Invalid("Lakehouse_expressionName", "expressionName", value =>
            OntologyTableSourceBinding.CreateLakehouseTable("Partition", value, "endpoint", WorkspaceId, ItemId, "dbo", "Table"));
        yield return Invalid("Lakehouse_oneLakeDfsEndpoint", "oneLakeDfsEndpoint", value =>
            OntologyTableSourceBinding.CreateLakehouseTable("Partition", "Source", value, WorkspaceId, ItemId, "dbo", "Table"));
        yield return Invalid("Lakehouse_schemaName", "schemaName", value =>
            OntologyTableSourceBinding.CreateLakehouseTable("Partition", "Source", "endpoint", WorkspaceId, ItemId, value, "Table"));
        yield return Invalid("Lakehouse_tableName", "tableName", value =>
            OntologyTableSourceBinding.CreateLakehouseTable("Partition", "Source", "endpoint", WorkspaceId, ItemId, "dbo", value));

        yield return Invalid("EventhouseTable_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateEventhouseTable(value, "cluster", "database", "table"));
        yield return Invalid("EventhouseTable_clusterUri", "clusterUri", value =>
            OntologyTableSourceBinding.CreateEventhouseTable("Partition", value, "database", "table"));
        yield return Invalid("EventhouseTable_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateEventhouseTable("Partition", "cluster", value, "table"));
        yield return Invalid("EventhouseTable_tableOrFunctionName", "tableOrFunctionName", value =>
            OntologyTableSourceBinding.CreateEventhouseTable("Partition", "cluster", "database", value));

        yield return Invalid("EventhouseQuery_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateEventhouseQuery(value, "cluster", "database", "query"));
        yield return Invalid("EventhouseQuery_clusterUri", "clusterUri", value =>
            OntologyTableSourceBinding.CreateEventhouseQuery("Partition", value, "database", "query"));
        yield return Invalid("EventhouseQuery_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateEventhouseQuery("Partition", "cluster", value, "query"));
        yield return Invalid("EventhouseQuery_query", "query", value =>
            OntologyTableSourceBinding.CreateEventhouseQuery("Partition", "cluster", "database", value));

        yield return Invalid("KqlDatabaseTable_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateKqlDatabaseTable(value, "cluster", "database", "table"));
        yield return Invalid("KqlDatabaseTable_clusterUri", "clusterUri", value =>
            OntologyTableSourceBinding.CreateKqlDatabaseTable("Partition", value, "database", "table"));
        yield return Invalid("KqlDatabaseTable_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateKqlDatabaseTable("Partition", "cluster", value, "table"));
        yield return Invalid("KqlDatabaseTable_tableOrFunctionName", "tableOrFunctionName", value =>
            OntologyTableSourceBinding.CreateKqlDatabaseTable("Partition", "cluster", "database", value));

        yield return Invalid("SqlTable_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateSqlTable(value, "server", "database", "dbo", "Table"));
        yield return Invalid("SqlTable_server", "server", value =>
            OntologyTableSourceBinding.CreateSqlTable("Partition", value, "database", "dbo", "Table"));
        yield return Invalid("SqlTable_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateSqlTable("Partition", "server", value, "dbo", "Table"));
        yield return Invalid("SqlTable_schemaName", "schemaName", value =>
            OntologyTableSourceBinding.CreateSqlTable("Partition", "server", "database", value, "Table"));
        yield return Invalid("SqlTable_tableName", "tableName", value =>
            OntologyTableSourceBinding.CreateSqlTable("Partition", "server", "database", "dbo", value));

        yield return Invalid("FabricWarehouse_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable(value, "Source", "server", "database", "dbo", "Table"));
        yield return Invalid("FabricWarehouse_expressionName", "expressionName", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable("Partition", value, "server", "database", "dbo", "Table"));
        yield return Invalid("FabricWarehouse_server", "server", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable("Partition", "Source", value, "database", "dbo", "Table"));
        yield return Invalid("FabricWarehouse_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable("Partition", "Source", "server", value, "dbo", "Table"));
        yield return Invalid("FabricWarehouse_schemaName", "schemaName", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable("Partition", "Source", "server", "database", value, "Table"));
        yield return Invalid("FabricWarehouse_tableName", "tableName", value =>
            OntologyTableSourceBinding.CreateFabricWarehouseTable("Partition", "Source", "server", "database", "dbo", value));

        yield return Invalid("SqlQuery_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateSqlQuery(value, "server", "database", "query"));
        yield return Invalid("SqlQuery_server", "server", value =>
            OntologyTableSourceBinding.CreateSqlQuery("Partition", value, "database", "query"));
        yield return Invalid("SqlQuery_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateSqlQuery("Partition", "server", value, "query"));
        yield return Invalid("SqlQuery_query", "query", value =>
            OntologyTableSourceBinding.CreateSqlQuery("Partition", "server", "database", value));

        yield return Invalid("SemanticModel_partitionName", "partitionName", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable(value, "Source", "server", "database", "cube", "table"));
        yield return Invalid("SemanticModel_expressionName", "expressionName", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable("Partition", value, "server", "database", "cube", "table"));
        yield return Invalid("SemanticModel_server", "server", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable("Partition", "Source", value, "database", "cube", "table"));
        yield return Invalid("SemanticModel_databaseName", "databaseName", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable("Partition", "Source", "server", value, "cube", "table"));
        yield return Invalid("SemanticModel_cubeId", "cubeId", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable("Partition", "Source", "server", "database", value, "table"));
        yield return Invalid("SemanticModel_tableName", "tableName", value =>
            OntologyTableSourceBinding.CreateSemanticModelTable("Partition", "Source", "server", "database", "cube", value));
    }

    private static TestCaseData Invalid(
        string name,
        string parameterName,
        Func<string, OntologyTableSourceBinding> create) =>
        new TestCaseData(create, parameterName).SetName(name);

    private static void AssertBinding(
        OntologyTableSourceBinding binding,
        string partitionName,
        string mode,
        string expressionName,
        string expression,
        string? schemaName,
        string tableName)
    {
        Assert.Multiple(() =>
        {
            Assert.That(binding.Partition.Name, Is.EqualTo(partitionName));
            Assert.That(binding.Partition.Mode, Is.EqualTo(mode));
            Assert.That(binding.Partition.Source, Is.TypeOf<OntologyEntityPartitionSource>());
            Assert.That(binding.NamedExpression, Is.Not.Null);
            Assert.That(binding.NamedExpression!.Name, Is.EqualTo(expressionName));
            Assert.That(binding.NamedExpression.Kind, Is.EqualTo("m"));
            Assert.That(binding.NamedExpression.Expression, Is.EqualTo(expression));
            Assert.That(binding.ResourceLink, Is.Null);
        });

        var source = (OntologyEntityPartitionSource)binding.Partition.Source!;
        var expectedSource = new JsonObject
        {
            ["type"] = "entity",
            ["expressionSource"] = expressionName,
            ["entityName"] = tableName
        };
        if (schemaName is not null)
        {
            expectedSource["schemaName"] = schemaName;
        }

        Assert.Multiple(() =>
        {
            Assert.That(source.ExpressionSource, Is.EqualTo(expressionName));
            Assert.That(source.SchemaName, Is.EqualTo(schemaName));
            Assert.That(source.EntityName, Is.EqualTo(tableName));
            Assert.That(
                JsonNode.DeepEquals(
                    binding.NamedExpression!.ToJsonObject(),
                    new JsonObject
                    {
                        ["name"] = expressionName,
                        ["kind"] = "m",
                        ["expression"] = expression
                    }),
                Is.True);
            Assert.That(
                JsonNode.DeepEquals(
                    binding.Partition.ToJsonObject(),
                    new JsonObject
                    {
                        ["name"] = partitionName,
                        ["mode"] = mode,
                        ["source"] = expectedSource
                    }),
                Is.True);
        });
    }

    private static void AssertInlineBinding(
        OntologyTableSourceBinding binding,
        string partitionName,
        string expression)
    {
        Assert.Multiple(() =>
        {
            Assert.That(binding.Partition.Name, Is.EqualTo(partitionName));
            Assert.That(binding.Partition.Mode, Is.EqualTo("directQuery"));
            Assert.That(binding.Partition.Source, Is.TypeOf<OntologyMPartitionSource>());
            Assert.That(((OntologyMPartitionSource)binding.Partition.Source!).Expression, Is.EqualTo(expression));
            Assert.That(binding.NamedExpression, Is.Null);
            Assert.That(binding.ResourceLink, Is.Null);
            Assert.That(
                JsonNode.DeepEquals(
                    binding.Partition.ToJsonObject(),
                    new JsonObject
                    {
                        ["name"] = partitionName,
                        ["mode"] = "directQuery",
                        ["source"] = new JsonObject
                        {
                            ["type"] = "m",
                            ["expression"] = expression
                        }
                    }),
                Is.True);
        });
    }
}
