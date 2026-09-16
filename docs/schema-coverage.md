# TMSL++ schema coverage

The SDK exposes Ontology-relevant TMSL++ through JSON-backed C# objects. The
current REST subset and newer engine-only concepts are distinct. It does not
expose the entire Analysis Services model.
Typed wrappers edit their original owned nodes; the serializer does not rebuild
the document from a DTO.

The authoritative implementation evidence is the clean local
`Q:\Repos\workload-digitaloperations` checkout at
`9ddf48ffa998f5916cf74bde952583e8e69370e9`. See
[the controller-to-storage trace and reconciled decisions](local-backend-contract.md).
Do not interpret the presence of an SDK API as proof that the current REST
backend accepts a newer engine concept.

## Checked contract inventory

[`schema-coverage.json`](schema-coverage.json) is the property-level inventory,
reviewed on September 15, 2026. It records the source revisions, wire locations,
public members, known discriminators, read-only fields, exclusions, and source
conflicts. Every inventoried property has a classification. An authorable
Ontology concept is not classified as "unsupported but preserved."
`localRestDtoCoverage` separately maps every modeled whole-definition DTO member;
`localRestDifferences` records unsupported or conflicting REST behavior.

The inventory is a reviewed extraction of the contracts below, not a claim that
the complete TMSL schema is an Ontology schema. The existing NUnit suite checks:

- that each mapped public type and member exists and is typed;
- that each editable member writes its exact wire key;
- that edits preserve adjacent unknown properties, nulls, and serialization order;
- that known variants have authoring constructors and unknown variants remain visible;
- that a complete definition can be authored without accessing `JsonObject`.

The tests are offline. They check the pinned inventory, not an unreviewed upstream
branch. A schema refresh must update the source revision, inventory, and fixtures
together. Merely adding a public property does not establish contract coverage.

## Typed authoring coverage

The JSON inventory has the individual fields. This table groups them for readers.

| Concept | Public editing path | Contract notes |
|---|---|---|
| Document and model body | `OntologyModel`, including `Annotations` | Description and compatibility level; the root collections below |
| Namespace declarations | `Namespaces`, `OntologyNamespace` | Name, lineage, description, annotations; `CreateDefault()` authors the reserved declaration |
| Reusable properties | `ReusableProperties`, `OntologyReusableProperty` | Current REST accepts name, description and lineage only; annotations/synonyms are newer-engine APIs |
| Entity inheritance | `OntologyEntity.BaseEntityType`, `BaseEntityTypeQualifiedName`, `OverriddenMetadataFields` | Stores the immediate base and local override markers; no client composition |
| Entity properties | `OntologyEntityProperty` | Current REST supports primitive/Any/TimeSeries strings, lineage, metadata, reuse and `Redefines`; recursive logical types are engine-only |
| Ancestor-property references | `OntologyEntityPropertyReference` | `{ entity, property }`, with qualified-name views |
| Default property bindings | `OntologyDefaultPropertyBackingConfiguration` | `type: "default"`, `valueColumn` |
| Time-series bindings | `OntologyTimeSeriesPropertyBackingConfiguration` | Current REST requires `valueColumn` and `orderingColumn`; recursive `valueBackingConfiguration` is engine-only |
| Struct bindings | `OntologyStructPropertyBackingConfiguration`, `OntologyStructPropertyBackingField` | Engine-only ordered `fields[]`, each with a name and recursive binding |
| Recursive logical types | `OntologyPrimitiveDataType`, `OntologyAnyDataType`, `OntologyStructDataType`, `OntologyTimeSeriesDataType`, `OntologyStructField` | Newer engine contract only; local REST has no `complexDataType` and rejects the `complex` token |
| Keys and additional backing tables | `KeyProperties`, `KeyPropertyQualifiedNames`, `AdditionalBackingTables` | Additional bindings include table, physical relationship, and annotations |
| Entity relationships | `OntologyEntityRelationship` | Names, label, endpoints, lineage, metadata |
| Relationship-backed and junction-table bindings | `OntologyRelationshipBackingConfiguration`, `OntologyTableBackingConfiguration` | Current wire fields are `relationship` or `table`, not the draft's generic `source` |
| Business rules | `Rules`, `OntologyRule`, `OntologyRuleEntityReference` | Statement, metadata, entity/property scopes, relationship references |
| Explicit and abstract metrics | `OntologyExplicitMetric`, `OntologyMetricExpression`, `OntologyMetricTargetScope` | Expression is optional; dialect stays an open string |
| Metric enrichment | `OntologyEnrichmentMetric`, `OntologyMeasureReference` | Current definition API uses `backingMeasure: { table, measure }`; see the identity conflict below |
| Projected metrics | `OntologyProjectedMetric` | Current REST permits writes and synonym edits; source-backed fields must match the table measure |
| Resource links | `OntologyFabricItemResourceLink` | Entity attach point; link description, annotations, synonyms |
| Fabric item references | `OntologyFabricItemDirectReference`, `OntologyFabricItemVariableReference` | Exact `Direct`/`Variable` discriminators; GUID identifiers or a preserved variable token |
| Backing tables | `OntologyTable` | Columns, partitions, measures, description, lineage/source lineage, visibility, category, annotations |
| Data columns | `OntologyColumn` | Name/type/source column, lineage, description, visibility, key/nullability/uniqueness, format, category, annotations |
| Partition sources | `OntologyPartition.Source`, `OntologyMPartitionSource`, `OntologyEntityPartitionSource` | Inline M or an entity/schema from a named expression; `Mode`, description, annotations |
| Shared expressions | `Expressions`, `OntologyNamedExpression` | Name, kind, text, lineage, description, annotations |
| Table measures | `OntologyMeasure`, `OntologyFormatStringDefinition` | DAX, metadata and static formatting in current REST; dynamic formatting and inferred read-only `DataType` are engine-only on table measures |
| Physical table relationships | `OntologyTableRelationship`, `OntologyMultiColumnRelationship` | Single-column endpoints or parallel multi-column lists; cardinality, activity, filtering, annotations |
| Semantic enrichment | `OntologyAnnotation`, typed descriptions and synonym lists | Shared helpers preserve the owned JSON; no independent metadata bag |

Service-defined data types, dialects, cardinalities, scopes, and other values
remain strings. Known variants have dedicated constructors with the correct
discriminator. Future string values are not rejected merely because this SDK
does not recognize them.

## Ownership, nulls, and collections

- Reading a property or absent collection does not create JSON.
- An unowned object is adopted when assigned or inserted. Reusing an already
  owned object copies it, including unknown content. Reassigning the same child
  to its current property is a no-op, not an unexpected clone.
- Collection identity is owned-node identity, not name or value equality.
  A getter may return a new wrapper for the same node.
- `Clear()` is a no-op on an absent collection. It removes typed entries from
  an existing collection, including explicit unknown-variant objects, but
  retains opaque scalar, null, and array entries.
- `OverrideDescription`, `OverrideAnnotations`, and `OverrideSynonyms` set the
  local value and marker together. Empty input authors an explicit empty
  inherited-metadata override. Collection replacements intentionally replace
  that entire local collection; annotation inputs are copied.
- Nullable setters normally write explicit JSON null. Qualified-name reference
  setters remove the field on null. Neither behavior normalizes unrelated nulls.
- `RevertMetadataOverride("description")`, `"annotations"`, or `"synonyms"`
  removes that local value and its marker on an entity or property. It does not
  fetch inherited metadata, remove a property, or run minimization.
- Text APIs read both strings and TMSL string-line arrays. Editing an existing
  line array retains that representation and joins/splits lines with LF.
- `DeepClone` preserves identities. `ToJsonObject` and ordinary serialization
  retain the current editing state, including incomplete objects and duplicate
  names. They do not validate the REST authoring contract.

Each polymorphic family has a named unknown wrapper. Unknown metric entries
without names are visible rather than silently filtered. An unknown variant's
body is not validated as if it were a known variant. Unknown properties,
non-object collection entries, future collections, explicit nulls, and property
and array ordering survive unrelated typed edits.

## Validation boundaries

The general model and codecs are permissive. The previous
`OntologyStructuralValidator` was deleted, not reduced to a second backend schema.

### Reading and editing

`Deserialize` requires syntactically valid JSON with an object root within the
JSON reader's nesting limit. It does not reject an incoming document for its
compatibility value, missing names, duplicate entities, required DTO fields,
discriminators, bindings, rules, annotations, or relationship shape.

Every entity JSON object is visible in `Entities`, including objects whose
`name` is absent, null, non-string, or malformed. `Name` remains nullable.
Qualified-name projection getters return null rather than throwing for malformed
service names. Qualified-name list views use the default value for malformed
strings; the raw list remains intact. `default(OntologyQualifiedName).ToString()`
returns an empty string.

Collections allow incomplete and duplicate editing states. Their checks concern
safe node ownership, null object arguments, indexes, and refusing to replace an
unrepresentable collection/model shape during an edit. They do not enforce
backend authoring rules. In particular, a one-column `OntologyMultiColumnRelationship`
can be constructed, read, and serialized.

New models use preview level `1000000`. Adding an Ontology root construct or a
multi-column relationship upgrades compatibility after successful insertion.
Reads never upgrade or downgrade incoming content.

### General serialization

`Serialize`, UTF-8/stream serialization, JSON copies, `DeepClone`, and structural
comparison preserve the owned document without backend validation. Unknown
properties, unknown variants, explicit nulls, incomplete content, and duplicate
names survive. Ordinary serialization retains source property and array order.
Normalized serialization only performs its explicitly requested property sorting.

### Outgoing updates

`OntologyClient.UpdateOntologyModel` and its async counterpart call
`OntologyUpdateRequest.Prepare`. This creates a separate clone and:

1. Checks the outgoing integer compatibility value against the supported update
   floor, and requires level `1000000` for Ontology constructs.
2. Requires valid canonical names on entity objects and rejects duplicate canonical
   names case-insensitively, including default-namespace aliases. This runs at
   every update, so post-add renames are covered.
3. Removes `namespace` and `displayName`, case-insensitively, from entity,
   entity-relationship, rule, and metric objects where the backend rejects those
   projections. It preserves the rest of each object and leaves other collections
   and nested properties alone.

The caller's model is untouched, even when preparation fails. Invalid outgoing
names or non-integer compatibility produce `InvalidOperationException`; an
unsupported outgoing level produces `NotSupportedException`, before transport.
Ordinary serialization does not run this preparation.

Fabric owns required DTO fields, reference/semantic validation, discriminator
policy, feature flights, metric and annotation rules, cardinality, engine limits,
projection, completion, minimization, and canonical persistence. The SDK does not
cascade renames, regenerate existing lineage, or try to reproduce those rules.

## Evidence-backed exclusions

These are not incomplete implementations of supported authoring APIs.

| Concept | Evidence and decision |
|---|---|
| Union-backed entities and additional tables | The union proposal uses object members, while the prototype corpus uses strings. The current engine and backend have no union backing shape. Backend `ConformanceDialect.cs` explicitly excludes union cases, and the Binding PRD's open-question table says "no for GA." No union wire shape is invented here. |
| Entity-backed conceptual relationships | The proposal includes `type: "entity"`. Current engine and backend discriminator unions contain only `relationship` and `table`. The proposal's entity form remains an unknown variant, not a supported authoring constructor. |
| Relationship properties, conceptual cardinality, n-ary relationships and relationship inheritance | The entity-relationship specification lists these as future requirements. Physical relationship cardinality is supported. |
| Query, calculated, policy-range, calculation-group, inferred and parquet partition sources | The current Ontology definition contract supports M and entity sources only. `OntologyDocumentTOMppExtensions.ToOntologyDocument` explicitly excludes other sources. These remain opaque variants when reading a larger TMSL document. |
| Calculated, calculated-table and row-number columns | `TmslEnums.ColumnType` and the backend conversion explicitly limit Ontology authoring to data columns. |
| Roles, perspectives, cultures, hierarchies, processing/refresh metadata, generic extended properties and the rest of TOM | Not part of the current Ontology definition subset. Base semantic-model import/extension is PRD FR-102/305 P2, not a requirement to expose all TOM APIs. |
| KPIs | The metrics specification explicitly defers targets, thresholds, status and trend indicators. |
| Array/map logical kinds and per-field required/nullable flags | The newer engine logical kinds are primitive, any, struct and timeSeries; the current local REST backend supports no recursive logical-type family. Future kinds remain unknown wrappers. |
| Web URLs, extra resource-link attach points and persisted Fabric item type | The resource-link contract defines only entity-attached FabricItem links. Fabric resolves item type. |
| Root IDs, runtime state, processing timestamps and compatibility mode | Service-owned. Compatibility mode is not a document field. Existing root `Name` authoring is retained for offline/source compatibility, not as permission to rename a Fabric item. |

The property-level inventory also identifies old input spellings and fields
that were removed from current contracts.

## Source conflicts requiring schema-owner reconciliation

### Metric identity

The current metamodel specification and definition backend both use a nameless
enrichment, but their source-measure references differ. The specification uses
`backingMeasure: { name }` with optional `backingTable`. The backend's
`Metric.cs`, `MetricShapeRule.cs`, and adapted conformance fixture
`15-metric-enrichment.json` require `backingMeasure: { table, measure }`.
Older engine documents may carry a named enrichment.

All evidenced fields are typed. The SDK does not infer a table, synthesize a
name, or convert between the shapes. Use this form for the current definition API:

```csharp
model.Metrics.Add(new OntologyEnrichmentMetric
{
    BackingMeasure = new OntologyMeasureReference
    {
        Table = "Trucks",
        Measure = "Truck Count"
    },
    Synonyms = { "Fleet size" }
});
```

The current metamodel shape can instead set `BackingMeasure.Name` and optionally
`BackingTable`. An older named engine document can use `Name`. These shapes are
not interchangeable. A schema owner must ratify one public contract before model
freeze.

### Metric dialects and projected writes

The metamodel permits explicit DAX metrics; the current backend
`MetricShapeRule` rejects them. The SDK keeps `Dialect` open rather than
pretending to run that service rule. For the current definition API, put DAX
in `OntologyMeasure.Expression`.

The metamodel calls projected metrics immutable and non-authorable. The local
backend instead accepts projected writes and explicitly allows synonym edits.
The SDK follows that implementation with editable projected wrappers and a
public constructor. Fabric enforces agreement with the source table measure;
the SDK does not automatically synchronize fields, remove projections, or create
enrichments. The former blanket read-only wrapper was corrected after tracing
`MetricBindingRule.ValidateProjectionMatches`.

### Display-name property

PRD FR-103 and the current base entity specification still define
`displayNameProperty`. The current REST DTO omits it. Existing
`DisplayNameProperty` APIs retain typed editing support, but are not claimed as
current definition-API persistence. Product and schema owners must reconcile
the contracts.

### Resolved wire discrepancies

- Namespace-spec examples use `{ name }` references. Current serializers use
  string entity endpoints, `{ entity, propertyScope, properties }` rule
  references, and string rule relationship references. The SDK emits those
  current forms.
- Older examples use property `backingColumn` and relationship backing `source`.
  Current APIs emit `backingConfiguration.valueColumn`, `relationship`, and
  `table`. Legacy convenience APIs do not introduce the obsolete shapes.
- Resource discriminators are exactly `FabricItem`, `Direct`, and `Variable`.
  They are not camel-cased by a general enum converter.
- Namespace `extendedProperties` is a placeholder in the earlier spec. The
  current engine and backend use annotations.
- PRD FR-401 through FR-407 request client semantic diagnostics. Design PR
  1027534's September 10 decision and the current boundary redesign assign those
  authoring rules to Fabric. The general codecs are lossless, not validators.

### Service fidelity boundary

The current backend's `OntologyDocument.cs` explicitly describes its read/export
projection as lossy for fields outside its DTO contract. The SDK's codecs and
local typed edits preserve unknown content, but they cannot recover data that a
service response omits. PRD FR-304/305 and design BR-012 need reconciliation with
that service behavior before claiming end-to-end fidelity. No live service
preservation claim is made by these offline tests.

## Authoritative sources and fixture provenance

| Source | Revision or identifier |
|---|---|
| Ontology SDK PRD | [PR 1066439](https://dev.azure.com/powerbi/Ontology/_git/ontology-process/pullrequest/1066439), commit `38f32f55211f0794786bb28538bf7a7a3a0ca210` |
| SDK design | [PR 1027534](https://dev.azure.com/powerbi/Ontology/_git/ontology-process/pullrequest/1027534), commit `2098cc348d6ca1ff9600695e17634d7d82e37395`, `docs/workstreams/WS-2150082-ontology-sdk-tmslpp/design/backend-design.md` |
| Coverage feedback | [Work item 2291644](https://dev.azure.com/powerbi/Ontology/_workitems/edit/2291644), parent product scope [2150082](https://dev.azure.com/powerbi/Ontology/_workitems/edit/2150082), September 15 email "Ontology SDK beta.3 bug-bash bugs" |
| Live metamodel specifications | `ontology-process` main `4dcbc25883fafa33c2633c3072ce878a799c2f2a`, `docs/workstreams/tmslpp-metamodel-spec/design` |
| Live engine schema and serializers | `engine` feature/Ontology `1687f7a1b5d7a0dad55486a070e3772608bb4b63`; `Sql/Picasso/Engine/src/tm/LogicalMetadata.xsd`; `Sql/Picasso/objectmodels/src/tom/Serialization/JsonPropertyName.cs` |
| Recursive type/binding contract | Same engine revision, `ComplexDataTypes.cs`, `PropertyBackingConfiguration.cs`, and `testsrc/Picasso/Engine/CIT/ObjectModels/Tom/ComplexDataTypeTests.cs` |
| Authoritative local REST implementation | `Q:\Repos\workload-digitaloperations`, master `9ddf48ffa998f5916cf74bde952583e8e69370e9`; controllers, DTOs/mappers, manager, repository, validator registry and selected store listed in [the local trace](local-backend-contract.md) |
| Local regression evidence | `OntologyDefinitionControllerTests`, `MetricBindingRuleTests`, `PartitionSourceExpressionShapeRuleTests`, and `ConformanceDialect` in that checkout |
| Earlier remote comparison | Backend `8c049e243b59a0190276cd4fd416c9b6931d7458` and `ComplexTypeSerializationTests`; broader than the authoritative local checkout and not evidence of current REST support |

The engine's ordinary `master` branch is not the Ontology schema. Ontology's
branch/package isolation is documented in
`docs/workstreams/WS-TMSLpp-spike/design/ac1-tom-integration-strategy.md`.
The SDK references neither engine branch at runtime.

[`complete-ontology.json`](../tests/Microsoft.Fabric.Ontology.Sdk.Tests/Fixtures/complete-ontology.json)
is a composed, sanitized engine-superset document, not a captured service response
or a claim that the local REST backend accepts every field.
It combines the data-source/relationship/rule contracts, the resource-link
example, inheritance/reuse examples, the recursive location-history serialization
fixture, and the backend's metric identity. Older example compatibility level
`1800` is replaced with approved preview level `1000000`; old property and
relationship binding spellings are updated as `ConformanceDialect` specifies.

[`CompleteOntologyFactory`](../tests/Microsoft.Fabric.Ontology.Sdk.Tests/CompleteOntologyFactory.cs)
authors the same document using public APIs only. A test compares every JSON
value with the fixture after serialization and reparsing. The adjacent contract
tests exercise every inventory member, projected editing, ownership,
unknown variants, nulls, explicit empty overrides, and permissive malformed-content handling.
`CompleteOntologyFactory.CreateRest` authors the ungated local REST subset,
omitting inheritance, custom rule namespaces, recursive properties, and
reusable-property enrichment. `LocalBackendContractTests` checks that
distinction and the complete local DTO-member inventory.

## Validation

The implementation was validated in Release configuration:

```powershell
dotnet test tests\Microsoft.Fabric.Ontology.Sdk.Tests\Microsoft.Fabric.Ontology.Sdk.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~OntologySerializationBoundaryTests|FullyQualifiedName~OntologyModelSerializerTests|FullyQualifiedName~OntologyModelClientTests|FullyQualifiedName~OntologyContractTests|FullyQualifiedName~LocalBackendContractTests|FullyQualifiedName~BugBashRegressionTests|FullyQualifiedName~SchemaCoverageTests" --logger "console;verbosity=normal"
dotnet test Microsoft.Fabric.Ontology.Sdk.sln -c Release --no-restore --logger "console;verbosity=normal"
dotnet build Microsoft.Fabric.Ontology.Sdk.sln -c Release --no-restore --verbosity minimal
dotnet pack src\Microsoft.Fabric.Ontology.Sdk\Microsoft.Fabric.Ontology.Sdk.csproj -c Release --no-build --no-restore --output artifacts\schema-coverage --verbosity minimal
git diff --check
```

Results after the boundary and Fabric error-envelope corrections: 245 targeted tests passed; all 251 unit tests passed in the full solution
run. The existing explicit E2E test was not run because it requires the
public-definition private-preview flight. The Release build reported zero
warnings and errors.

Package inspection with Python's `zipfile`/XML library and
`Assembly.GetReferencedAssemblies()` confirmed:

- the only packaged assembly is
  `lib/netstandard2.0/Microsoft.Fabric.Ontology.Sdk.dll`;
- the package includes the updated README and XML documentation;
- its declared NuGet dependencies are `Azure.Core` version `1.44.1` and
  `System.Text.Json` version `6.0.10`;
- assembly references are `netstandard`, `Azure.Core`,
  `System.Threading.Tasks.Extensions`, and `System.Text.Json`;
- no TOM, Analysis Services, TMDL runtime, or `Microsoft.Fabric.Api` dependency
  or assembly is included.

`System.Text.Json` is now an explicit dependency because its types are public
API. The version matches the previously resolved transitive version. Package
identity and `netstandard2.0` are unchanged.
