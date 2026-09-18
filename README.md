# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET manages Ontology items and edits their TMSL++ definitions:

- `OntologyItem` is Fabric item metadata owned by this SDK.
- `OntologyModel` is the editable TMSL++ document.
- `OntologyModelSerializer` reads and writes TMSL++ JSON without calling Fabric.

`OntologyClient` uses `Microsoft.Fabric.Api` for stable item lifecycle operations. Definition reads and updates use the preview HTTP transport described below.

[Source code][source] | [Package][package] | [Microsoft Fabric documentation][fabric_docs]

> [!IMPORTANT]
> The definition transport currently targets the workload's `__private/definition` preview route. Do not treat this package as a public definition API release until the matching Fabric Public API contract is approved.

The authoritative local backend checkout implements internal `/v4/.../definition`,
not that public adapter. See the [local controller-to-storage trace](docs/local-backend-contract.md)
for the route gap and actual REST capabilities. The SDK is not redirected to
internal V4 routes.

## Install

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
dotnet add package Azure.Identity
```

The SDK targets .NET Standard 2.0 and accepts any `Azure.Core.TokenCredential`.
The second package supplies `DefaultAzureCredential` for the example below.
Pass the Fabric API base endpoint without the API-version segment, for example
`https://api.fabric.microsoft.com`, not `https://api.fabric.microsoft.com/v1`.

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    credential);
```

## Manage ontology items

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");

Response<OntologyItem> created = await client.CreateOntologyAsync(
    workspaceId,
    "Equipment",
    new CreateOntologyOptions { Description = "Equipment and operating sites" });

OntologyItem item = created.Value;

await foreach (OntologyItem ontology in client.ListOntologiesAsync(workspaceId))
{
    Console.WriteLine(ontology.DisplayName);
}

await client.DeleteOntologyAsync(workspaceId, item.Id);
```

`CreateOntology` creates a blank item. Write its definition with
`UpdateOntologyModel` as a separate operation. Lifecycle calls use the stable
Fabric SDK routes under `/v1`. They do not use the private definition pipeline.

## Read, edit, and replace a definition

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

Response<OntologyModel> response =
    await client.GetOntologyModelAsync(workspaceId, ontologyId);

OntologyModel model = response.Value;
model.Entities.Single(entity => entity.Name == "Pump").Description = "Industrial pump";

Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel committed = update.Value;
```

The update replaces the whole document. Use the returned expanded model for the
next edit because Fabric may assign lineage tags, normalize values, and materialize
projected concepts. Every SDK read uses `?expand=true`. A successful update performs
an expanded readback before exposing `Operation.Value`; `202` operations still poll
through the service's standard operation and result URLs first.
The service must enable ontology auto-projection for the target workspace. The SDK
does not fall back to an unexpanded document if that capability is unavailable.

## Compatibility behavior

The model is backed by the original JSON tree. Editing a known property changes its original JSON object, so unrelated unknown properties and unknown collection entries survive serialization. Service-defined string values remain open rather than closed C# enums.

General parsing and serialization preserve incoming `compatibilityLevel` values,
including absent, older, malformed, or future values. New models use preview level
`1000000`. Adding entities, entity relationships, namespaces, reusable properties,
rules, metrics, or multi-column relationships upgrades the model to that level.
Compatibility is checked before an outgoing update, not while reading or saving
an offline document.

The SDK does not depend on or package TOM, TMDL, Microsoft.AnalysisServices, or the
Analysis Services runtime. Fabric owns backend authoring validation, references,
feature flights, projection, completion, minimization, and canonical persistence.
Known entity objects remain visible even when their names are absent or malformed.
Typed getters return nullable/default values instead of throwing on incomplete
service names. Unknown variants remain visible through explicit unknown wrappers.

`UpdateOntologyModel` prepares a separate request clone. It checks outgoing
compatibility, then removes server-derived
`namespace`/`displayName` projections on entities, entity relationships, rules, and
metrics. The caller's model is never changed by this preparation. Ordinary
serialization remains lossless and does not sanitize those fields. Missing, malformed,
and duplicate entity names pass through to Fabric, which owns semantic validation.

The current contract does not expose ETags or `If-Match`. The SDK does not automatically retry a whole-document POST, but two independent readers can still overwrite each other's changes.

Azure.Core diagnostics do not log request or response bodies by default. If you set
`OntologyClientOptions.Diagnostics.IsLoggingContentEnabled` to `true`, definition JSON can appear
in diagnostic logs. Enable content logging only when the log destination is approved for ontology data.

Service failures use `RequestFailedException`. The SDK recognizes Fabric's flat
`errorCode`/`message` envelope as well as standard Azure errors, preserving the
HTTP status, service code, request ID, and original response. Unknown or non-JSON
errors keep Azure.Core's fallback behavior.

## Offline serialization

```csharp
OntologyModel model = OntologyModelSerializer.Deserialize(json);
model.Tables.Single(table => table.Name == "Sales").Name = "Orders";
string updatedJson = OntologyModelSerializer.Serialize(model);
```

`Deserialize` also accepts a stream, UTF-8 `byte[]`, `JsonDocument`, `JsonElement`, or `JsonObject`. The serializer clones JSON inputs so later model edits do not change caller-owned JSON. `SerializeToUtf8Bytes` and `SerializeToJsonObject` return owned outputs.

Normal serialization preserves the source document's property and array order. `SerializeNormalized` is an explicit JSON normalization helper that sorts object properties ordinally while preserving arrays and values; it is not the service's canonical TMSL++ form. `OntologyModel.JsonStructurallyEquals` compares that normalized JSON and treats array order, number representation, explicit nulls, and unknown content as significant. True TMSL++ semantic equality remains blocked on approved schema and canonicalization rules. `DeepClone` copies the complete document, including lineage tags and unknown content.

Use `OntologyQualifiedName` for entity, entity-property, and entity-relationship names and typed references. It keeps namespace and display name separate while encoding only `#` and `%` in the wire `name`. New `OntologyEntity` and `OntologyEntityProperty` instances mint one stable offline lineage tag as required by the SDK model contract. Fabric still owns lineage completion, normalization, and canonical persistence. New relationships do not mint a tag.

Collections adopt unowned objects and copy already owned ones. Reading an absent
collection does not create it; clearing an absent collection is a no-op. Clearing
an existing collection retains opaque entries. Text APIs also read TMSL string-line arrays and retain
that representation when edited. `ToJsonObject()` returns an independent inspection
snapshot. Neither snapshots nor the general serializer validate the backend contract.

`Namespace` and `DisplayName` are server-derived projections. Setting `QualifiedName` writes only the composite `name` accepted by the service. Property column bindings use `backingConfiguration.type` and `backingConfiguration.valueColumn`; relationship bindings use `backingConfiguration.type` and `backingConfiguration.relationship`:

```csharp
var property = new OntologyEntityProperty
{
    QualifiedName = new OntologyQualifiedName("default", "Id"),
    DataType = "int64",
    BackingColumn = new OntologyColumnReference { Table = "Orders", Column = "Id" }
};

var relationship = new OntologyEntityRelationship
{
    QualifiedName = new OntologyQualifiedName("sales", "PlacedBy"),
    BackingConfiguration = new OntologyEntityRelationshipBackingConfiguration
    {
        Type = "relationship",
        Relationship = "OrderCustomer"
    }
};
```

Direct string authoring through parameterless constructors, setters, and
collections remains permissive. You can build incomplete or inconsistent
documents and leave semantic validation to Fabric.

## Author references from objects

Keep the table and column objects when constructing references:

```csharp
var customerId = new OntologyColumn { Name = "CustomerId", DataType = "int64" };
var id = new OntologyColumn { Name = "Id", DataType = "int64" };
var orders = new OntologyTable { Name = "Orders", Columns = { customerId } };
var customers = new OntologyTable { Name = "Customers", Columns = { id } };

var valueColumn = new OntologyColumnReference(orders, customerId);
var pair = new OntologyRelationshipColumnPair(orders, customerId, customers, id);
var join = OntologyTableRelationship.Create("OrderCustomer", pair);
var backing = new OntologyRelationshipBackingConfiguration(join);

var order = new OntologyEntity { Name = "Order", BackingTable = orders.Name };
var customer = new OntologyEntity { Name = "Customer", BackingTable = customers.Name };
var placedBy = OntologyEntityRelationship.Create(
    new OntologyQualifiedName("sales", "PlacedBy"), order, customer, backing);
```

For a multi-column join, pass pairs in join order. A single pair is also valid:

```csharp
var orderRegion = new OntologyColumn { Name = "Region" };
var customerRegion = new OntologyColumn { Name = "RegionKey" };
orders.Columns.Add(orderRegion);
customers.Columns.Add(customerRegion);

var regionPair = new OntologyRelationshipColumnPair(
    new OntologyColumnReference(orders, orderRegion),
    new OntologyColumnReference(customers, customerRegion));
var composite = OntologyMultiColumnRelationship.Create("OrderCustomerRegion", pair, regionPair);
```

For junction-table backing, use
`new OntologyTableBackingConfiguration(junctionTable, fromRelationship, toRelationship)`
to snapshot the table name and both relationship names.

These APIs require source names to be JSON strings. Empty and whitespace strings
are accepted unchanged. Object-based column constructors check that each column
belongs to its supplied table by JSON-node identity, not by name. Reprojected
wrappers over the same node work; same-name foreign columns do not. Collections
copy already owned objects, so use the destination collection's column when
referencing a copy. `OntologyEntityRelationship.Create` rejects only an
uninitialized relationship `OntologyQualifiedName`; the value type's own
constructor remains responsible for its component rules.

Relationship factories reject uninitialized pairs. Multi-column creation also
requires at least one pair and ordinally equal source and target table names
across all pairs. These checks do not validate graph membership, types,
cardinality, entity/table alignment, or backend support. A supplied relationship
or backing configuration keeps its variant; the APIs do not reinterpret it.
Backing configuration assignment retains the existing adopt-or-copy behavior.

> [!WARNING]
> References snapshot names at construction. The SDK does not update them or
> detect stale references after target changes. Rebuild or edit references
> explicitly when you change their targets.

`OntologyRelationshipColumnPair` is an immutable four-name authoring value.
The existing JSON-backed models remain the only serialized representation.

## Author namespaces, reuse, inheritance, and rules

These operations need no Fabric connection:

```csharp
var definition = new OntologyModel();
definition.Namespaces.Add(OntologyNamespace.CreateDefault());
definition.Namespaces.Add(new OntologyNamespace { Name = "urn:operations" });
definition.ReusableProperties.Add(new OntologyReusableProperty
{
    Name = "Owner",
    Description = "The team responsible for this asset"
});

definition.Entities.Add(new OntologyEntity
{
    Name = "Asset",
    Properties =
    {
        new OntologyEntityProperty
        {
            Name = "Owner",
            DataType = "string",
            ReusableProperty = "Owner"
        }
    }
});

var pump = new OntologyEntity
{
    QualifiedName = new OntologyQualifiedName("urn:operations", "Pump"),
    BaseEntityType = "Asset",
    Description = "An industrial pump",
    OverriddenMetadataFields = { "description" }
};
definition.Entities.Add(pump);
definition.Rules.Add(new OntologyRule
{
    Name = "OwnerRequired",
    Statement = "Every pump must have a responsible team.",
    ReferencedEntities =
    {
        new OntologyRuleEntityReference
        {
            EntityQualifiedName = pump.QualifiedName,
            PropertyScope = "specific",
            Properties = { "Owner" }
        }
    }
});

string json = OntologyModelSerializer.Serialize(definition);
```

Use `RevertMetadataOverride("description")` on an entity or property to remove a
local value and its override marker. Inheritance resolution remains service-owned;
this does not promise that the current REST read materializes an effective view.
The SDK does not copy inherited objects or cascade renames.
`OverrideDescription`, `OverrideAnnotations`, and `OverrideSynonyms` set a value
and its marker together. Passing an empty sequence to the latter two explicitly
overrides an inherited collection with `[]`.

## Bind values and attach resources

`OntologyTimeSeriesPropertyBackingConfiguration` exposes `OrderingColumn` and
the direct `ValueColumn` supported by current REST. Its recursive
`ValueBackingConfiguration` is a newer engine-only form.
`OntologyStructPropertyBackingConfiguration` binds named fields. Their logical
counterparts are `OntologyStructDataType` and `OntologyTimeSeriesDataType`, with
`OntologyPrimitiveDataType` and `OntologyAnyDataType` for nested values.
These recursive APIs support offline engine documents; the authoritative local
REST DTOs do not support `complexDataType`, `type: "struct"`, or recursive bindings.

Tables expose data columns, measures, annotations, and typed M/entity partition
sources. `OntologyNamedExpression` supplies shared M expressions.
`OntologyMultiColumnRelationship` authors positional composite joins.

`OntologyMBindingExpressionBuilder` creates single-line M forms for the common
backend-supported Ontology binding scenarios represented by its methods. Use a
named expression with an entity partition when several tables share a connection:

```csharp
model.Expressions.Add(new OntologyNamedExpression
{
    Name = "WarehouseSource",
    Kind = "m",
    Expression = OntologyMBindingExpressionBuilder.BuildSqlDatabase(
        "server.datawarehouse.fabric.microsoft.com",
        "Operations")
});

table.Partitions.Add(new OntologyPartition
{
    Name = "Equipment",
    Mode = "directLake",
    Source = new OntologyEntityPartitionSource
    {
        ExpressionSource = "WarehouseSource",
        SchemaName = "dbo",
        EntityName = "Equipment"
    }
});
```

Use an inline M partition when the partition owns the complete source expression:

```csharp
table.Partitions.Add(new OntologyPartition
{
    Name = "Telemetry",
    Mode = "directQuery",
    Source = new OntologyMPartitionSource
    {
        Expression = OntologyMBindingExpressionBuilder.BuildKustoContentsEntity(
            "https://example.kusto.fabric.microsoft.com",
            "Operations",
            "Telemetry")
    }
});
```

The builder does not generate arbitrary Power Query M or expose generic connector
options. It validates required values and encodes M string literals without raw
non-graphic characters. Fabric still validates endpoint policy and external identities.

Resource links have a nested, typed item reference:

```csharp
pump.ResourceLinks.Add(new OntologyFabricItemResourceLink
{
    Description = "Operations dashboard",
    Item = new OntologyFabricItemVariableReference
    {
        VariableReference = "$(/**/OperationsVariables/Dashboard)"
    }
});
```

For direct references, use `OntologyFabricItemDirectReference` with workspace and
item GUIDs. No Fabric API package is required to construct a link.

Metrics use `OntologyExplicitMetric` and `OntologyEnrichmentMetric`. For the
current definition API, an enrichment has `BackingMeasure = new
OntologyMeasureReference(table, measure)` and no name.
The current metamodel specification uses `OntologyMeasureReference.Name` plus
an optional metric `BackingTable`; the SDK types both shapes without converting
between them.
Fabric materializes visible table measures as projected metrics on every SDK read.
Projected annotations and synonyms are authored enrichment. Fabric derives and
validates the other projected fields.
The engine and backend currently
disagree about metric identity and explicit DAX; see the
[documented contract conflicts](docs/schema-coverage.md#source-conflicts-requiring-schema-owner-reconciliation).

The [complete authoring example](tests/Microsoft.Fabric.Ontology.Sdk.Tests/CompleteOntologyFactory.cs)
has separate ungated-REST and engine-superset profiles, both using public APIs
without accessing `JsonObject`. Tests check the REST DTO-member inventory and
compare the engine profile with a complete contract fixture. The ungated REST
profile excludes inheritance, custom rule namespaces, reusable-property
annotations/synonyms, recursive types, and dynamic format definitions on table
measures.

The production package explicitly references `Azure.Core` and `System.Text.Json`;
the latter's JSON types are part of the public API.

See [samples](samples/README.md) for model updates, expanded reads, and error handling.
See [TMSL++ schema coverage](docs/schema-coverage.md) and its checked JSON inventory
for every typed member, lossless behavior, evidence-backed exclusions, and
unresolved schema-owner decisions.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

This project is licensed under the MIT License.

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[fabric_docs]: https://learn.microsoft.com/rest/api/fabric
