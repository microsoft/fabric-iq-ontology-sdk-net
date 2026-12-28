# Release History

## [Unreleased]

### Features Added

- `OntologyEntity.BindTo` binds an unbound entity's scalar properties to an `OntologyTableSourceBinding` in memory, with optional physical column name overrides.

## [1.0.0-beta.8] - 2026-12-18

### Features Added

- **Public Ontology `/model` client and item lifecycle (`OntologyClient`)**:
  - Reads and replaces Gen2 Expanded TMSL++ ontology models over `/v1/workspaces/{workspaceId}/ontologies/{ontologyId}/model` via `GetOntologyModel`, `GetOntologyModelAsync`, `ReplaceOntologyModel`, and `ReplaceOntologyModelAsync`.
  - Manages Fabric Ontology items (`ListOntologies`, `GetOntologyItem`, `CreateOntology`, `DeleteOntology`, and async counterparts) via `Microsoft.Fabric.Api`, including sensitivity label configuration through `CreateOntologyOptions` and `OntologySensitivityLabelSettings`.
  - Authenticates with `Azure.Core.TokenCredential`, forwards custom HTTP pipeline policies registered on `OntologyClientOptions`, and polls long-running replacements via `Azure.Operation<OntologyModel>` (`WaitUntil.Started` and `WaitUntil.Completed`) to return the exact committed Expanded model.
  - Parses Fabric error responses into `Azure.RequestFailedException` and marks post-commit result-retrieval failures with `Exception.Data["OntologyModelWriteCommitted"] = true` so callers do not replay committed writes.
- **Lossless JSON-backed object model (`OntologyModel` and `OntologyModelSerializer`)**:
  - Edits known properties in place over the underlying `System.Text.Json.Nodes` tree (`JsonNodeBackedModel`), preserving unknown properties, collection entries, and future service variants across serialization and `DeepClone`.
- **Typed ontology authoring and data-binding builders**:
  - Authors namespaces (`OntologyNamespace`, `OntologyQualifiedName`), entities (`OntologyEntity`), properties (`OntologyEntityProperty`, `OntologyReusableProperty`), entity relationships (`OntologyEntityRelationship`), inheritance metadata overrides, rules (`OntologyRule`), metrics (`OntologyExplicitMetric`, `OntologyEnrichmentMetric`, `OntologyProjectedMetric`), and Fabric item resource links (`OntologyFabricItemResourceLink`, `OntologyFabricItemDirectReference`, `OntologyFabricItemVariableReference`).
  - Supports scalar, struct, and time-series property bindings and complex data types (`OntologyDefaultPropertyBackingConfiguration`, `OntologyStructPropertyBackingConfiguration`, `OntologyTimeSeriesPropertyBackingConfiguration`, `OntologyStructDataType`, `OntologyTimeSeriesDataType`, `OntologyPrimitiveDataType`, `OntologyAnyDataType`).
  - Provides tabular model types (`OntologyTable`, `OntologyColumn`, `OntologyMeasure`, `OntologyPartition`, `OntologyNamedExpression`, `OntologyTableRelationship`, `OntologyMultiColumnRelationship`, `OntologyRelationshipColumnPair`) and source-binding factories (`OntologyTableSourceBinding`, `OntologyMBindingExpressionBuilder`) for Lakehouse, Fabric Warehouse, Eventhouse/Kusto, KQL database, generic SQL, and Semantic Model sources.

### Bugs Fixed

- **Item lifecycle `User-Agent` telemetry**: Item lifecycle requests delegated through `Microsoft.Fabric.Api` now send `azsdk-net-Microsoft.Fabric.Ontology.Sdk/<version>` alongside `/model` requests, while honoring `OntologyClientOptions.Diagnostics.ApplicationId` and `Diagnostics.IsTelemetryEnabled`.
- **Entity `lineageTag` preservation and completion**: New `OntologyEntity` instances no longer auto-generate a client-side `LineageTag`, allowing Fabric to complete lineage and minimize derivable entities while preserving explicit caller-supplied and server-returned entity lineage tags across round trips and serialization.

### Packaging and Compatibility

- Targets `netstandard2.0` for broad runtime compatibility (including `.NET 8.0`, validated in CI against `net8.0`).
- Ships with zero internal Analysis Services, TOM, or TMDL runtime dependency (`Azure.Core`, `Microsoft.Fabric.Api`, and `System.Text.Json` only).
- Embeds `README.md` in the NuGet package (`PackageReadmeFile`) with quickstarts for item lifecycle, `/model` read/edit/replace, data source bindings, namespaces and rules, correlation-header logging (`RequestId` and `x-ms-operation-id`), and telemetry opt-out, alongside runnable scenario guides under [`samples/`](https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/samples).
- Includes Public Preview support, privacy, and open-source governance documentation ([`SUPPORT.md`](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/SUPPORT.md), [`PRIVACY.md`](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/PRIVACY.md), [`CONTRIBUTING.md`](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CONTRIBUTING.md), and [`CODE_OF_CONDUCT.md`](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CODE_OF_CONDUCT.md)).
