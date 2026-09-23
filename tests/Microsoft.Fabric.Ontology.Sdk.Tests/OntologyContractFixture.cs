// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

internal static class OntologyContractFixture
{
    internal static OntologyModel CreateServiceProfile()
    {
        OntologyModel model = CreateCompleteModel();
        OntologyReusableProperty reusable = model.ReusableProperties[0];
        model.ReusableProperties[0] = new OntologyReusableProperty
        {
            Name = reusable.Name,
            Description = reusable.Description,
            LineageTag = reusable.LineageTag
        };
        OntologyEntity truck = model.Entities[1];
        truck.Properties.Remove(truck.Properties.Single(property => property.Name == "LocationHistory"));
        truck.BaseEntityTypeQualifiedName = null;
        truck.RevertMetadataOverride("description");
        OntologyEntityProperty owner = truck.Properties.Single(property => property.Name == "Owner");
        int ownerIndex = truck.Properties.IndexOf(owner);
        truck.Properties[ownerIndex] = new OntologyEntityProperty
        {
            Name = owner.Name,
            LineageTag = owner.LineageTag,
            DataType = owner.DataType,
            BackingConfiguration = owner.BackingConfiguration
        };
        model.Rules[0].QualifiedName = new OntologyQualifiedName(
            OntologyQualifiedName.DefaultNamespace,
            model.Rules[0].DisplayName!);
        return model;
    }

    internal static OntologyModel CreateCompleteModel()
    {
        var model = new OntologyModel { Description = "Fleet maintenance" };
        model.Namespaces.Add(OntologyNamespace.CreateDefault());
        model.Namespaces.Add(new OntologyNamespace
        {
            Name = "urn:fleet",
            LineageTag = "ns-fleet",
            Description = "Fleet operations",
            Annotations = { Annotation("owner", "Operations") }
        });
        model.ReusableProperties.Add(new OntologyReusableProperty
        {
            Name = "Owner",
            LineageTag = "rp-owner",
            Description = "Responsible team",
            Annotations = { Annotation("classification", "Business") },
            Synonyms = { "Steward" }
        });
        model.Expressions.Add(new OntologyNamedExpression
        {
            Name = "DatabaseQuery",
            Kind = "m",
            Expression = "let\n    Source = Sql.Database(\"server\", \"database\")\nin\n    Source",
            LineageTag = "expression-database",
            Description = "Fleet source",
            Annotations = { Annotation("environment", "Example") }
        });
        model.Tables.Add(new OntologyTable
        {
            Name = "Trucks",
            Description = "Truck master data",
            LineageTag = "table-trucks",
            SourceLineageTag = "source-trucks",
            IsHidden = false,
            DataCategory = "Regular",
            Annotations = { Annotation("source", "Warehouse") },
            Columns =
            {
                new OntologyColumn
                {
                    Name = "Id",
                    Type = "data",
                    DataType = "int64",
                    Description = "Truck identifier",
                    SourceColumn = "TruckId",
                    LineageTag = "column-truck-id",
                    SourceLineageTag = "source-truck-id",
                    IsHidden = false,
                    IsKey = true,
                    IsNullable = false,
                    IsUnique = true,
                    FormatString = "0",
                    DataCategory = "Regular",
                    Annotations = { Annotation("businessKey", "true") }
                },
                new OntologyColumn { Name = "SiteId", DataType = "int64", SourceColumn = "SiteId" },
                new OntologyColumn { Name = "Owner", DataType = "string", SourceColumn = "Team" }
            },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Trucks",
                    Mode = "directLake",
                    Description = "Warehouse table",
                    Source = new OntologyEntityPartitionSource
                    {
                        ExpressionSource = "DatabaseQuery", EntityName = "Trucks", SchemaName = "dbo"
                    },
                    Annotations = { Annotation("refreshOwner", "Source") }
                }
            },
            Measures =
            {
                new OntologyMeasure
                {
                    Name = "Truck Count",
                    Expression = "COUNTROWS(Trucks)",
                    LineageTag = "measure-trucks",
                    SourceLineageTag = "source-measure-trucks",
                    Description = "Number of trucks",
                    IsHidden = false,
                    FormatString = "0",
                    DisplayFolder = "Fleet",
                    DataCategory = "Regular",
                    Annotations = { Annotation("unit", "trucks") }
                }
            }
        });
        model.Tables.Add(new OntologyTable
        {
            Name = "Telemetry",
            Columns =
            {
                Column("TruckId", "int64"), Column("SiteId", "int64"), Column("Ts", "dateTime"),
                Column("Temperature", "double"), Column("Lat", "double"), Column("Raw", "string")
            },
            Partitions =
            {
                new OntologyPartition
                {
                    Name = "Telemetry",
                    Mode = "directQuery",
                    Source = new OntologyMPartitionSource
                    {
                        Expression = "let\n    Source = AzureDataExplorer.Contents(\"https://example.kusto.windows.net\", \"Fleet\", \"Telemetry\")\nin\n    Source"
                    }
                }
            }
        });
        model.Tables.Add(new OntologyTable { Name = "Depots", Columns = { Column("Id", "int64") } });
        model.Tables.Add(new OntologyTable
        {
            Name = "Assignments",
            Columns = { Column("TruckId", "int64"), Column("DepotId", "int64") }
        });
        model.Relationships.Add(new OntologyMultiColumnRelationship
        {
            Name = "TruckTelemetry",
            FromTable = "Trucks",
            ToTable = "Telemetry",
            FromColumns = { "Id", "SiteId" },
            ToColumns = { "TruckId", "SiteId" },
            FromCardinality = "one",
            ToCardinality = "many",
            IsActive = true,
            CrossFilteringBehavior = "oneDirection",
            Annotations = { Annotation("purpose", "Telemetry join") }
        });
        model.Relationships.Add(new OntologyTableRelationship
        {
            Name = "TruckAssignment",
            FromTable = "Assignments",
            FromColumn = "TruckId",
            ToTable = "Trucks",
            ToColumn = "Id"
        });
        model.Relationships.Add(new OntologyTableRelationship
        {
            Name = "DepotAssignment",
            FromTable = "Assignments",
            FromColumn = "DepotId",
            ToTable = "Depots",
            ToColumn = "Id"
        });
        model.Entities.Add(new OntologyEntity
        {
            Name = "Vehicle",
            LineageTag = "entity-vehicle",
            Description = "Transport asset",
            Properties =
            {
                new OntologyEntityProperty
                {
                    Name = "Owner", LineageTag = "property-vehicle-owner", DataType = "string",
                    ReusableProperty = "Owner"
                }
            }
        });
        model.Entities.Add(new OntologyEntity
        {
            QualifiedName = new OntologyQualifiedName("urn:fleet", "Truck"),
            LineageTag = "entity-truck",
            BaseEntityTypeQualifiedName = new OntologyQualifiedName("default", "Vehicle"),
            BackingTable = "Trucks",
            Description = "Operational truck",
            OverriddenMetadataFields = { "description" },
            KeyPropertyQualifiedNames = { new OntologyQualifiedName("default", "Id") },
            Synonyms = { "Lorry" },
            Annotations = { Annotation("domain", "Fleet") },
            AdditionalBackingTables =
            {
                new OntologyAdditionalBackingTable
                {
                    Table = "Telemetry", Relationship = "TruckTelemetry",
                    Annotations = { Annotation("purpose", "Observations") }
                }
            },
            Properties =
            {
                new OntologyEntityProperty
                {
                    Name = "Id", LineageTag = "property-truck-id", DataType = "int64",
                    BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration { ValueColumn = Reference("Trucks", "Id") }
                },
                new OntologyEntityProperty
                {
                    Name = "Owner",
                    LineageTag = "property-truck-owner",
                    DataType = "string",
                    Redefines = new OntologyEntityPropertyReference
                    {
                        EntityQualifiedName = new OntologyQualifiedName("default", "Vehicle"),
                        PropertyQualifiedName = new OntologyQualifiedName("default", "Owner")
                    },
                    Description = "Truck operating team",
                    OverriddenMetadataFields = { "description" },
                    BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration { ValueColumn = Reference("Trucks", "Owner") }
                },
                new OntologyEntityProperty
                {
                    Name = "TemperatureHistory", LineageTag = "property-truck-temperature", DataType = "TimeSeries<double>",
                    BackingConfiguration = new OntologyTimeSeriesPropertyBackingConfiguration
                    {
                        ValueColumn = Reference("Telemetry", "Temperature"), OrderingColumn = Reference("Telemetry", "Ts")
                    }
                },
                new OntologyEntityProperty
                {
                    Name = "LocationHistory",
                    LineageTag = "property-truck-location",
                    DataType = "complex",
                    ComplexDataType = new OntologyTimeSeriesDataType
                    {
                        ElementType = new OntologyStructDataType
                        {
                            Fields =
                            {
                                new OntologyStructField { Name = "latitude", Type = new OntologyPrimitiveDataType { DataType = "double" } },
                                new OntologyStructField { Name = "raw", Type = new OntologyAnyDataType() }
                            }
                        }
                    },
                    BackingConfiguration = new OntologyTimeSeriesPropertyBackingConfiguration
                    {
                        OrderingColumn = Reference("Telemetry", "Ts"),
                        ValueBackingConfiguration = new OntologyStructPropertyBackingConfiguration
                        {
                            Fields =
                            {
                                new OntologyStructPropertyBackingField
                                {
                                    Name = "latitude",
                                    BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration { ValueColumn = Reference("Telemetry", "Lat") }
                                },
                                new OntologyStructPropertyBackingField
                                {
                                    Name = "raw",
                                    BackingConfiguration = new OntologyDefaultPropertyBackingConfiguration { ValueColumn = Reference("Telemetry", "Raw") }
                                }
                            }
                        }
                    }
                }
            },
            ResourceLinks =
            {
                new OntologyFabricItemResourceLink
                {
                    Description = "Fleet dashboard",
                    Annotations = { Annotation("category", "Operations") },
                    Synonyms = { "Dashboard" },
                    Item = new OntologyFabricItemDirectReference(
                        Guid.Parse("11111111-1111-1111-1111-111111111111"),
                        Guid.Parse("22222222-2222-2222-2222-222222222222"))
                },
                new OntologyFabricItemResourceLink
                {
                    Item = new OntologyFabricItemVariableReference { VariableReference = "$(/**/FleetVariables/Dashboard)" }
                }
            }
        });
        model.Entities.Add(new OntologyEntity { Name = "Depot", LineageTag = "entity-depot", BackingTable = "Depots" });
        model.EntityRelationships.Add(new OntologyEntityRelationship
        {
            QualifiedName = new OntologyQualifiedName("urn:fleet", "AssignedTo"),
            LineageTag = "relationship-assignment",
            Label = "assigned to",
            FromEntityQualifiedName = new OntologyQualifiedName("urn:fleet", "Truck"),
            ToEntityQualifiedName = new OntologyQualifiedName("default", "Depot"),
            BackingConfiguration = new OntologyTableBackingConfiguration
            {
                Table = "Assignments",
                FromRelationship = "TruckAssignment",
                ToRelationship = "DepotAssignment",
                Annotations = { Annotation("role", "Junction") }
            }
        });
        model.Rules.Add(new OntologyRule
        {
            QualifiedName = new OntologyQualifiedName("urn:fleet", "TemperatureRecorded"),
            LineageTag = "rule-temperature",
            Statement = "Every truck must record a temperature reading.",
            Description = "Telemetry completeness",
            ReferencedEntities =
            {
                new OntologyRuleEntityReference
                {
                    EntityQualifiedName = new OntologyQualifiedName("urn:fleet", "Truck"), PropertyScope = "specific",
                    PropertyQualifiedNames = { new OntologyQualifiedName("default", "TemperatureHistory") }
                }
            },
            ReferencedRelationshipQualifiedNames = { new OntologyQualifiedName("urn:fleet", "AssignedTo") },
            Annotations = { Annotation("policy", "Monitoring") },
            Synonyms = { "Temperature required" }
        });
        model.Metrics.Add(new OntologyEnrichmentMetric
        {
            BackingMeasure = new OntologyMeasureReference { Table = "Trucks", Measure = "Truck Count" },
            Synonyms = { "Fleet size" }
        });
        model.Metrics.Add(new OntologyExplicitMetric
        {
            QualifiedName = new OntologyQualifiedName("urn:fleet", "AverageTemperature"),
            LineageTag = "metric-temperature",
            Description = "Mean observed temperature",
            DataType = "double",
            Expression = new OntologyMetricExpression { Dialect = "KQL", Expression = "avg(Temperature)" },
            FormatString = "0.0",
            TargetScopes = { new OntologyMetricTargetScope { Table = "Telemetry" } },
            Annotations = { Annotation("unit", "Celsius") },
            Synonyms = { "Mean temperature" }
        });
        model.Metrics.Add(new OntologyExplicitMetric
        {
            Name = "EfficiencyTarget",
            DataType = "double",
            FormatStringDefinition = new OntologyFormatStringDefinition { Expression = "\"0.00\"" }
        });
        model.Annotations.Add(Annotation("purpose", "Contract coverage"));
        return model;
    }

    private static OntologyColumn Column(string name, string dataType) => new() { Name = name, DataType = dataType };

    private static OntologyColumnReference Reference(string table, string column) => new() { Table = table, Column = column };

    private static OntologyAnnotation Annotation(string name, string value) => new() { Name = name, Value = value };
}
