# Local definition API contract

This trace uses `Q:\Repos\workload-digitaloperations`, branch `master`, commit
`9ddf48ffa998f5916cf74bde952583e8e69370e9`. The checkout was clean and was inspected
without modifying it. It is the implementation authority for this SDK coverage
review, ahead of the earlier remote-backend comparison. This is source evidence,
not proof that a particular service ring has deployed that revision.

Paths below are relative to that backend repository. `Service` means
`Service\Microsoft.Trident.Workload.DigitalOperations`.

## Request and persistence flow

```text
OntologyDefinitionController
    raw projection guard -> typed TmslDocumentDto -> DTO/domain mapping
    -> OntologyDefinitionManager
       compatibility normalization + default namespace + missing lineage
    -> OntologyDefinitionRepository.CommitAsync
       owned editor -> completion -> validation -> lint/revalidation -> inbound rewrite
    -> SegmentedOntologyDefinitionStore.SaveAsync
       immutable segments -> conditional manifest write -> cache update
```

### REST entry point

`Service\Controllers\V4\Ontology\OntologyDefinitionController.cs` implements:

| Symbol | Route and behavior |
|---|---|
| `GetOntologyAsync` | `GET /v4/workspaces/{workspaceId}/ontologies/{itemId}/definition`, `200` with a `TmslDocumentDto`; missing definition is `404` |
| `CreateOrReplaceOntologyAsync` | `POST` to the same route, direct JSON body, synchronous `201 Created` with a document |
| `DeleteOntologyDefinitionAsync` | Resets definition collections; this is not item deletion |
| `GetOntologyTmdlAsync` | `/definition/tmdl` currently throws `NotImplemented` |

The controller requires authentication, the Ontology TMSL feature, and Read/Write
permissions. GUID route parameters are checked before invoking the manager.
`expand=true` additionally requires `OntologyTmslAutoProjection`; requesting it
while disabled produces `400`, not a silent unexpanded response.

`CreateOrReplaceOntologyAsync` accepts
`CompositeNameProjectionWriteRequest<TmslDocumentDto>`.
`Service\Models\V4\Ontology\CompositeNameProjectionWriteRequest.cs` inspects the
raw JSON before deserializing. Its
`CompositeNameProjectionRequestValidator.ThrowIfPresent` rejects
`namespace`/`displayName` on entities, entity relationships, rules, and metrics,
case-insensitively and even when their value is null.

`TmslDocumentDto`, `TmslModelDto`, and the element DTOs define the request shape.
`TmslDocumentMappingExtensions.ToDomainModel` composes explicit element mappings.
They do not retain extension data. Unsupported fields are dropped, nullable
collections map to empty lists, and the domain serializer omits nulls.
SDK-local lossless behavior cannot prevent this service-side information loss.

### Manager and transaction

`Library\Ontology\src\Managers\V4\OntologyDefinitionManager.cs`,
`CreateOrReplaceOntologyDefinitionAsync`:

1. Calls `OntologyCompatibilityLevelNormalizer.NormalizeForPublish`.
2. Seeds the reserved default namespace, preserving a caller's supplied tag.
3. Calls `OntologyLineageTags.AssignMissingAll`, preserving supplied lineage.
4. Executes `repository.MutateAsync(... editor.ReplaceDefinition(document))`.
5. Notifies ALM and returns the normalized input document.

It does not perform a fresh read of a committed, minimized model before returning.
The SDK must not infer stronger response canonicalization from this method.

`Library\Ontology\src\Repositories\V4\OntologyEditor.cs`,
`ReplaceDefinition`, serializes a fresh JSON graph with
`OntologyDomainSerializer.SerializeToObject` and checks composite-name projections.
It replaces the document, rather than applying a JSON patch.

`OntologyDefinitionRepository.CommitAsync` loads the cached version, clones the
outbound document, applies the edit, invokes completion, validates, invokes
differential linting and revalidates if changed, then applies the inbound rewrite.
The repository serializes writers per item and retries version conflicts up to
four attempts, reloading after cache invalidation.

The registered behavior matters more than available classes:
`Service\WorkloadApp.cs`, the Ontology V4 registrations, install
`NoOpOntologyDocumentCompleter`, `NoOpOntologyDocumentLinter`, and an
`OntologyDocumentRewriter` with no rules. This revision therefore has pipeline
seams but no enabled write completion, linting, or minimization through them.
The SDK neither implements those transforms nor claims that this checkout does.

### Validation

`Library\Ontology\src\Validation\V4\OntologyDocumentValidator.cs`,
`BuildDefaultRuleSet`, runs Capability, Structural, then Semantic stages.
Every rule in a stage runs; later stages stop after an earlier stage reports issues.
The registry includes shape, payload limits, names, namespace, relationship,
property, binding, metric, and inheritance rules.

`TOMppCoreValidationRule` validates `OntologyValidationContext.TOMppProjection`.
`Extensions\TOMppProjectionBuilder.StripUnrepresentableFields` removes only
additional-backing-table annotations and relationship-backing annotations from
that validation copy; these remain in the stored candidate. Its
`MoveCompatibilityLevelFirst` reorders only the validation copy.
`TOMppCoreValidator.Validate` deserializes in Ontology mode and invokes TOM validation.

`Compatibility\OntologyCompatibilityLevelNormalizer` translates only
`int.MaxValue` to `1_000_000`. It does not upgrade arbitrary classic levels.
The values are in `Library\Common\src\Constants\OntologyV4Constants.cs`.
The SDK's explicit authoring upgrade remains separate from service normalization.

`Service\Validators\V4\Ontology\EntityInheritanceFeatureGate` gates payloads
containing inheritance fields. `RuleDefaultNamespaceRule` also limits rule
namespaces unless the custom-rule-namespace flight is enabled. These are server
availability decisions, not reasons to strip fields in the SDK.

### Storage and reads

`WorkloadApp.cs` selects
`Library\Ontology\src\Store\V4\SegmentedOntologyDefinitionStore.cs`.
`SaveAsync` writes immutable content-addressed segments, then conditionally writes
the manifest using `FileWriteConditions.Match` or `IfAbsent`. The manifest swap is
the commit point. The repository updates its cache only after this succeeds.
`OneLakeOntologyDefinitionStore` exists but is not the selected registration.

These are internal storage ETags. The controller does not expose a client
`If-Match` contract. Repository retries do not protect a client that submits a
stale whole-document replacement.

`OntologyDefinitionRepository.GetReadModelAsync` applies the outbound rewrite,
then `OntologyReadProjection.Expand` only when requested. That uses a cloned
document and `Rewrite\V4\Projection\OntologyProjectionRule.Apply`, which projects
tables, columns, physical relationships, and visible measures and materializes
their metadata. This path is not evidence of inheritance/reusable-property
effective-view composition. Domain `ReusableProperty` explicitly records that
composition question as unresolved.

## Coverage decisions changed by the local source

| Concept | Authoritative local evidence | SDK decision |
|---|---|---|
| Recursive complex types and struct bindings | `EntityPropertyDto`, domain `EntityProperty`, and `PropertyBackingConfigurationDto` have no recursive fields. `TMSLppDataTypeFormat.IsValid` rejects `complex`. | Retain the newer engine-backed typed APIs for offline fidelity, but label them engine-only, not current REST support. |
| Reusable-property enrichment | `ReusablePropertyDto`, domain `ReusableProperty`, and `ReusablePropertyMappingExtensions` deliberately expose only name, description, lineage. | Existing typed annotation/synonym APIs are newer-engine support. Exclude them from the current REST example. |
| Dynamic formatting on table measures | `MeasureDto` and `DataSourceMappingExtensions` omit `formatStringDefinition`; top-level metric DTOs have it. | Mark the table-measure member engine-only. Metric dynamic formatting remains current REST support. |
| Projected metric editing | `MetricBindingRule.ValidateProjectionMatches` deliberately excludes synonyms; projected writes are accepted. | Remove the blanket read-only restriction. Permit explicit typed updates and construction; Fabric checks agreement with the source measure. |
| Metric source lineage | `MetricDto` and `MetricMappingExtensions.ToDomainModel` carry the field on writes. | Add the missing setter; projected source lineage must match the source measure's own lineage tag. |
| Entity source `entityName` | Optional in `PartitionSourceDto`; controller test `GetOntologyAsync_ReturnsStoredPartitionIdentityAnnotationsAsync` returns it omitted. | Do not reject such reads merely for the absent field. |
| M source `expressionSource` | Present in `PartitionSourceDto`, but `PartitionSourceExpressionShapeRule` still requires inline M text. | Expose the field and document the DTO/validator discrepancy. Do not claim shared-reference-only M is accepted. |
| Synchronous write status | `CreateOrReplaceOntologyAsync` returns `Created`; `ShouldReturnCreated_CreateOrUpdateOntologyAsync_GivenValidRequestAsync` asserts it. | Accept `201` as completed, alongside existing `200` and `202` support. |

The source checks retain the earlier exclusions for unions, entity-backed
relationships, non-data columns, and the broader semantic-model shape.
They do not turn unknown preservation into supported authoring.

## Unresolved wire and rollout issues

1. **No public adapter in this checkout.** Searches of code and route definitions
   found no `/v1/.../__private/definition`, `OntologyPublicDefinition`, or
   `Ontology_PublicDefinitionApi` implementation. The public SDK is not rerouted
   to internal V4. Its public staging route needs separate deployment/contract evidence.
2. **Metric GET/POST projection mismatch.** Whole-document entity, relationship,
   and rule mappings use `ToDefinitionDto`, which removes derived names. Metrics
   instead use `ToDtos` and `MetricMappingExtensions.ToDto`, which populate them.
   POST's raw guard rejects those fields. Controller
   `GetModifyPost_RoundTripsProjectionFreeWholeDefinitionAsync` omits metrics.
   The general SDK serializer preserves the response. Outgoing updates prepare a
   separate clone and remove these derived fields only on that request clone;
   no manual name reassignment or raw JSON editing is needed.
3. **Engine/spec versus local REST schema.** Named enrichment, explicit DAX,
   reusable metadata, recursive types, and projected immutability differ.
   The local REST contract wins for service guidance. The inventory separately
   records newer-engine coverage.
4. **Display-name properties.** PRD FR-103 still requests them; the current
   local DTO/domain shapes have no field or approved replacement.
5. **Lossless end-to-end behavior.** Typed DTO mappings and null omission prevent
   a general service round-trip fidelity guarantee. Local SDK codecs remain lossless.

## ALM is a separate path

`Library\CICD\src\Handlers\V6\OntologyAlmHandlerV6.cs` is not the direct REST JSON
adapter. `RunExportPipelineAsync` reads the domain document, calls
`PruneToAlmContract`, rebinds dependencies, converts to TOM, and emits TMDL.
`RunImportPipelineAsync` converts the TMDL parts, applies inheritance/reuse gates,
rebinds, computes removals, and calls the manager's `ApplyAsync`.
This separate, deliberately pruned contract is not a reason to expose all TOM
or to change the public SDK's direct-JSON transport into an ALM envelope.

## Regression evidence

`LocalBackendContractTests` pins the local revision, checks every snapshotted
whole-definition DTO member against the SDK inventory, authors a current REST
profile without engine-only fields, and covers projected editing, source lineage,
and optional entity-source fields. The client suite covers sync/async `201`.
`CompleteOntologyFactory.CreateRest` uses only public typed APIs.

The tests run in the SDK repository. No backend build, test, generated-file
update, or source modification was performed. Backend validators described in
this trace are not SDK rules: general codecs remain permissive, and the client
checks only outgoing compatibility before preparing the projection-free request
clone. Fabric validates entity names and other semantic authoring rules.

Validation after the codec/request-boundary and error-envelope corrections:
245 targeted tests and all 251 Release unit tests passed. The existing explicit
flight-dependent E2E test remained skipped.
Build, package, and dependency/content checks are recorded in
[`schema-coverage.md`](schema-coverage.md#validation).
