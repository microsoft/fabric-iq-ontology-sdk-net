# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET manages Ontology items and edits their TMSL++ models:

- `OntologyItem` is Fabric item metadata owned by this SDK.
- `OntologyModel` is the editable TMSL++ document.
- `OntologyModelSerializer` supports offline persistence and inspection when needed.

`OntologyClient` uses `Microsoft.Fabric.Api` for item lifecycle operations.
Model reads and updates use the public `/model` resource.

[Source code][source] | [Package][package] | [Microsoft Fabric documentation][fabric_docs]

> [!IMPORTANT]
> `Microsoft.Fabric.Ontology.Sdk` (`1.0.0-beta.x`) is currently in **Public Preview**.
> Minor breaking changes may occur before the `1.0.0` general availability (GA)
> release, and preview releases are provided without a service-level agreement.
> See [`SUPPORT.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/SUPPORT.md)
> for support scope.
>
> Ontology item lifecycle calls use the `v1` item routes through the generated
> Fabric SDK. Model calls use the Ontology `/model` resource.
> Model operations require a Gen2 ontology and an environment with the public
> model API and Expanded projection enabled. The SDK does not fall back to private
> routes or Minimized reads when these features are unavailable.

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
    new CreateOntologyOptions
    {
        Description = "Equipment and operating sites",
        SensitivityLabelSettings = new OntologySensitivityLabelSettings(
            Guid.Parse("<sensitivity-label-id>"))
        {
            ApplyStrategy = OntologySensitivityLabelApplyStrategy.ApplyOrFail
        }
    });

OntologyItem item = created.Value;

await foreach (OntologyItem ontology in client.ListOntologiesAsync(workspaceId))
{
    Console.WriteLine(ontology.DisplayName);
}

await client.DeleteOntologyAsync(workspaceId, item.Id);
```

`CreateOntology` creates a blank item. Write its model with
`ReplaceOntologyModel` as a separate operation. Lifecycle calls use the generated
Fabric SDK rather than handwritten HTTP requests.

## API overview

| Operation | Synchronous API | Asynchronous API |
| --- | --- | --- |
| List ontology items | `ListOntologies` | `ListOntologiesAsync` |
| Get ontology item metadata | `GetOntologyItem` | `GetOntologyItemAsync` |
| Create an ontology item | `CreateOntology` | `CreateOntologyAsync` |
| Delete an ontology item | `DeleteOntology` | `DeleteOntologyAsync` |
| Get an ontology model | `GetOntologyModel` | `GetOntologyModelAsync` |
| Replace an ontology model | `ReplaceOntologyModel` | `ReplaceOntologyModelAsync` |

## Read, edit, and replace a model

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

Response<OntologyModel> response =
    await client.GetOntologyModelAsync(workspaceId, ontologyId);

OntologyModel model = response.Value;
model.Entities.Single(entity => entity.Name == "Pump").Description = "Industrial pump";

Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel readback = update.Value;
```

The update replaces the whole document of an existing ontology. Create the item
with `CreateOntology` first. Fabric validates, completes, minimizes, and atomically
persists the submitted model. The SDK always requests `form=Expanded` on reads
and does not expose a form selector.

`Operation.Value` is the Expanded model from the exact version committed by the
write, ready for the next edit. An immediate `200` response contains that model,
including with `WaitUntil.Started`. For a `202` response, the SDK polls the operation
and retrieves its result from the terminal `Location`. It does not issue a
separate model GET that could observe another writer's changes.

If the write succeeds but its result cannot be read, the exception retains its
category and sets `Data["OntologyModelWriteCommitted"]` to `true`. This includes
invalid result JSON and cancellation during LRO result retrieval. Do not replay
the POST. Retain the operation and retry `UpdateStatus` to retrieve an LRO result.
If only the acceptance `Location` was retained, poll it to a terminal state and,
on success, retrieve the result from the terminal response's `Location`.

Replace is not idempotent and has no idempotency key or exactly-once recovery.
If an interrupted request's outcome cannot be recovered, a later GET shows only
current state. It cannot establish whether that request completed. Reconcile the
intended change against that state before any new Replace, retaining the returned
lineage tags. Do not replay the original request automatically.

Qualified names remain composite `name` values on the wire; the SDK exposes their
namespace and display name separately. GET and Replace responses also include
read-only `namespace` and `displayName` on entity types, entity relationships,
rules, and every metric kind. Fabric recomputes these fields from `name` and the
namespace declarations. Minimized responses also include these fields.
Fabric accepts but ignores them on write and does not store them. The SDK omits
these fields from replacement requests without mutating the caller's model.

## Compatibility behavior

The model is backed by the original JSON tree. Editing a known property changes its original JSON object, so unrelated unknown properties and unknown collection entries survive serialization. Service-defined string values remain open rather than closed C# enums.

Local preservation does not guarantee service round-trip preservation. Fabric
ignores properties outside the service contract on write and does not return
them. Unknown members on a `PropertyBackingConfiguration` or `ComplexDataType`
object, or a struct field in either, instead return `InvalidOntologyModel`.
The SDK leaves those validation rules to Fabric.

Compatibility levels are internal service metadata, not part of the public model
contract. The SDK does not expose or synthesize `compatibilityLevel`. General
parsing and serialization still preserve that property if it arrives as unknown
JSON, just like other unknown content. Fabric ignores it on input and does not
return it.

New models include an empty `model: {}` body. Deserialization preserves an
incoming document as-is, including a missing model body. `OntologyModel.Name`
is getter-only server metadata, populated from the item's display name on public
model responses. Set the item display name when creating the item, not by
authoring a root model `name`. Model updates do not rename the item.

The SDK does not depend on or package TOM, TMDL, Microsoft.AnalysisServices, or the
Analysis Services runtime. Fabric performs service-side validation, completion,
and persistence.
Known entity objects remain visible even when their names are absent or malformed.
Typed getters return nullable/default values instead of throwing on incomplete
service names. Unknown variants remain visible through explicit unknown wrappers.

`ReplaceOntologyModel` does not validate names or model semantics. Missing,
malformed, and duplicate entity names reach Fabric unchanged. Qualified names are
encoded in their composite wire `name`; `Namespace` and `DisplayName` are SDK
views over that value. The general serializer remains lossless.

The current contract does not expose ETags or `If-Match`. The SDK does not automatically retry a whole-document POST, but two independent readers can still overwrite each other's changes.

Azure.Core diagnostics do not log request or response bodies by default. If you set
`OntologyClientOptions.Diagnostics.IsLoggingContentEnabled` to `true`, model JSON can appear
in diagnostic logs. Enable content logging only when the log destination is approved for ontology data.

Item and model requests identify `Microsoft.Fabric.Ontology.Sdk` and its package
version (including prerelease labels) in `User-Agent`, alongside the standard
runtime and platform information. `OntologyClientOptions.Diagnostics.ApplicationId`
adds a caller-supplied prefix; setting `Diagnostics.IsTelemetryEnabled` to `false`
disables this header.

Service failures use `RequestFailedException`. The SDK recognizes Fabric's flat
`errorCode`/`message` envelope as well as standard Azure errors, preserving the
HTTP status, service code, request ID, and original response. Unknown or non-JSON
errors keep Azure.Core's fallback behavior.
Validation detail codes and rule identifiers in `moreDetails` are informational,
not stable discriminators. Classify validation failures by the top-level
`InvalidOntologyModel` code.

The serializer supports offline persistence and inspection, but it is not the
primary authoring workflow. Read models through `OntologyClient`, edit the object
model, and write them back through `ReplaceOntologyModel`. `DeepClone` copies the
complete document, including lineage tags and unknown content.

Use `OntologyQualifiedName` for concept names and typed references. A declared
namespace forms a `namespace#displayName` wire name. Default-namespace names are
bare. Names do not use percent encoding; `%23`, `%25`, and extra `#` characters
remain literal. When reading names in a model, the first `#` whose prefix matches
a declared namespace identifies the namespace. An unmatched name belongs to
`default`. Declare a non-default namespace in `model.Namespaces` before using it.

New `OntologyEntity` instances leave `LineageTag` unset so Fabric can complete
lineage and minimize entities derivable from their backing tables. The SDK
preserves explicitly supplied and server-returned entity tags; an explicit tag
is authored content and can prevent minimization. Fabric may still create a
backing table during completion. New `OntologyEntityProperty` instances continue
to mint one stable offline lineage tag. New relationships do not mint a tag.

Fabric assigns missing lineage tags for each request, not from the previously
stored model. Repeated replacements can therefore assign new tags, including to
objects added during completion. Derived tags follow their source. Reuse the
committed result and retain its lineage tags for subsequent edits. Metric
projection has additional lineage rules described below.

Collections adopt unowned objects and copy already owned ones. Reading an absent
collection does not create it; clearing an absent collection is a no-op. Clearing
an existing collection retains opaque entries. Text APIs also read TMSL string-line arrays and retain
that representation when edited. `ToJsonObject()` returns an independent inspection
snapshot. Neither snapshots nor the general serializer validate service requests.

`Namespace` and `DisplayName` are getter-only SDK views over the composite `name`
and the owning model's namespace declarations. Setting `QualifiedName` writes
`name` and clears stale name-projection fields. Property column bindings use
`backingConfiguration.type` and
`backingConfiguration.valueColumn`; relationship bindings use
`backingConfiguration.type` and `backingConfiguration.relationship`:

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
belongs to its supplied table by JSON-node identity, not by name. Fresh wrappers
over the same node work; same-name foreign columns do not. Collections
copy already owned objects, so use the destination collection's column when
referencing a copy. `OntologyEntityRelationship.Create` rejects only an
uninitialized relationship `OntologyQualifiedName`; the value type's own
constructor remains responsible for its component rules.

Relationship factories reject uninitialized pairs. Multi-column creation also
requires at least one pair and ordinally equal source and target table names
across all pairs. These checks do not validate graph membership, types,
cardinality, entity/table alignment, or service support. A supplied relationship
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

```

Use `RevertMetadataOverride("description")` on an entity or property to remove a
local value and its override marker. Inheritance resolution remains service-owned. Definition reads might not
materialize an effective inherited view.
The SDK does not copy inherited objects or cascade renames.
`OverrideDescription`, `OverrideAnnotations`, and `OverrideSynonyms` set a value
and its marker together. Empty input removes the local value but keeps the marker
to suppress inheritance without emitting an empty value.

## Bind values and attach resources

`OntologyTimeSeriesPropertyBackingConfiguration` exposes `OrderingColumn`, the
direct `ValueColumn`, and the recursive `ValueBackingConfiguration`.
`OntologyStructPropertyBackingConfiguration` binds named fields. Their logical
counterparts are `OntologyStructDataType` and `OntologyTimeSeriesDataType`, with
`OntologyPrimitiveDataType` and `OntologyAnyDataType` for nested values.
The definition service may reject recursive types or bindings. You can still use
these APIs for offline documents.

Tables expose data columns, measures, annotations, and typed M/entity partition
sources. `OntologyNamedExpression` supplies shared M expressions.
`OntologyMultiColumnRelationship` authors positional composite joins.

Omitted `isHidden` on tables, columns, and measures means `false`. Omitted column
`isKey` and `isUnique` also mean `false`. Omitted column `isNullable` and
relationship `isActive` mean `true`. An omitted column `dataType` stays unset and
is not returned. SDK nullable properties preserve omission rather than inserting
these service defaults.

Use `OntologyTableSourceBinding` for ordinary table-source authoring. Its
source-specific factories select the compatible partition mode, build canonical M,
and return the exact low-level partition, optional named expression, and optional
Fabric item resource link:

```csharp
OntologyTableSourceBinding binding =
    OntologyTableSourceBinding.CreateFabricWarehouseTable(
        partitionName: "Equipment",
        expressionName: "WarehouseSource",
        server: "server.datawarehouse.fabric.microsoft.com",
        databaseName: "Operations",
        schemaName: "dbo",
        tableName: "Equipment");

model.Expressions.Add(binding.NamedExpression!);
table.Partitions.Add(binding.Partition);
```

Inline sources do not return a named expression:

```csharp
OntologyTableSourceBinding telemetryBinding =
    OntologyTableSourceBinding.CreateEventhouseTable(
        partitionName: "Telemetry",
        clusterUri: "https://example.kusto.fabric.microsoft.com",
        databaseName: "Operations",
        tableOrFunctionName: "Telemetry");

table.Partitions.Add(telemetryBinding.Partition);
```

Factories cover Lakehouse tables, Fabric Warehouse tables, Eventhouse or Kusto
tables and queries, KQL database tables, generic SQL tables and queries, and
Semantic Model tables. Lakehouse and Fabric Warehouse bindings use `directLake`.
Generic SQL tables use inline table navigation with `directQuery`. Query-backed
sources, Eventhouse and KQL database tables, and Semantic Model bindings also use
`directQuery`. Pass an
`OntologyFabricItemReference` when the source should also return a separate
`OntologyFabricItemResourceLink`.

The mutable `OntologyPartition`, `OntologyNamedExpression`,
`OntologyFabricItemResourceLink`, and `OntologyMBindingExpressionBuilder` APIs
remain the low-level escape hatch for future service modes and wire shapes. The
builder does not generate arbitrary Power Query M or expose generic connector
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

Metrics bind to table measures by `Name`. An `OntologyEnrichmentMetric` attaches
synonyms to a same-name measure and exposes no definition fields. An
`OntologyExplicitMetric` has its own definition and cannot share a measure's name.
Fabric materializes visible table measures as `OntologyProjectedMetric` instances
on Expanded reads. Their definition fields mirror the source measure; edit
synonyms on the metric, but edit annotations and other definition metadata on the
measure and keep the projected entry consistent. Renames must update both names
in the same replacement document.

Explicit metric lineage tags are preserved. A projected metric uses the lineage
tag derived from its source measure. An enrichment's tag is not carried onto the
merged projected metric, so a distinct enrichment tag does not survive an
Expanded round trip even though its synonyms do. An arbitrary authored metric
is not guaranteed to return field-for-field in the Expanded result.

Typed properties follow the wire DTO names, with convenience typing for names,
references, and bindings. Entity display-name-property fields and table-measure
`formatStringDefinition` are not part of the supported DTO contract.
`OntologyExplicitMetric.FormatStringDefinition` remains supported. Projected
metrics omit `DataType` and `FormatStringDefinition` when the source measure has
neither field, as in the current public contract. Unknown JSON still
round-trips through the general serializer; preservation does not mean the service
accepts it.

Entity-property data types use the service's exact spellings, such as `dateTime`
and `double`. A time-series property uses `DataType = "complex"` with an
`OntologyTimeSeriesDataType` in `ComplexDataType`, not a `TimeSeries<T>` string.
The SDK keeps these strings open and leaves semantic validation to Fabric.

The production package explicitly references `Azure.Core` and `System.Text.Json`;
the latter's JSON types are part of the public API.

See the [samples on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/samples)
for model updates, expanded reads, and error handling.

## Contributing

See [`CONTRIBUTING.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CONTRIBUTING.md).

## Code of Conduct

This project has adopted the [Microsoft Open Source Code of Conduct](https://opensource.microsoft.com/codeofconduct/). For more information, see the [Code of Conduct FAQ](https://opensource.microsoft.com/codeofconduct/faq/), contact [opencode@microsoft.com](mailto:opencode@microsoft.com) with any additional questions or comments, or review [`CODE_OF_CONDUCT.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CODE_OF_CONDUCT.md).

## Security

Please do not report security vulnerabilities through public GitHub issues. Instead, review the reporting instructions and policies in [`SECURITY.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/SECURITY.md) and [https://aka.ms/SECURITY.md](https://aka.ms/SECURITY.md).

## Data Collection

The software may collect information about you and your use of the software and send it to Microsoft. Microsoft may use this information to provide services and improve our products and services. You may turn off the telemetry as described in the repository. There are also some features in the software that may enable you and Microsoft to collect data from users of your applications. If you use these features, you must comply with applicable law, including providing appropriate notices to users of your applications together with a copy of Microsoft's privacy statement. Our privacy statement is located at https://go.microsoft.com/fwlink/?LinkID=824704. You can learn more about data collection and use in the help documentation and our privacy statement. Your use of the software operates as your consent to these practices.

To turn off `User-Agent` telemetry on client requests, set `OntologyClientOptions.Diagnostics.IsTelemetryEnabled = false` when constructing `OntologyClient`. See [`PRIVACY.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/PRIVACY.md) for details.

## Trademarks

This project may contain trademarks or logos for projects, products, or services. Authorized use of Microsoft trademarks or logos is subject to and must follow [Microsoft's Trademark & Brand Guidelines](https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks/usage/general). Use of Microsoft trademarks or logos in modified versions of this project must not cause confusion or imply Microsoft sponsorship. Any use of third-party trademarks or logos are subject to those third-party's policies.

## License

This project is licensed under the MIT License. See [`LICENSE` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/LICENSE).

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[fabric_docs]: https://learn.microsoft.com/rest/api/fabric
