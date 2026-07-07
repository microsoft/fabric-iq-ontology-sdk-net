// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tmsl;

/// <summary>
/// Maps between the ergonomic public <see cref="Ontology"/> model and the canonical TMSL++
/// <see cref="TmslDocument"/> that is serialized into the <c>model.bim</c> part.
/// </summary>
/// <remarks>
/// The mapper is fidelity-preserving: when converting an ergonomic model back to a document it
/// starts from the originally decoded raw document and mutates the ergonomic
/// fields on the existing TMSL objects (matched by name), so server-managed lineage tags and
/// not-yet-modeled members (measures, annotations, and other TMSL members) survive load/modify/save
/// round-trips.
/// </remarks>
internal static class OntologyTmslMapper
{
    public static Models.Ontology ToOntology(TmslDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var ontology = new Models.Ontology
        {
            Description = document.Description,
            CompatibilityLevel = document.CompatibilityLevel,
            RawDocument = document,
        };

        TmslModel? model = document.Model;
        if (model is null)
        {
            return ontology;
        }

        if (model.Tables is not null)
        {
            foreach (TmslTable table in model.Tables)
            {
                ontology.Tables.Add(ToOntologyTable(table));
            }
        }

        if (model.Relationships is not null)
        {
            foreach (TmslRelationship relationship in model.Relationships)
            {
                ontology.Relationships.Add(new OntologyRelationship
                {
                    Name = relationship.Name,
                    FromTable = relationship.FromTable,
                    FromColumn = relationship.FromColumn,
                    ToTable = relationship.ToTable,
                    ToColumn = relationship.ToColumn,
                });
            }
        }

        if (model.Entities is not null)
        {
            foreach (TmslEntity entity in model.Entities)
            {
                ontology.Entities.Add(ToOntologyEntity(entity));
            }
        }

        return ontology;
    }

    public static TmslDocument ToDocument(Models.Ontology ontology)
    {
        if (ontology is null)
        {
            throw new ArgumentNullException(nameof(ontology));
        }

        TmslDocument document = ontology.RawDocument ?? new TmslDocument();
        document.Model ??= new TmslModel();
        TmslModel model = document.Model;

        if (ontology.Description is not null)
        {
            document.Description = ontology.Description;
        }

        if (ontology.CompatibilityLevel is not null)
        {
            document.CompatibilityLevel = ontology.CompatibilityLevel;
        }

        model.Tables = MergeTables(ontology.Tables, model.Tables);
        model.Relationships = MergeRelationships(ontology.Relationships, model.Relationships);
        model.Entities = MergeEntities(ontology.Entities, model.Entities);

        return document;
    }

    private static OntologyTable ToOntologyTable(TmslTable table)
    {
        var result = new OntologyTable { Name = table.Name };

        if (table.Columns is not null)
        {
            foreach (TmslColumn column in table.Columns)
            {
                result.Columns.Add(new OntologyColumn { Name = column.Name, DataType = column.DataType });
            }
        }

        if (table.Partitions is not null)
        {
            foreach (TmslPartition partition in table.Partitions)
            {
                result.Partitions.Add(new OntologyPartition
                {
                    Name = partition.Name,
                    SourceType = partition.Source?.Type,
                    SourceExpression = partition.Source?.Expression,
                });
            }
        }

        return result;
    }

    private static OntologyEntity ToOntologyEntity(TmslEntity entity)
    {
        var result = new OntologyEntity
        {
            Name = entity.Name,
            BackingTable = entity.BackingTable,
            DisplayNameProperty = entity.DisplayNameProperty,
        };

        if (entity.KeyProperties is not null)
        {
            foreach (string key in entity.KeyProperties)
            {
                result.KeyProperties.Add(key);
            }
        }

        if (entity.Properties is not null)
        {
            foreach (TmslEntityProperty property in entity.Properties)
            {
                result.Properties.Add(new OntologyEntityProperty
                {
                    Name = property.Name,
                    DataType = property.DataType,
                    BackingColumn = property.BackingColumn is null
                        ? null
                        : new OntologyColumnReference
                        {
                            Table = property.BackingColumn.Table,
                            Column = property.BackingColumn.Column,
                        },
                });
            }
        }

        return result;
    }

    private static List<TmslTable> MergeTables(IList<OntologyTable> tables, IList<TmslTable>? raw)
    {
        Dictionary<string, TmslTable> rawByName = ByName(raw, t => t.Name);
        var result = new List<TmslTable>(tables.Count);

        foreach (OntologyTable table in tables)
        {
            TmslTable target = Lookup(rawByName, table.Name) ?? new TmslTable();
            target.Name = table.Name;
            target.Columns = MergeColumns(table.Columns, target.Columns);
            target.Partitions = MergePartitions(table.Partitions, target.Partitions);
            result.Add(target);
        }

        return result;
    }

    private static List<TmslColumn> MergeColumns(IList<OntologyColumn> columns, IList<TmslColumn>? raw)
    {
        Dictionary<string, TmslColumn> rawByName = ByName(raw, c => c.Name);
        var result = new List<TmslColumn>(columns.Count);

        foreach (OntologyColumn column in columns)
        {
            TmslColumn target = Lookup(rawByName, column.Name) ?? new TmslColumn();
            target.Name = column.Name;
            target.DataType = column.DataType;
            result.Add(target);
        }

        return result;
    }

    private static List<TmslPartition> MergePartitions(IList<OntologyPartition> partitions, IList<TmslPartition>? raw)
    {
        Dictionary<string, TmslPartition> rawByName = ByName(raw, p => p.Name);
        var result = new List<TmslPartition>(partitions.Count);

        foreach (OntologyPartition partition in partitions)
        {
            TmslPartition target = Lookup(rawByName, partition.Name) ?? new TmslPartition();
            target.Name = partition.Name;
            target.Source ??= new TmslPartitionSource();
            target.Source.Type = partition.SourceType;
            target.Source.Expression = partition.SourceExpression;
            result.Add(target);
        }

        return result;
    }

    private static List<TmslRelationship> MergeRelationships(IList<OntologyRelationship> relationships, IList<TmslRelationship>? raw)
    {
        Dictionary<string, TmslRelationship> rawByName = ByName(raw, r => r.Name);
        var result = new List<TmslRelationship>(relationships.Count);

        foreach (OntologyRelationship relationship in relationships)
        {
            TmslRelationship target = Lookup(rawByName, relationship.Name) ?? new TmslRelationship();
            target.Name = relationship.Name;
            target.FromTable = relationship.FromTable;
            target.FromColumn = relationship.FromColumn;
            target.ToTable = relationship.ToTable;
            target.ToColumn = relationship.ToColumn;
            result.Add(target);
        }

        return result;
    }

    private static List<TmslEntity> MergeEntities(IList<OntologyEntity> entities, IList<TmslEntity>? raw)
    {
        Dictionary<string, TmslEntity> rawByName = ByName(raw, e => e.Name);
        var result = new List<TmslEntity>(entities.Count);

        foreach (OntologyEntity entity in entities)
        {
            TmslEntity target = Lookup(rawByName, entity.Name) ?? new TmslEntity();
            target.Name = entity.Name;
            target.BackingTable = entity.BackingTable;
            target.DisplayNameProperty = entity.DisplayNameProperty;
            target.KeyProperties = entity.KeyProperties.Count == 0 ? target.KeyProperties : new List<string>(entity.KeyProperties);
            target.Properties = MergeProperties(entity.Properties, target.Properties);
            result.Add(target);
        }

        return result;
    }

    private static List<TmslEntityProperty> MergeProperties(IList<OntologyEntityProperty> properties, IList<TmslEntityProperty>? raw)
    {
        Dictionary<string, TmslEntityProperty> rawByName = ByName(raw, p => p.Name);
        var result = new List<TmslEntityProperty>(properties.Count);

        foreach (OntologyEntityProperty property in properties)
        {
            TmslEntityProperty target = Lookup(rawByName, property.Name) ?? new TmslEntityProperty();
            target.Name = property.Name;
            target.DataType = property.DataType;
            if (property.BackingColumn is null)
            {
                target.BackingColumn = null;
            }
            else
            {
                target.BackingColumn ??= new TmslColumnReference();
                target.BackingColumn.Table = property.BackingColumn.Table;
                target.BackingColumn.Column = property.BackingColumn.Column;
            }

            result.Add(target);
        }

        return result;
    }

    private static Dictionary<string, T> ByName<T>(IList<T>? source, Func<T, string?> nameSelector)
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        if (source is null)
        {
            return map;
        }

        foreach (T item in source)
        {
            string? name = nameSelector(item);
            if (!string.IsNullOrEmpty(name))
            {
                map[name!] = item;
            }
        }

        return map;
    }

    private static T? Lookup<T>(Dictionary<string, T> map, string? name)
        where T : class
    {
        if (!string.IsNullOrEmpty(name) && map.TryGetValue(name!, out T? value))
        {
            return value;
        }

        return null;
    }
}
