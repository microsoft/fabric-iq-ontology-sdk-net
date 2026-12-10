// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Azure;
using Azure.Core;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.E2E.Tests;

[TestFixture]
[Category("PublicModel")]
public class RichAuthoringEndToEndTests
{
    [Test]
    public async Task Lakehouse_And_Eventhouse_Authoring_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        E2ERecordingVariables.Register(session, configuration);
        OntologyClient client = CreateClient(session, configuration);
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        Guid lakehouseId = RequireGuid(configuration.LakehouseId, nameof(configuration.LakehouseId));
        string lakehouseTable = Require(configuration.LakehouseTableName, nameof(configuration.LakehouseTableName));
        string oneLakeDfsEndpoint = Require(configuration.OneLakeDfsEndpoint, nameof(configuration.OneLakeDfsEndpoint));
        string kqlDatabaseName = Require(configuration.KqlDatabaseName, nameof(configuration.KqlDatabaseName));
        string kqlQueryServiceUri = Require(configuration.KqlQueryServiceUri, nameof(configuration.KqlQueryServiceUri));
        string kqlTableName = Require(configuration.KqlTableName, nameof(configuration.KqlTableName));
        string displayName = session.GenerateId("rich_sources_sdk");

        Response<OntologyItem> created = await client.CreateOntologyAsync(
            workspaceId,
            displayName,
            new CreateOntologyOptions { Description = "Rich source authoring E2E" }).ConfigureAwait(false);

        try
        {
            Response<OntologyModel> initial = await client.GetOntologyModelAsync(
                workspaceId,
                created.Value.Id).ConfigureAwait(false);
            Assert.That(initial.Value.Name, Is.EqualTo(displayName));
            OntologyModel authored = BuildCrossSourceModel(
                initial.Value,
                workspaceId,
                lakehouseId,
                lakehouseTable,
                oneLakeDfsEndpoint,
                kqlDatabaseName,
                kqlQueryServiceUri,
                kqlTableName);

            Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                created.Value.Id,
                authored).ConfigureAwait(false);
            OntologyModel readback = update.Value;
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, created.Value.Id, readback).ConfigureAwait(false);
            Assert.That(readback.Name, Is.EqualTo(displayName));
            OntologyProjectedMetric projectedMetric = readback.Metrics
                .OfType<OntologyProjectedMetric>()
                .Single(metric => metric.Name == "Equipment Count");
            projectedMetric.Synonyms.Add("Equipment total");

            Operation<OntologyModel> enrichmentUpdate = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                created.Value.Id,
                readback).ConfigureAwait(false);
            OntologyModel enrichedReadback = enrichmentUpdate.Value;
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, created.Value.Id, enrichedReadback).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(enrichedReadback.Name, Is.EqualTo(displayName));
                Assert.That(enrichedReadback.Tables, Has.Count.EqualTo(2));
                Assert.That(enrichedReadback.Relationships, Has.Count.EqualTo(1));
                Assert.That(enrichedReadback.Entities, Has.Count.EqualTo(2));
                Assert.That(enrichedReadback.EntityRelationships, Has.Count.EqualTo(1));
                Assert.That(enrichedReadback.Rules, Has.Count.EqualTo(1));
                Assert.That(enrichedReadback.Metrics.OfType<OntologyExplicitMetric>(), Has.Exactly(1).Items);
                Assert.That(
                    enrichedReadback.Metrics
                        .OfType<OntologyProjectedMetric>()
                        .Single(metric => metric.Name == "Equipment Count")
                        .Synonyms,
                    Does.Contain("Equipment total"));
                Assert.That(
                    enrichedReadback.Expressions.Select(expression => expression.Expression),
                    Has.Some.Contains(lakehouseId.ToString()));
                Assert.That(
                    enrichedReadback.Tables
                        .SelectMany(table => table.Partitions)
                        .Select(partition => partition.Source)
                        .OfType<OntologyMPartitionSource>()
                        .Select(source => source.Expression),
                    Has.Some.Contains(kqlDatabaseName));
            });
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, created.Value.Id).ConfigureAwait(false);
            await ModelContractAssertions.AssertDeletedAsync(client, workspaceId, created.Value.Id).ConfigureAwait(false);
        }
    }

    [Test]
    public async Task Semantic_Model_Binding_RoundTrip()
    {
        await using RecordedTestSession session = await RecordedTestSession.StartAsync().ConfigureAwait(false);
        E2EConfiguration configuration = E2EConfiguration.Load(session.Mode, session.PlaybackVariables);
        E2ERecordingVariables.Register(session, configuration);
        OntologyClient client = CreateClient(session, configuration);
        Guid workspaceId = Guid.Parse(configuration.WorkspaceId);
        Guid semanticModelWorkspaceId = RequireGuid(
            configuration.SemanticModelWorkspaceId,
            nameof(configuration.SemanticModelWorkspaceId));
        Guid semanticModelId = RequireGuid(configuration.SemanticModelId, nameof(configuration.SemanticModelId));
        string semanticModelName = Require(configuration.SemanticModelName, nameof(configuration.SemanticModelName));
        string semanticModelWorkspaceName = Require(
            configuration.SemanticModelWorkspaceName,
            nameof(configuration.SemanticModelWorkspaceName));
        string semanticModelServer = Require(
            configuration.SemanticModelServer,
            nameof(configuration.SemanticModelServer));
        string semanticModelTable = Require(
            configuration.SemanticModelTableName,
            nameof(configuration.SemanticModelTableName));
        string displayName = session.GenerateId("semantic_binding_sdk");

        Response<OntologyItem> created = await client.CreateOntologyAsync(
            workspaceId,
            displayName,
            new CreateOntologyOptions { Description = "Semantic model binding E2E" }).ConfigureAwait(false);

        try
        {
            Response<OntologyModel> initial = await client.GetOntologyModelAsync(
                workspaceId,
                created.Value.Id).ConfigureAwait(false);
            OntologyModel model = initial.Value;
            Assert.That(model.Name, Is.EqualTo(displayName));
            model.Description = "Semantic model binding E2E";
            var source = new OntologyNamedExpression
            {
                Name = "SemanticModelSource",
                Kind = "m",
                Expression = OntologyMBindingExpressionBuilder.BuildSemanticModelCube(
                    $"{semanticModelServer.TrimEnd('/')}/v1.0/myorg/{Uri.EscapeDataString(semanticModelWorkspaceName)}",
                    semanticModelName,
                    "Model")
            };
            model.Expressions.Add(source);

            var companyId = new OntologyColumn
            {
                Name = "Company_ID",
                DataType = "int64",
                SourceColumn = "Company_ID",
                IsKey = true
            };
            var companyName = new OntologyColumn
            {
                Name = "Company",
                DataType = "int64",
                SourceColumn = "Company"
            };
            var table = new OntologyTable
            {
                Name = semanticModelTable,
                Columns = { companyId, companyName },
                Partitions =
                {
                    new OntologyPartition
                    {
                        Name = semanticModelTable,
                        Mode = "directQuery",
                        Source = new OntologyEntityPartitionSource
                        {
                            ExpressionSource = source.Name,
                            EntityName = semanticModelTable
                        }
                    }
                }
            };
            model.Tables.Add(table);
            model.Entities.Add(new OntologyEntity
            {
                Name = "Company",
                LineageTag = "entity-company",
                BackingTable = table.Name,
                KeyProperties = { "Company_ID" },
                ResourceLinks =
                {
                    new OntologyFabricItemResourceLink
                    {
                        Description = "Source semantic model",
                        Item = new OntologyFabricItemDirectReference(
                            semanticModelWorkspaceId,
                            semanticModelId)
                    }
                },
                Properties =
                {
                    Property("Company_ID", "int64", table, companyId),
                    Property("Company", "int64", table, companyName)
                }
            });

            Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                created.Value.Id,
                model).ConfigureAwait(false);
            OntologyModel readback = update.Value;
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, created.Value.Id, readback).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(readback.Name, Is.EqualTo(displayName));
                Assert.That(readback.Expressions, Has.Count.EqualTo(1));
                Assert.That(readback.Tables, Has.Count.EqualTo(1));
                Assert.That(readback.Entities, Has.Count.EqualTo(1));
                Assert.That(
                    readback.Expressions.Single().Expression,
                    Does.Contain(semanticModelName));
                Assert.That(
                    readback.Tables
                        .Single()
                        .Partitions
                        .Select(partition => partition.Source)
                        .OfType<OntologyEntityPartitionSource>()
                        .Select(partition => partition.EntityName),
                    Does.Contain(semanticModelTable));
            });
            readback.Entities.Single().Description = "Second edit from committed semantic model binding";
            Operation<OntologyModel> secondUpdate = await client.ReplaceOntologyModelAsync(
                WaitUntil.Completed, workspaceId, created.Value.Id, readback).ConfigureAwait(false);
            Assert.That(secondUpdate.Value.Entities.Single().Description,
                Is.EqualTo("Second edit from committed semantic model binding"));
            await ModelContractAssertions.AssertPersistedAsync(
                client, workspaceId, created.Value.Id, secondUpdate.Value).ConfigureAwait(false);
        }
        finally
        {
            await client.DeleteOntologyAsync(workspaceId, created.Value.Id).ConfigureAwait(false);
            await ModelContractAssertions.AssertDeletedAsync(client, workspaceId, created.Value.Id).ConfigureAwait(false);
        }
    }

    private static OntologyClient CreateClient(
        RecordedTestSession session,
        E2EConfiguration configuration)
    {
        TokenCredential credential = E2EConfiguration.BuildCredential(session.Mode);
        return configuration.CreateClient(
            credential,
            new OntologyClientOptions { Transport = session.CreateTransport() });
    }

    private static OntologyModel BuildCrossSourceModel(
        OntologyModel model,
        Guid workspaceId,
        Guid lakehouseId,
        string lakehouseTable,
        string oneLakeDfsEndpoint,
        string kqlDatabaseName,
        string kqlQueryServiceUri,
        string kqlTableName)
    {
        model.Description = "Equipment and telemetry ontology";
        model.ReusableProperties.Add(new OntologyReusableProperty
        {
            Name = "Name",
            LineageTag = "reusable-name",
            Description = "Human-readable name"
        });

        var lakehouseSource = new OntologyNamedExpression
        {
            Name = "LakehouseSource",
            Kind = "m",
            Expression = OntologyMBindingExpressionBuilder.BuildOneLake(
                oneLakeDfsEndpoint,
                workspaceId,
                lakehouseId)
        };
        model.Expressions.Add(lakehouseSource);

        var equipmentId = Column("EquipmentId", "string", isKey: true);
        var equipmentName = Column("Name", "string");
        var site = Column("Site", "string");
        var currentTemperature = Column("Temperature", "double");
        var equipment = new OntologyTable
        {
            Name = "Equipment",
            Columns = { equipmentId, equipmentName, site, currentTemperature },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Equipment",
                    Mode = "directLake",
                    Source = new OntologyEntityPartitionSource
                    {
                        ExpressionSource = lakehouseSource.Name,
                        SchemaName = "dbo",
                        EntityName = lakehouseTable
                    }
                }
            },
            Measures =
            {
                new OntologyMeasure
                {
                    Name = "Equipment Count",
                    Expression = "COUNTROWS(Equipment)",
                    FormatString = "0"
                }
            }
        };
        model.Tables.Add(equipment);

        var telemetryEquipmentId = Column("EquipmentId", "string");
        var timestamp = Column("Timestamp", "dateTime");
        var temperature = Column("Temperature", "double");
        var telemetry = new OntologyTable
        {
            Name = "Telemetry",
            Columns = { telemetryEquipmentId, timestamp, temperature },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Telemetry",
                    Mode = "directQuery",
                    Source = new OntologyMPartitionSource
                    {
                        Expression = OntologyMBindingExpressionBuilder.BuildKustoContentsTable(
                            kqlQueryServiceUri,
                            kqlDatabaseName,
                            kqlTableName)
                    }
                }
            }
        };
        model.Tables.Add(telemetry);

        OntologyTableRelationship tableRelationship = OntologyTableRelationship.Create(
            "TelemetryEquipment",
            new OntologyRelationshipColumnPair(
                telemetry,
                telemetryEquipmentId,
                equipment,
                equipmentId));
        model.Relationships.Add(tableRelationship);

        var equipmentEntity = new OntologyEntity
        {
            Name = "Equipment",
            LineageTag = "entity-equipment",
            BackingTable = equipment.Name,
            KeyProperties = { "EquipmentId" },
            Properties =
            {
                Property("EquipmentId", "string", equipment, equipmentId),
                new OntologyEntityProperty
                {
                    Name = "Name",
                    LineageTag = "property-equipment-name",
                    DataType = "string",
                    ReusableProperty = "Name",
                    BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration
                    {
                        ValueColumn = new OntologyColumnReference(equipment, equipmentName)
                    }
                },
                Property("Site", "string", equipment, site),
                Property("CurrentTemperature", "double", equipment, currentTemperature)
            }
        };
        var observationEntity = new OntologyEntity
        {
            Name = "TelemetryObservation",
            LineageTag = "entity-observation",
            BackingTable = telemetry.Name,
            KeyProperties = { "EquipmentId", "Timestamp" },
            Properties =
            {
                Property("EquipmentId", "string", telemetry, telemetryEquipmentId),
                Property("Timestamp", "dateTime", telemetry, timestamp),
                Property("Temperature", "double", telemetry, temperature)
            }
        };
        model.Entities.Add(equipmentEntity);
        model.Entities.Add(observationEntity);
        model.EntityRelationships.Add(OntologyEntityRelationship.Create(
            new OntologyQualifiedName("default", "ObservedFor"),
            observationEntity,
            equipmentEntity,
            new OntologyRelationshipBackingConfiguration(tableRelationship)));
        model.Rules.Add(new OntologyRule
        {
            QualifiedName = new OntologyQualifiedName("default", "TemperatureObservation"),
            LineageTag = "rule-temperature-observation",
            Statement = "Every telemetry observation belongs to one equipment item.",
            ReferencedEntities =
            {
                new OntologyRuleEntityReference
                {
                    EntityQualifiedName = new OntologyQualifiedName("default", "TelemetryObservation"),
                    PropertyScope = "specific",
                    PropertyQualifiedNames =
                    {
                        new OntologyQualifiedName("default", "Temperature")
                    }
                }
            },
            ReferencedRelationshipQualifiedNames =
            {
                new OntologyQualifiedName("default", "ObservedFor")
            }
        });
        model.Metrics.Add(new OntologyEnrichmentMetric
        {
            Name = equipment.Measures[0].Name,
            Synonyms = { "Asset count" }
        });
        model.Metrics.Add(new OntologyExplicitMetric
        {
            QualifiedName = new OntologyQualifiedName("default", "AverageTemperature"),
            LineageTag = "metric-average-temperature",
            DataType = "double",
            Expression = new OntologyMetricExpression
            {
                Dialect = "KQL",
                Expression = $"avg({temperature.Name})"
            },
            FormatString = "0.0",
            TargetScopes = { new OntologyMetricTargetScope { Table = telemetry.Name } }
        });

        return model;
    }

    private static OntologyColumn Column(string name, string dataType, bool isKey = false) =>
        new()
        {
            Name = name,
            DataType = dataType,
            SourceColumn = name,
            IsKey = isKey
        };

    private static OntologyEntityProperty Property(
        string name,
        string dataType,
        OntologyTable table,
        OntologyColumn column) =>
        new()
        {
            Name = name,
            LineageTag = $"property-{name.ToLowerInvariant()}",
            DataType = dataType,
            BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration
            {
                ValueColumn = new OntologyColumnReference(table, column)
            }
        };

    private static Guid RequireGuid(string? value, string name)
    {
        string required = Require(value, name);
        return Guid.Parse(required);
    }

    private static string Require(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"Missing E2E setting '{name}'.");
        }

        return value;
    }
}
