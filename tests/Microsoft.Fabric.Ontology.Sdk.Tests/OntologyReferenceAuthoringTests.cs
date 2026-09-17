// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk.Tests;

[TestFixture]
public class OntologyReferenceAuthoringTests
{
    [Test]
    public void Measure_Reference_Writes_Only_The_Exact_Table_And_Measure_Names()
    {
        var measure = new OntologyMeasure { Name = " Revenue#%23 " };
        var table = new OntologyTable { Name = " Sales%2f#raw ", Measures = { measure } };
        var reference = new OntologyMeasureReference(table, measure);

        AssertJson(reference, """{"table":" Sales%2f#raw ","measure":" Revenue#%23 "}""");
        var enrichment = new OntologyEnrichmentMetric
        {
            BackingMeasure = reference,
            Synonyms = { "Revenue" }
        };
        AssertJson(enrichment, """
            {"type":"enrichment","backingMeasure":{"table":" Sales%2f#raw ","measure":" Revenue#%23 "},"synonyms":["Revenue"]}
            """);
    }

    [Test]
    public void Measure_Reference_Requires_Measure_Ownership_And_Snapshots_Names()
    {
        var measure = new OntologyMeasure { Name = "Revenue" };
        var table = new OntologyTable { Name = "Sales", Measures = { measure } };
        var foreign = new OntologyMeasure { Name = "Revenue" };
        var reference = new OntologyMeasureReference(table, measure);

        AssertArgument(() => _ = new OntologyMeasureReference(table, foreign), "measure");
        table.Name = "Renamed table";
        measure.Name = "Renamed measure";
        table.Measures.Clear();

        Assert.That(reference.Table, Is.EqualTo("Sales"));
        Assert.That(reference.Measure, Is.EqualTo("Revenue"));
    }

    [Test]
    public void Column_Reference_Writes_Only_The_Exact_Table_And_Column_Names()
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn(" Orders#%23 ", "Id%2f#raw");
        var reference = new OntologyColumnReference(table, column);

        AssertJson(reference, """{"table":" Orders#%23 ","column":"Id%2f#raw"}""");
        var model = new OntologyModel
        {
            Entities = { new OntologyEntity { Properties = { new OntologyEntityProperty { BackingColumn = reference } } } }
        };
        JsonObject json = OntologyModelSerializer.SerializeToJsonObject(model);
        Assert.That(json["model"]!["entities"]![0]!["properties"]![0]!["backingConfiguration"]!.ToJsonString(),
            Is.EqualTo(Compact("""{"type":"default","valueColumn":{"table":" Orders#%23 ","column":"Id%2f#raw"}}""")));
    }

    [Test]
    public void Single_And_Multi_Relationships_Write_The_Existing_Wire_Shapes_In_Pair_Order()
    {
        OntologyRelationshipColumnPair first = Pair("Orders", "CustomerId", "Customers", "Id");
        OntologyRelationshipColumnPair second = Pair("Orders", "Region", "Customers", "RegionKey");
        var pairs = new[] { second, first };
        var model = new OntologyModel
        {
            Relationships =
            {
                OntologyTableRelationship.Create("OrderCustomer", first),
                OntologyMultiColumnRelationship.Create("Composite", pairs)
            }
        };
        pairs[0] = default;
        pairs[1] = Pair();

        const string expected = """
            {"compatibilityLevel":1000000,"model":{"relationships":[
              {"name":"OrderCustomer","fromTable":"Orders","fromColumn":"CustomerId","toTable":"Customers","toColumn":"Id"},
              {"type":"multiColumn","name":"Composite","fromTable":"Orders","toTable":"Customers","fromColumns":["Region","CustomerId"],"toColumns":["RegionKey","Id"]}
            ]}}
            """;
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(Compact(expected)));
        Assert.That(OntologyModelSerializer.Serialize(
            OntologyModelSerializer.Deserialize(expected)), Is.EqualTo(Compact(expected)));
    }

    [Test]
    public void One_Pair_Creates_A_Multi_Column_Relationship()
    {
        var relationship = OntologyMultiColumnRelationship.Create("One", Pair());

        Assert.That(relationship, Is.TypeOf<OntologyMultiColumnRelationship>());
        AssertJson(relationship, """
            {"type":"multiColumn","name":"One","fromTable":"From","toTable":"To","fromColumns":["Id"],"toColumns":["Key"]}
            """);
    }

    [Test]
    public void Backing_Constructors_And_Entity_Factory_Write_Exact_Wire_Names()
    {
        var fromRelationship = new OntologyTableRelationship { Name = "OrderCustomer" };
        var toRelationship = new OntologyTableRelationship { Name = "CustomerRegion" };
        var junction = new OntologyTable { Name = "Junction" };
        var relationshipBacking = new OntologyRelationshipBackingConfiguration(fromRelationship);
        var tableBacking = new OntologyTableBackingConfiguration(junction, fromRelationship, toRelationship);
        var fromEntity = new OntologyEntity { Name = "sales#Order%23Detail" };
        var toEntity = new OntologyEntity { Name = "raw%2f#Customer#unchanged" };
        fromEntity.Node["namespace"] = "stale";
        fromEntity.Node["displayName"] = "NotTheWireName";
        var name = new OntologyQualifiedName("sales#ops", "Placed%By");
        var model = new OntologyModel
        {
            EntityRelationships =
            {
                OntologyEntityRelationship.Create(name, fromEntity, toEntity, relationshipBacking),
                OntologyEntityRelationship.Create(name, fromEntity, toEntity, tableBacking)
            }
        };

        AssertJson(relationshipBacking, """{"type":"relationship","relationship":"OrderCustomer"}""");
        AssertJson(tableBacking, """
            {"type":"table","table":"Junction","fromRelationship":"OrderCustomer","toRelationship":"CustomerRegion"}
            """);
        Assert.That(OntologyModelSerializer.Serialize(model), Is.EqualTo(Compact("""
            {"compatibilityLevel":1000000,"model":{"entityRelationships":[
              {"name":"sales%23ops#Placed%25By","fromEntity":"sales#Order%23Detail","toEntity":"raw%2f#Customer#unchanged","backingConfiguration":{"type":"relationship","relationship":"OrderCustomer"}},
              {"name":"sales%23ops#Placed%25By","fromEntity":"sales#Order%23Detail","toEntity":"raw%2f#Customer#unchanged","backingConfiguration":{"type":"table","table":"Junction","fromRelationship":"OrderCustomer","toRelationship":"CustomerRegion"}}
            ]}}
            """)));
    }

    [Test]
    public void Pair_Is_Four_Readonly_Strings_With_Value_Equality()
    {
        OntologyRelationshipColumnPair pair = Pair();
        OntologyRelationshipColumnPair equal = Pair();
        FieldInfo[] fields = typeof(OntologyRelationshipColumnPair)
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Assert.That(fields, Has.Length.EqualTo(4));
        Assert.That(fields.All(field => field.IsInitOnly && field.FieldType == typeof(string)), Is.True);
        Assert.That(pair.IsEmpty, Is.False);
        Assert.That(pair.Equals(equal), Is.True);
        Assert.That(pair.Equals((object)equal), Is.True);
        Assert.That(pair == equal, Is.True);
        Assert.That(pair != equal, Is.False);
        Assert.That(pair.GetHashCode(), Is.EqualTo(equal.GetHashCode()));
        Assert.That(new HashSet<OntologyRelationshipColumnPair> { pair }.Contains(equal), Is.True);
        Assert.That(pair.Equals(null), Is.False);
        Assert.That(pair.Equals("From.Id -> To.Key"), Is.False);
    }

    [TestCase("from", "Id", "To", "Key")]
    [TestCase("From", "id", "To", "Key")]
    [TestCase("From", "Id", "to", "Key")]
    [TestCase("From", "Id", "To", "key")]
    [TestCase("From ", "Id", "To", "Key")]
    public void Pair_Equality_Is_Ordinal_For_Each_Name(string fromTable, string fromColumn, string toTable, string toColumn)
    {
        OntologyRelationshipColumnPair original = Pair();
        OntologyRelationshipColumnPair changed = Pair(fromTable, fromColumn, toTable, toColumn);

        Assert.That(original.Equals(changed), Is.False);
        Assert.That(original.Equals((object)changed), Is.False);
        Assert.That(original == changed, Is.False);
        Assert.That(original != changed, Is.True);
    }

    [Test]
    public void Default_Pair_Is_Empty_And_Distinct_From_Authored_Empty_Strings()
    {
        OntologyRelationshipColumnPair uninitialized = default;
        OntologyRelationshipColumnPair emptyNames = Pair("", "", "", "");

        Assert.That(uninitialized.IsEmpty, Is.True);
        Assert.That(new[] { uninitialized.FromTable, uninitialized.FromColumn, uninitialized.ToTable, uninitialized.ToColumn },
            Is.All.Empty);
        Assert.That(uninitialized.Equals(default(OntologyRelationshipColumnPair)), Is.True);
        Assert.That(uninitialized.GetHashCode(), Is.EqualTo(default(OntologyRelationshipColumnPair).GetHashCode()));
        Assert.That(emptyNames.IsEmpty, Is.False);
        Assert.That(uninitialized == emptyNames, Is.False);
        AssertArgument(() => OntologyTableRelationship.Create("R", uninitialized), "columnPair");
        var entity = new OntologyEntity { Name = "E" };
        AssertArgument(() => OntologyEntityRelationship.Create(
            default, entity, entity, new OntologyEntityRelationshipBackingConfiguration()), "name");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Multi_Rejects_An_Empty_Pair_At_Any_Position(int index)
    {
        var pairs = new[] { Pair(), Pair(), Pair() };
        pairs[index] = default;

        AssertArgument(() => OntologyMultiColumnRelationship.Create("R", pairs), "columnPairs");
    }

    [Test]
    public void Multi_Requires_At_Least_One_Pair()
    {
        AssertArgument(() => OntologyMultiColumnRelationship.Create("R"), "columnPairs");
        AssertArgument(() => OntologyMultiColumnRelationship.Create("R", Array.Empty<OntologyRelationshipColumnPair>()), "columnPairs");
    }

    [TestCase("from", "To")]
    [TestCase("From", "to")]
    [TestCase("From ", "To")]
    [TestCase("From", "To ")]
    [TestCase("From%23", "To")]
    [TestCase("From", "Other")]
    public void Multi_Requires_Ordinal_Table_Name_Agreement(string fromTable, string toTable)
    {
        AssertArgument(() => OntologyMultiColumnRelationship.Create(
            "R", Pair(), Pair(fromTable, "Second", toTable, "Second")), "columnPairs");
    }

    [Test]
    public void Multi_Does_Not_Normalize_Unicode_Table_Names()
    {
        AssertArgument(() => OntologyMultiColumnRelationship.Create(
            "R", Pair("\u00e9"), Pair("e\u0301")), "columnPairs");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Null_Arguments_Report_The_Public_Parameter_Name_Even_With_Unnamed_Inputs(bool unnamed)
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn();
        var reference = new OntologyColumnReference(table, column);
        OntologyRelationshipColumnPair pair = Pair();
        var relationship = new OntologyTableRelationship { Name = "R" };
        var entity = new OntologyEntity { Name = "E" };
        var backing = new OntologyEntityRelationshipBackingConfiguration();
        var name = new OntologyQualifiedName("default", "R");
        if (unnamed)
        {
            table.Name = null;
            column.Name = null;
            reference.Table = null;
            reference.Column = null;
            relationship.Name = null;
            entity.Name = null;
        }

        Assert.Multiple(() =>
        {
            AssertNull(() => _ = new OntologyColumnReference(null!, column), "table");
            AssertNull(() => _ = new OntologyColumnReference(table, null!), "column");
            AssertNull(() => _ = new OntologyMeasureReference(null!, new OntologyMeasure()), "table");
            AssertNull(() => _ = new OntologyMeasureReference(table, null!), "measure");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(null!, reference), "from");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(reference, null!), "to");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(null!, column, table, column), "fromTable");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(table, null!, table, column), "fromColumn");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(table, column, null!, column), "toTable");
            AssertNull(() => _ = new OntologyRelationshipColumnPair(table, column, table, null!), "toColumn");
            AssertNull(() => OntologyTableRelationship.Create(null!, pair), "name");
            AssertNull(() => OntologyMultiColumnRelationship.Create(null!, pair), "name");
            AssertNull(() => OntologyMultiColumnRelationship.Create("R", null!), "columnPairs");
            AssertNull(() => _ = new OntologyRelationshipBackingConfiguration((OntologyTableRelationship)null!), "relationship");
            AssertNull(() => _ = new OntologyTableBackingConfiguration(null!, relationship, relationship), "table");
            AssertNull(() => _ = new OntologyTableBackingConfiguration(table, null!, relationship), "fromRelationship");
            AssertNull(() => _ = new OntologyTableBackingConfiguration(table, relationship, null!), "toRelationship");
            AssertNull(() => OntologyEntityRelationship.Create(name, null!, entity, backing), "fromEntity");
            AssertNull(() => OntologyEntityRelationship.Create(name, entity, null!, backing), "toEntity");
            AssertNull(() => OntologyEntityRelationship.Create(name, entity, entity, null!), "backingConfiguration");
        });
    }

    [TestCase(null)]
    [TestCase("null")]
    [TestCase("42")]
    [TestCase("true")]
    [TestCase("{}")]
    [TestCase("[]")]
    [TestCase("[\"Name\"]")]
    public void Missing_Or_Non_String_Names_Are_Rejected_At_Every_Snapshot_Boundary(string? json)
    {
        (OntologyTable fromTable, OntologyColumn fromColumn) = TableAndColumn("From", "Id");
        (OntologyTable toTable, OntologyColumn toColumn) = TableAndColumn("To", "Key");
        var from = new OntologyColumnReference(fromTable, fromColumn);
        var to = new OntologyColumnReference(toTable, toColumn);
        var fromRelationship = new OntologyTableRelationship { Name = "FromR" };
        var toRelationship = new OntologyTableRelationship { Name = "ToR" };
        var fromEntity = new OntologyEntity { Name = "FromE" };
        var toEntity = new OntologyEntity { Name = "ToE" };
        fromEntity.Node["namespace"] = "default";
        fromEntity.Node["displayName"] = "ValidProjection";
        toEntity.Node["namespace"] = "default";
        toEntity.Node["displayName"] = "ValidProjection";
        var backing = new OntologyEntityRelationshipBackingConfiguration();
        var name = new OntologyQualifiedName("default", "R");
        TestDelegate objects = () => _ = new OntologyRelationshipColumnPair(fromTable, fromColumn, toTable, toColumn);
        TestDelegate references = () => _ = new OntologyRelationshipColumnPair(from, to);
        TestDelegate junction = () => _ = new OntologyTableBackingConfiguration(fromTable, fromRelationship, toRelationship);
        TestDelegate entities = () => OntologyEntityRelationship.Create(name, fromEntity, toEntity, backing);
        var cases = new (JsonNodeBackedModel Source, string Field, string Parameter, TestDelegate Create)[]
        {
            (fromTable, "name", "table", () => _ = new OntologyColumnReference(fromTable, fromColumn)),
            (fromColumn, "name", "column", () => _ = new OntologyColumnReference(fromTable, fromColumn)),
            (fromTable, "name", "fromTable", objects),
            (fromColumn, "name", "fromColumn", objects),
            (toTable, "name", "toTable", objects),
            (toColumn, "name", "toColumn", objects),
            (from, "table", "from", references),
            (from, "column", "from", references),
            (to, "table", "to", references),
            (to, "column", "to", references),
            (fromRelationship, "name", "relationship", () => _ = new OntologyRelationshipBackingConfiguration(fromRelationship)),
            (fromTable, "name", "table", junction),
            (fromRelationship, "name", "fromRelationship", junction),
            (toRelationship, "name", "toRelationship", junction),
            (fromEntity, "name", "fromEntity", entities),
            (toEntity, "name", "toEntity", entities)
        };

        foreach (var test in cases)
        {
            JsonNode? original = test.Source.Node[test.Field];
            if (json is null)
            {
                test.Source.Node.Remove(test.Field);
            }
            else
            {
                test.Source.Node[test.Field] = JsonNode.Parse(json);
            }
            string before = test.Source.ToJsonObject().ToJsonString();

            AssertArgument(test.Create, test.Parameter);
            Assert.That(test.Source.ToJsonObject().ToJsonString(), Is.EqualTo(before));
            test.Source.Node[test.Field] = original;
        }
    }

    [TestCase("")]
    [TestCase(" \t\r\n ")]
    [TestCase(" A#%2f#%23 ")]
    public void String_Names_Are_Accepted_Without_Parsing_Trimming_Or_Normalization(string name)
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn(name, name);
        var reference = new OntologyColumnReference(table, column);
        var objectPair = new OntologyRelationshipColumnPair(table, column, table, column);
        var referencePair = new OntologyRelationshipColumnPair(reference, reference);
        OntologyTableRelationship single = OntologyTableRelationship.Create(name, objectPair);
        OntologyMultiColumnRelationship multi = OntologyMultiColumnRelationship.Create(name, referencePair);
        var backing = new OntologyRelationshipBackingConfiguration(single);
        var junction = new OntologyTableBackingConfiguration(table, single, multi);
        var entity = new OntologyEntity { Name = name };
        OntologyEntityRelationship entityRelationship = OntologyEntityRelationship.Create(
            new OntologyQualifiedName("default", "R"), entity, entity, backing);

        Assert.That(objectPair.IsEmpty, Is.False);
        Assert.That(referencePair, Is.EqualTo(objectPair));
        Assert.That(new[]
        {
            reference.Table, reference.Column, objectPair.FromTable, objectPair.FromColumn,
            objectPair.ToTable, objectPair.ToColumn, single.Name, single.FromTable,
            single.FromColumn, single.ToTable, single.ToColumn, multi.Name, multi.FromTable,
            multi.ToTable, multi.FromColumns[0], multi.ToColumns[0], backing.Relationship,
            junction.Table, junction.FromRelationship, junction.ToRelationship,
            entityRelationship.FromEntity, entityRelationship.ToEntity
        }, Is.All.EqualTo(name));
        Assert.That(entityRelationship.Name, Is.EqualTo("R"));
    }

    [Test]
    public void Entity_Relationship_Factory_Adds_No_Qualified_Name_Whitespace_Rule()
    {
        var entity = new OntologyEntity { Name = "Entity" };
        var name = new OntologyQualifiedName(" ", " \t ");

        OntologyEntityRelationship relationship = OntologyEntityRelationship.Create(
            name, entity, entity, new OntologyEntityRelationshipBackingConfiguration());

        Assert.That(relationship.QualifiedName, Is.EqualTo(name));
    }

    [Test]
    public void Column_Ownership_Uses_Json_Identity_And_Accepts_Reprojected_Wrappers()
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn();
        var model = new OntologyModel { Tables = { table } };
        OntologyTable reprojectedTable = model.Tables[0];
        OntologyColumn reprojectedColumn = reprojectedTable.Columns[0];

        Assert.That(reprojectedTable, Is.Not.SameAs(table));
        Assert.That(reprojectedColumn, Is.Not.SameAs(column));
        Assert.That(table.Columns.Contains(reprojectedColumn), Is.True);
        AssertJson(new OntologyColumnReference(reprojectedTable, column), """{"table":"Table","column":"Column"}""");
        AssertJson(new OntologyColumnReference(table, reprojectedColumn), """{"table":"Table","column":"Column"}""");
        Assert.That(new OntologyRelationshipColumnPair(table, reprojectedColumn, reprojectedTable, column),
            Is.EqualTo(Pair("Table", "Column", "Table", "Column")));
    }

    [Test]
    public void Same_Name_Foreign_Unowned_And_Copied_Columns_Do_Not_Satisfy_Ownership()
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn();
        (OntologyTable foreignTable, OntologyColumn foreignColumn) = TableAndColumn();
        table.Columns.Add(foreignColumn);
        foreignTable.Columns.Add(column);
        var unowned = new OntologyColumn { Name = column.Name };

        foreach (OntologyColumn other in new[] { foreignColumn, unowned, foreignTable.Columns[1] })
        {
            Assert.That(other.Name, Is.EqualTo(column.Name));
            Assert.That(table.Columns.Contains(other), Is.False);
            AssertArgument(() => _ = new OntologyColumnReference(table, other), "column");
            AssertArgument(() => _ = new OntologyRelationshipColumnPair(table, other, table, column), "fromColumn");
            AssertArgument(() => _ = new OntologyRelationshipColumnPair(table, column, table, other), "toColumn");
        }
        Assert.DoesNotThrow(() => new OntologyColumnReference(table, table.Columns[1]));
        Assert.DoesNotThrow(() => new OntologyColumnReference(foreignTable, foreignTable.Columns[1]));

        var copy = new OntologyModel { Tables = { table } }.DeepClone().Tables[0];
        AssertArgument(() => _ = new OntologyColumnReference(copy, column), "column");
        Assert.DoesNotThrow(() => new OntologyColumnReference(copy, copy.Columns[0]));
    }

    [Test]
    public void Column_Snapshots_Survive_Renames_Removals_Replacements_And_Moves()
    {
        (OntologyTable fromTable, OntologyColumn fromColumn) = TableAndColumn("From", "Id");
        (OntologyTable toTable, OntologyColumn toColumn) = TableAndColumn("To", "Key");
        var model = new OntologyModel { Tables = { fromTable, toTable } };
        var from = new OntologyColumnReference(fromTable, fromColumn);
        var to = new OntologyColumnReference(toTable, toColumn);
        var objectPair = new OntologyRelationshipColumnPair(fromTable, fromColumn, toTable, toColumn);
        var referencePair = new OntologyRelationshipColumnPair(from, to);
        OntologyTableRelationship single = OntologyTableRelationship.Create("Before", objectPair);
        OntologyMultiColumnRelationship multi = OntologyMultiColumnRelationship.Create("Before", referencePair);
        string singleJson = single.ToJsonObject().ToJsonString();
        string multiJson = multi.ToJsonObject().ToJsonString();

        fromTable.Name = "RenamedFrom";
        fromColumn.Name = "RenamedId";
        toTable.Name = "RenamedTo";
        toColumn.Name = "RenamedKey";
        Assert.That(fromTable.Columns.Remove(fromColumn), Is.True);
        toTable.Columns[0] = new OntologyColumn { Name = "Key" };
        Assert.That(model.Tables.Remove(fromTable), Is.True);
        model.Tables[0] = new OntologyTable { Name = "To" };
        var destination = new OntologyTable { Name = "MovedTo", Columns = { fromColumn, toColumn } };
        model.Tables.Add(destination);
        model.Tables.Add(new OntologyTable { Name = "From", Columns = { new OntologyColumn { Name = "Id" } } });

        AssertJson(from, """{"table":"From","column":"Id"}""");
        AssertJson(to, """{"table":"To","column":"Key"}""");
        from.Table = null;
        from.Column = "EditedReference";
        to.Table = "EditedReference";
        to.Column = null;

        Assert.That(objectPair, Is.EqualTo(Pair()));
        Assert.That(referencePair, Is.EqualTo(objectPair));
        Assert.That(single.ToJsonObject().ToJsonString(), Is.EqualTo(singleJson));
        Assert.That(multi.ToJsonObject().ToJsonString(), Is.EqualTo(multiJson));
        AssertJson(OntologyTableRelationship.Create("StillValid", objectPair), """
            {"name":"StillValid","fromTable":"From","fromColumn":"Id","toTable":"To","toColumn":"Key"}
            """);
        Assert.That(OntologyMultiColumnRelationship.Create("StillValid", referencePair).FromColumns.Single(), Is.EqualTo("Id"));
        AssertArgument(() => _ = new OntologyColumnReference(fromTable, fromColumn), "column");
        AssertArgument(() => _ = new OntologyColumnReference(toTable, toColumn), "column");
    }

    [Test]
    public void Backing_And_Entity_References_Survive_Renames_And_Removal_From_The_Model()
    {
        var table = new OntologyTable { Name = "Junction" };
        var from = new OntologyTableRelationship { Name = "FromR" };
        var to = new OntologyTableRelationship { Name = "ToR" };
        var fromEntity = new OntologyEntity { Name = "FromE" };
        var toEntity = new OntologyEntity { Name = "ToE" };
        var model = new OntologyModel { Tables = { table }, Relationships = { from, to }, Entities = { fromEntity, toEntity } };
        var backing = new OntologyRelationshipBackingConfiguration(from);
        var junction = new OntologyTableBackingConfiguration(table, from, to);
        OntologyEntityRelationship relationship = OntologyEntityRelationship.Create(
            new OntologyQualifiedName("default", "R"), fromEntity, toEntity, backing);
        OntologyEntityRelationship junctionRelationship = OntologyEntityRelationship.Create(
            new OntologyQualifiedName("default", "J"), fromEntity, toEntity, junction);
        string relationshipJson = relationship.ToJsonObject().ToJsonString();
        string junctionJson = junctionRelationship.ToJsonObject().ToJsonString();
        model.EntityRelationships.Add(relationship);
        model.EntityRelationships.Add(junctionRelationship);

        table.Name = "Changed";
        from.Name = null;
        to.Name = "Changed";
        fromEntity.Name = "Changed";
        toEntity.Name = null;
        model.Tables.Clear();
        model.Relationships.Clear();
        model.Entities.Clear();
        model.Relationships.Add(new OntologyTableRelationship { Name = "FromR", FromTable = "Unrelated" });
        model.Entities.Add(new OntologyEntity { Name = "FromE" });
        var moved = new OntologyModel { Tables = { table }, Relationships = { from, to }, Entities = { fromEntity, toEntity } };

        Assert.That(moved.Entities, Has.Count.EqualTo(2));
        Assert.That(relationship.ToJsonObject().ToJsonString(), Is.EqualTo(relationshipJson));
        Assert.That(junctionRelationship.ToJsonObject().ToJsonString(), Is.EqualTo(junctionJson));
        OntologyModel reparsed = OntologyModelSerializer.Deserialize(OntologyModelSerializer.Serialize(model));
        Assert.That(reparsed.EntityRelationships[0].ToJsonObject().ToJsonString(), Is.EqualTo(relationshipJson));
        Assert.That(reparsed.EntityRelationships[1].ToJsonObject().ToJsonString(), Is.EqualTo(junctionJson));
    }

    [Test]
    public void Factories_Do_Not_Validate_Graph_Membership_Types_Or_Alignment()
    {
        (OntologyTable table, OntologyColumn column) = TableAndColumn("SameTable", "SameColumn");
        (OntologyTable otherTable, OntologyColumn otherColumn) = TableAndColumn("SameTable", "SameColumn");
        column.DataType = "int64";
        otherColumn.DataType = "futureType";
        var pair = new OntologyRelationshipColumnPair(table, column, otherTable, otherColumn);
        var sameNode = new OntologyRelationshipColumnPair(table, column, table, column);
        OntologyMultiColumnRelationship multi = OntologyMultiColumnRelationship.Create("DuplicatePairs", pair, sameNode, pair);
        multi.FromCardinality = "futureCardinality";
        multi.CrossFilteringBehavior = "futureDirection";
        var junction = new OntologyTableBackingConfiguration(new OntologyTable { Name = "Unrelated" }, multi, multi);
        var entity = new OntologyEntity { Name = "Self", BackingTable = "AnotherTable" };
        OntologyEntityRelationship relationship = OntologyEntityRelationship.Create(
            new OntologyQualifiedName("default", "R"), entity, entity, junction);

        Assert.That(multi.FromColumns, Has.Count.EqualTo(3));
        Assert.That(multi.FromColumns, Is.All.EqualTo("SameColumn"));
        Assert.That(multi.ToColumns, Is.EqualTo(multi.FromColumns));
        Assert.That(relationship.FromEntity, Is.EqualTo(relationship.ToEntity));
        Assert.That(relationship.BackingConfiguration!.ToJsonObject()["table"]!.GetValue<string>(), Is.EqualTo("Unrelated"));
    }

    [TestCase("\"futureVariant\"")]
    [TestCase("null")]
    [TestCase("42")]
    [TestCase("{}")]
    public void Existing_Base_Relationship_And_Backing_Variants_Are_Not_Reinterpreted(string discriminator)
    {
        var source = new OntologyTableRelationship { Name = "FutureRelationship" };
        source.Node["type"] = JsonNode.Parse(discriminator);
        source.Node["fromColumns"] = JsonNode.Parse("""[null,42,{"opaque":true}]""");
        string sourceJson = source.ToJsonObject().ToJsonString();
        var table = new OntologyTable { Name = "T" };
        var singleBacking = new OntologyRelationshipBackingConfiguration(source);
        var tableBacking = new OntologyTableBackingConfiguration(table, source, source);
        Assert.That(source.ToJsonObject().ToJsonString(), Is.EqualTo(sourceJson));
        Assert.That(singleBacking.Relationship, Is.EqualTo("FutureRelationship"));
        Assert.That(tableBacking.FromRelationship, Is.EqualTo("FutureRelationship"));
        Assert.That(tableBacking.ToRelationship, Is.EqualTo("FutureRelationship"));

        var backing = new OntologyEntityRelationshipBackingConfiguration();
        backing.Node["type"] = JsonNode.Parse(discriminator);
        backing.Node["backingType"] = "futureLegacyType";
        backing.Node["backingSource"] = JsonNode.Parse("""{"not":"a name"}""");
        backing.Node["unknown"] = JsonNode.Parse("""[null,1.00,{"keep":true}]""");
        string backingJson = backing.ToJsonObject().ToJsonString();
        var entity = new OntologyEntity { Name = "E" };
        var name = new OntologyQualifiedName("default", "R");
        OntologyEntityRelationship adopted = OntologyEntityRelationship.Create(name, entity, entity, backing);
        OntologyEntityRelationship copied = OntologyEntityRelationship.Create(name, entity, entity, backing);
        OntologyEntityRelationship reprojected = OntologyEntityRelationship.Create(name, entity, entity, adopted.BackingConfiguration!);

        foreach (OntologyEntityRelationship relationship in new[] { adopted, copied, reprojected })
        {
            Assert.That(relationship.ToJsonObject()["backingConfiguration"]!.ToJsonString(), Is.EqualTo(backingJson));
            Assert.That(relationship.BackingConfiguration, Is.TypeOf<OntologyUnknownEntityRelationshipBackingConfiguration>());
        }
        Assert.That(backing.ToJsonObject().ToJsonString(), Is.EqualTo(backingJson));
        Assert.That(adopted.BackingConfiguration!.Node, Is.SameAs(backing.Node));
        Assert.That(copied.BackingConfiguration!.Node, Is.Not.SameAs(backing.Node));
        Assert.That(reprojected.BackingConfiguration!.Node, Is.Not.SameAs(backing.Node));
        var projectedSource = new OntologyModel { Relationships = { source } }.Relationships[0];
        Assert.That(projectedSource, Is.TypeOf<OntologyUnknownTableRelationship>());
        Assert.That(new OntologyRelationshipBackingConfiguration(projectedSource).Relationship, Is.EqualTo(source.Name));
    }

    [Test]
    public void Direct_Authoring_And_Factory_Results_Remain_Permissive()
    {
        AssertJson(new OntologyColumnReference(), "{}");
        AssertJson(new OntologyTableRelationship(), "{}");
        AssertJson(new OntologyMultiColumnRelationship(), """{"type":"multiColumn"}""");
        AssertJson(new OntologyEntityRelationship(), "{}");
        AssertJson(new OntologyEntityRelationshipBackingConfiguration(), "{}");
        AssertJson(new OntologyRelationshipBackingConfiguration(), """{"type":"relationship"}""");
        AssertJson(new OntologyTableBackingConfiguration(), """{"type":"table"}""");

        var reference = new OntologyColumnReference { Table = null, Column = "NotInAnyTable" };
        var direct = new OntologyTableRelationship { FromTable = "Missing", ToColumn = null };
        OntologyTableRelationship single = OntologyTableRelationship.Create("R", Pair());
        single.FromTable = null;
        single.ToColumn = "Unrelated";
        OntologyMultiColumnRelationship multi = OntologyMultiColumnRelationship.Create("M", Pair());
        multi.FromColumns.Clear();
        multi.ToColumns.Add("Unmatched");
        var model = new OntologyModel
        {
            Relationships = { direct, single, multi, new OntologyMultiColumnRelationship() },
            EntityRelationships =
            {
                new OntologyEntityRelationship
                {
                    FromEntity = "Missing",
                    BackingConfiguration = new OntologyEntityRelationshipBackingConfiguration { Type = "future", Relationship = null }
                }
            },
            Entities =
            {
                new OntologyEntity
                {
                    Properties = { new OntologyEntityProperty { BackingColumn = reference } }
                }
            }
        };
        model.EntityRelationships[0].Node["name"] = 42;

        AssertJson(reference, """{"table":null,"column":"NotInAnyTable"}""");
        AssertJson(direct, """{"fromTable":"Missing","toColumn":null}""");
        Assert.That(multi.FromColumns, Is.Empty);
        Assert.That(multi.ToColumns, Has.Count.EqualTo(2));
        string serialized = OntologyModelSerializer.Serialize(model);
        Assert.That(OntologyModelSerializer.Serialize(OntologyModelSerializer.Deserialize(serialized)), Is.EqualTo(serialized));
    }

    private static (OntologyTable Table, OntologyColumn Column) TableAndColumn(string tableName = "Table", string columnName = "Column")
    {
        var column = new OntologyColumn { Name = columnName };
        var table = new OntologyTable { Name = tableName, Columns = { column } };
        return (table, column);
    }

    private static OntologyRelationshipColumnPair Pair(
        string fromTable = "From", string fromColumn = "Id", string toTable = "To", string toColumn = "Key") =>
        new(new OntologyColumnReference { Table = fromTable, Column = fromColumn },
            new OntologyColumnReference { Table = toTable, Column = toColumn });

    private static string Compact(string json) => JsonNode.Parse(json)!.ToJsonString();

    private static void AssertJson(JsonNodeBackedModel model, string expected) =>
        Assert.That(model.ToJsonObject().ToJsonString(), Is.EqualTo(Compact(expected)));

    private static void AssertArgument(TestDelegate action, string parameter) =>
        Assert.That(Assert.Throws<ArgumentException>(action)!.ParamName, Is.EqualTo(parameter));

    private static void AssertNull(TestDelegate action, string parameter) =>
        Assert.That(Assert.Throws<ArgumentNullException>(action)!.ParamName, Is.EqualTo(parameter));
}
