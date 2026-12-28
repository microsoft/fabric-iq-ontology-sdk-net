// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

public partial class OntologyEntity
{
    private static readonly HashSet<string> ScalarColumnTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "string", "int64", "double", "decimal", "dateTime", "boolean", "binary"
    };

    /// <summary>
    /// Binds this unbound entity to one source in its owning model. Creates a table named after
    /// the entity and a column for each declared scalar property, preserving names and types.
    /// </summary>
    /// <param name="source">The partition, optional shared expression and optional entity resource link.</param>
    /// <param name="columnMappings">
    /// Overrides from exact property names to physical source column names. Omitted entries use the property name.
    /// </param>
    /// <remarks>
    /// Add the entity to <see cref="OntologyModel.Entities"/> first. This edits the model in memory,
    /// without inspecting the source or publishing the model. Fabric validates and completes the model on write.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">A mapping names an unknown property or an invalid source column.</exception>
    /// <exception cref="InvalidOperationException">
    /// The entity is detached, inherited, already bound, has no properties or unsupported properties,
    /// or the model cannot accept the new binding.
    /// </exception>
    public void BindTo(OntologyTableSourceBinding source, Dictionary<string, string>? columnMappings = null)
    {
        if (source is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        if (Node.Parent?.Parent is not JsonObject body || body.Parent is not JsonObject root
            || root[JsonPropertyNames.Model] != body || body[JsonPropertyNames.Entities] != Node.Parent)
        {
            throw new InvalidOperationException("Add the entity to a model before binding it.");
        }

        var model = new OntologyModel(root);
        if (Name is not string tableName || string.IsNullOrWhiteSpace(tableName)
            || Node[JsonPropertyNames.BaseEntityType] is not null
            || Node[JsonPropertyNames.BackingTable] is not null
            || Node[JsonPropertyNames.AdditionalBackingTables] is not (null or JsonArray { Count: 0 }))
        {
            throw new InvalidOperationException("Binding requires a named, unbound entity without a base entity.");
        }
        if (model.Tables.Any(table => string.Equals(table.Name, tableName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A table named '{tableName}' already exists.");
        }

        // Check every destination before changing the document, including collections hidden by malformed JSON.
        if (body[JsonPropertyNames.Tables] is not (null or JsonArray)
            || (source.NamedExpression is not null && body[JsonPropertyNames.Expressions] is not (null or JsonArray))
            || (source.ResourceLink is not null && Node[JsonPropertyNames.ResourceLinks] is not (null or JsonArray)))
        {
            throw new InvalidOperationException("Binding requires array-valued tables, expressions and resource links.");
        }

        OntologyNamedExpression? expression = GetExpressionToAdd(model, source.NamedExpression);
        OntologyTable table = CreateBindingTable(tableName, columnMappings);
        table.Partitions.Add(source.Partition);
        model.Tables.Add(table);
        if (expression is not null)
        {
            model.Expressions.Add(expression);
        }
        if (source.ResourceLink is not null)
        {
            ResourceLinks.Add(source.ResourceLink);
        }
        BackingTable = tableName;
        foreach (OntologyEntityProperty property in Properties)
        {
            property.BackingColumn = new OntologyColumnReference { Table = tableName, Column = property.Name };
        }
    }

    private static OntologyNamedExpression? GetExpressionToAdd(OntologyModel model, OntologyNamedExpression? expression)
    {
        if (expression is null)
        {
            return null;
        }

        OntologyNamedExpression? existing = model.Expressions.SingleOrDefault(
            item => string.Equals(item.Name, expression.Name, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            return expression;
        }
        if (existing.Name != expression.Name || existing.Kind != expression.Kind
            || existing.Expression != expression.Expression)
        {
            throw new InvalidOperationException($"Expression '{expression.Name}' conflicts with an existing expression.");
        }
        return null;
    }

    private OntologyTable CreateBindingTable(string tableName, Dictionary<string, string>? columnMappings)
    {
        var table = new OntologyTable { Name = tableName };
        var columns = new Dictionary<string, OntologyColumn>(StringComparer.OrdinalIgnoreCase);
        foreach (OntologyEntityProperty property in Properties)
        {
            if (property.Name is not string name || string.IsNullOrWhiteSpace(name) || columns.ContainsKey(name)
                || property.DataType is not string type || !ScalarColumnTypes.Contains(type)
                || property.Node[JsonPropertyNames.ComplexDataType] is not null
                || property.Node[JsonPropertyNames.Redefines] is not null
                || property.Node[JsonPropertyNames.BackingConfiguration] is not null
                || property.Node[JsonPropertyNames.BackingColumn] is not null)
            {
                throw new InvalidOperationException($"Property '{property.Name}' must be a uniquely named, unbound scalar property.");
            }

            var column = new OntologyColumn { Name = name, DataType = type, SourceColumn = name };
            table.Columns.Add(column);
            columns.Add(name, column);
        }
        if (columns.Count == 0 || Node[JsonPropertyNames.Properties] is not JsonArray properties
            || properties.Count != columns.Count)
        {
            throw new InvalidOperationException("Binding requires a nonempty collection of scalar properties.");
        }

        if (columnMappings is not null)
        {
            foreach (KeyValuePair<string, string> mapping in columnMappings)
            {
                if (!columns.TryGetValue(mapping.Key, out OntologyColumn? column) || mapping.Key != column.Name)
                {
                    throw new ArgumentException($"Unknown property '{mapping.Key}'.", nameof(columnMappings));
                }
                column.SourceColumn = OntologyMBindingExpressionBuilder.ValidateRequiredString(mapping.Value, nameof(columnMappings));
            }
        }

        return table;
    }
}
