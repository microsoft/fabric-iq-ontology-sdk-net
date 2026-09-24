// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>An immutable snapshot of the four exact names in a relationship column pair.</summary>
/// <remarks>
/// This value is an authoring input, not a serialized model. Later renames, removals, replacements,
/// or moves of the source objects do not change it. Empty and whitespace names are retained.
/// </remarks>
public readonly struct OntologyRelationshipColumnPair : IEquatable<OntologyRelationshipColumnPair>
{
    private readonly string? _fromTable;
    private readonly string? _fromColumn;
    private readonly string? _toTable;
    private readonly string? _toColumn;

    /// <summary>Snapshots the exact table and column names from two references.</summary>
    /// <param name="from">The source column reference.</param>
    /// <param name="to">The target column reference.</param>
    /// <exception cref="ArgumentNullException">A reference is null.</exception>
    /// <exception cref="ArgumentException">A reference's table or column name is not a JSON string.</exception>
    public OntologyRelationshipColumnPair(OntologyColumnReference from, OntologyColumnReference to)
    {
        if (from is null)
        {
            throw new ArgumentNullException(nameof(from));
        }
        if (to is null)
        {
            throw new ArgumentNullException(nameof(to));
        }

        _fromTable = OntologyReferenceAuthoring.ReadName(from, JsonPropertyNames.Table, nameof(from));
        _fromColumn = OntologyReferenceAuthoring.ReadName(from, JsonPropertyNames.Column, nameof(from));
        _toTable = OntologyReferenceAuthoring.ReadName(to, JsonPropertyNames.Table, nameof(to));
        _toColumn = OntologyReferenceAuthoring.ReadName(to, JsonPropertyNames.Column, nameof(to));
    }

    /// <summary>Snapshots two tables and columns after checking column ownership by JSON-node identity.</summary>
    /// <param name="fromTable">The source table.</param>
    /// <param name="fromColumn">A column belonging to the source table.</param>
    /// <param name="toTable">The target table.</param>
    /// <param name="toColumn">A column belonging to the target table.</param>
    /// <exception cref="ArgumentNullException">A table or column is null.</exception>
    /// <exception cref="ArgumentException">A name is not a JSON string, or a column does not belong to its table.</exception>
    public OntologyRelationshipColumnPair(
        OntologyTable fromTable,
        OntologyColumn fromColumn,
        OntologyTable toTable,
        OntologyColumn toColumn)
    {
        if (fromTable is null)
        {
            throw new ArgumentNullException(nameof(fromTable));
        }
        if (fromColumn is null)
        {
            throw new ArgumentNullException(nameof(fromColumn));
        }
        if (toTable is null)
        {
            throw new ArgumentNullException(nameof(toTable));
        }
        if (toColumn is null)
        {
            throw new ArgumentNullException(nameof(toColumn));
        }

        _fromTable = OntologyReferenceAuthoring.ReadName(fromTable, JsonPropertyNames.Name, nameof(fromTable));
        _fromColumn = OntologyReferenceAuthoring.ReadColumnName(fromTable, fromColumn, nameof(fromColumn));
        _toTable = OntologyReferenceAuthoring.ReadName(toTable, JsonPropertyNames.Name, nameof(toTable));
        _toColumn = OntologyReferenceAuthoring.ReadColumnName(toTable, toColumn, nameof(toColumn));
    }

    /// <summary>Gets the exact source table name, or an empty string for an uninitialized value.</summary>
    public string FromTable => _fromTable ?? string.Empty;

    /// <summary>Gets the exact source column name, or an empty string for an uninitialized value.</summary>
    public string FromColumn => _fromColumn ?? string.Empty;

    /// <summary>Gets the exact target table name, or an empty string for an uninitialized value.</summary>
    public string ToTable => _toTable ?? string.Empty;

    /// <summary>Gets the exact target column name, or an empty string for an uninitialized value.</summary>
    public string ToColumn => _toColumn ?? string.Empty;

    /// <summary>Gets whether any name is uninitialized. Authored empty strings do not make a pair empty.</summary>
    public bool IsEmpty => _fromTable is null || _fromColumn is null || _toTable is null || _toColumn is null;

    /// <inheritdoc />
    public bool Equals(OntologyRelationshipColumnPair other) =>
        string.Equals(_fromTable, other._fromTable, StringComparison.Ordinal)
        && string.Equals(_fromColumn, other._fromColumn, StringComparison.Ordinal)
        && string.Equals(_toTable, other._toTable, StringComparison.Ordinal)
        && string.Equals(_toColumn, other._toColumn, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is OntologyRelationshipColumnPair other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            int hash = _fromTable is null ? 0 : StringComparer.Ordinal.GetHashCode(_fromTable);
            hash = (hash * 397) ^ (_fromColumn is null ? 0 : StringComparer.Ordinal.GetHashCode(_fromColumn));
            hash = (hash * 397) ^ (_toTable is null ? 0 : StringComparer.Ordinal.GetHashCode(_toTable));
            return (hash * 397) ^ (_toColumn is null ? 0 : StringComparer.Ordinal.GetHashCode(_toColumn));
        }
    }

    /// <summary>Compares all four names ordinally, including their initialized state.</summary>
    /// <param name="left">The left pair.</param>
    /// <param name="right">The right pair.</param>
    /// <returns>Whether the pairs are equal.</returns>
    public static bool operator ==(OntologyRelationshipColumnPair left, OntologyRelationshipColumnPair right) =>
        left.Equals(right);

    /// <summary>Compares all four names ordinally, including their initialized state.</summary>
    /// <param name="left">The left pair.</param>
    /// <param name="right">The right pair.</param>
    /// <returns>Whether the pairs differ.</returns>
    public static bool operator !=(OntologyRelationshipColumnPair left, OntologyRelationshipColumnPair right) =>
        !left.Equals(right);
}

public partial class OntologyColumnReference
{
    /// <summary>Snapshots the current names of a table and one of its columns.</summary>
    /// <param name="table">The table containing the column.</param>
    /// <param name="column">The column, matched by JSON-node identity rather than its name.</param>
    /// <remarks>Later changes to the source objects do not update this reference.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> or <paramref name="column"/> is null.</exception>
    /// <exception cref="ArgumentException">A name is not a JSON string, or the column does not belong to the table.</exception>
    public OntologyColumnReference(OntologyTable table, OntologyColumn column)
    {
        if (table is null)
        {
            throw new ArgumentNullException(nameof(table));
        }
        if (column is null)
        {
            throw new ArgumentNullException(nameof(column));
        }

        Table = OntologyReferenceAuthoring.ReadName(table, JsonPropertyNames.Name, nameof(table));
        Column = OntologyReferenceAuthoring.ReadColumnName(table, column, nameof(column));
    }
}

public partial class OntologyMeasureReference
{
    /// <summary>Snapshots the current names of a table and one of its measures.</summary>
    /// <param name="table">The table containing the measure.</param>
    /// <param name="measure">The measure, matched by JSON-node identity rather than its name.</param>
    /// <remarks>Later changes to the source objects do not update this reference.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> or <paramref name="measure"/> is null.</exception>
    /// <exception cref="ArgumentException">A name is not a JSON string, or the measure does not belong to the table.</exception>
    public OntologyMeasureReference(OntologyTable table, OntologyMeasure measure)
    {
        if (table is null)
        {
            throw new ArgumentNullException(nameof(table));
        }
        if (measure is null)
        {
            throw new ArgumentNullException(nameof(measure));
        }

        Table = OntologyReferenceAuthoring.ReadName(table, JsonPropertyNames.Name, nameof(table));
        Measure = OntologyReferenceAuthoring.ReadMeasureName(table, measure, nameof(measure));
    }
}

public partial class OntologyTableRelationship
{
    /// <summary>Creates a single-column relationship from a name snapshot.</summary>
    /// <param name="name">The exact relationship name.</param>
    /// <param name="columnPair">An initialized pair of table and column names.</param>
    /// <returns>A new JSON-backed relationship with no graph validation or rename tracking.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="columnPair"/> is empty.</exception>
    public static OntologyTableRelationship Create(string name, OntologyRelationshipColumnPair columnPair)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (columnPair.IsEmpty)
        {
            throw new ArgumentException("The column pair must be initialized.", nameof(columnPair));
        }

        return new OntologyTableRelationship
        {
            Name = name,
            FromTable = columnPair.FromTable,
            FromColumn = columnPair.FromColumn,
            ToTable = columnPair.ToTable,
            ToColumn = columnPair.ToColumn
        };
    }
}

public sealed partial class OntologyMultiColumnRelationship
{
    /// <summary>Creates a positional multi-column relationship, preserving pair order.</summary>
    /// <param name="name">The exact relationship name.</param>
    /// <param name="columnPairs">
    /// At least one initialized pair. All pairs must share the same source table name and the same
    /// target table name, compared ordinally.
    /// </param>
    /// <returns>A new JSON-backed relationship with no graph validation or rename tracking.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="columnPairs"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// No pairs were supplied, a pair is empty, or the pairs do not share one source table name and
    /// one target table name.
    /// </exception>
    public static OntologyMultiColumnRelationship Create(string name, params OntologyRelationshipColumnPair[] columnPairs)
    {
        if (name is null)
        {
            throw new ArgumentNullException(nameof(name));
        }
        if (columnPairs is null)
        {
            throw new ArgumentNullException(nameof(columnPairs));
        }
        if (columnPairs.Length == 0)
        {
            throw new ArgumentException("At least one column pair is required.", nameof(columnPairs));
        }

        OntologyRelationshipColumnPair first = columnPairs[0];
        foreach (OntologyRelationshipColumnPair pair in columnPairs)
        {
            if (pair.IsEmpty)
            {
                throw new ArgumentException("Every column pair must be initialized.", nameof(columnPairs));
            }
            if (!string.Equals(first.FromTable, pair.FromTable, StringComparison.Ordinal)
                || !string.Equals(first.ToTable, pair.ToTable, StringComparison.Ordinal))
            {
                throw new ArgumentException("All pairs must have the same source and target table names.", nameof(columnPairs));
            }
        }

        var relationship = new OntologyMultiColumnRelationship
        {
            Name = name,
            FromTable = first.FromTable,
            ToTable = first.ToTable
        };
        foreach (OntologyRelationshipColumnPair pair in columnPairs)
        {
            relationship.FromColumns.Add(pair.FromColumn);
            relationship.ToColumns.Add(pair.ToColumn);
        }
        return relationship;
    }
}

public sealed partial class OntologyRelationshipBackingConfiguration
{
    /// <summary>Creates a backing configuration that snapshots a table relationship's exact name.</summary>
    /// <param name="relationship">The relationship to reference, without inspecting its kind or endpoints.</param>
    /// <exception cref="ArgumentNullException"><paramref name="relationship"/> is null.</exception>
    /// <exception cref="ArgumentException">The relationship name is not a JSON string.</exception>
    public OntologyRelationshipBackingConfiguration(OntologyTableRelationship relationship) : this()
    {
        if (relationship is null)
        {
            throw new ArgumentNullException(nameof(relationship));
        }

        Relationship = OntologyReferenceAuthoring.ReadName(relationship, JsonPropertyNames.Name, nameof(relationship));
    }
}

public sealed partial class OntologyTableBackingConfiguration
{
    /// <summary>Creates a backing configuration that snapshots a junction table and two relationship names.</summary>
    /// <param name="table">The junction table.</param>
    /// <param name="fromRelationship">The source relationship, without inspecting its kind or endpoints.</param>
    /// <param name="toRelationship">The target relationship, without inspecting its kind or endpoints.</param>
    /// <exception cref="ArgumentNullException">A table or relationship is null.</exception>
    /// <exception cref="ArgumentException">A name is not a JSON string.</exception>
    public OntologyTableBackingConfiguration(
        OntologyTable table,
        OntologyTableRelationship fromRelationship,
        OntologyTableRelationship toRelationship) : this()
    {
        if (table is null)
        {
            throw new ArgumentNullException(nameof(table));
        }
        if (fromRelationship is null)
        {
            throw new ArgumentNullException(nameof(fromRelationship));
        }
        if (toRelationship is null)
        {
            throw new ArgumentNullException(nameof(toRelationship));
        }

        Table = OntologyReferenceAuthoring.ReadName(table, JsonPropertyNames.Name, nameof(table));
        FromRelationship = OntologyReferenceAuthoring.ReadName(fromRelationship, JsonPropertyNames.Name, nameof(fromRelationship));
        ToRelationship = OntologyReferenceAuthoring.ReadName(toRelationship, JsonPropertyNames.Name, nameof(toRelationship));
    }
}

public partial class OntologyEntityRelationship
{
    /// <summary>Creates an entity relationship using the entities' exact current wire names.</summary>
    /// <param name="name">The new relationship's qualified name.</param>
    /// <param name="fromEntity">The source entity.</param>
    /// <param name="toEntity">The target entity.</param>
    /// <param name="backingConfiguration">The backing configuration, assigned without inspecting its variant.</param>
    /// <returns>
    /// A relationship with name snapshots. The backing configuration is adopted if unowned;
    /// otherwise, it is copied.
    /// </returns>
    /// <exception cref="ArgumentNullException">An entity or backing configuration is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> is uninitialized, or an entity name is not a JSON string.
    /// </exception>
    public static OntologyEntityRelationship Create(
        OntologyQualifiedName name,
        OntologyEntity fromEntity,
        OntologyEntity toEntity,
        OntologyEntityRelationshipBackingConfiguration backingConfiguration)
    {
        OntologyReferenceAuthoring.RequireQualifiedName(name, nameof(name));
        if (fromEntity is null)
        {
            throw new ArgumentNullException(nameof(fromEntity));
        }
        if (toEntity is null)
        {
            throw new ArgumentNullException(nameof(toEntity));
        }
        if (backingConfiguration is null)
        {
            throw new ArgumentNullException(nameof(backingConfiguration));
        }

        return new OntologyEntityRelationship
        {
            QualifiedName = name,
            FromEntity = OntologyReferenceAuthoring.ReadName(fromEntity, JsonPropertyNames.Name, nameof(fromEntity)),
            ToEntity = OntologyReferenceAuthoring.ReadName(toEntity, JsonPropertyNames.Name, nameof(toEntity)),
            BackingConfiguration = backingConfiguration
        };
    }
}

internal static class OntologyReferenceAuthoring
{
    internal static string ReadName(JsonNodeBackedModel source, string propertyName, string parameterName)
    {
        if (!JsonNodeBackedModel.IsString(source.Node[propertyName]))
        {
            throw new ArgumentException($"'{propertyName}' must be present as a JSON string.", parameterName);
        }
        return source.Node[propertyName]!.GetValue<string>();
    }

    internal static void RequireQualifiedName(OntologyQualifiedName name, string parameterName)
    {
        if (name.IsEmpty)
        {
            throw new ArgumentException("The qualified name must be initialized.", parameterName);
        }
    }

    internal static string ReadColumnName(OntologyTable table, OntologyColumn column, string parameterName)
    {
        if (!table.Columns.Contains(column))
        {
            throw new ArgumentException("The column must belong to the supplied table.", parameterName);
        }
        return ReadName(column, JsonPropertyNames.Name, parameterName);
    }

    internal static string ReadMeasureName(OntologyTable table, OntologyMeasure measure, string parameterName)
    {
        if (!table.Measures.Contains(measure))
        {
            throw new ArgumentException("The measure must belong to the supplied table.", parameterName);
        }
        return ReadName(measure, JsonPropertyNames.Name, parameterName);
    }
}
