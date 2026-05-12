# Release History

## 1.0.0-beta.2 (Unreleased)

### Features Added

- Extracted `OntologyJsonHelper` as a dedicated utility for JSON round-trip serialization with unknown-field preservation.
- Added API versioning support via configurable `apiVersion` parameter on `OntologyClient`.

### Bugs Fixed

- Fixed property shearing during ontology round-trips — unknown service-side fields are now preserved through raw JSON merge on all model types.
- Fixed `Retry-After` header handling to correctly parse delay values and avoid premature retries.

### Other Changes

- Cleaned up variable naming conventions across the codebase for consistency.
- Updated E2E test defaults to use recording/playback mode by default.
- Added DocFX-based API documentation generation.
- Added OSS support model (`SUPPORT.md`, GitHub issue and PR templates).

## 1.0.0-beta.1 (2025-04-13)

### Features Added

- Initial release of `Microsoft.Fabric.Ontology.Sdk` (renamed from `Microsoft.FabricIQ.Ontology`).
- `OntologyClient` for managing ontology entity types, relationship types, and data bindings via the Fabric REST API.
- Full model classes: `EntityType`, `RelationshipType`, `DataBinding`, `PropertyDefinition`, and supporting types.
- JSON round-trip serialization preserving unknown service-side properties.
- E2E test framework with HTTP recording and playback support.
- Sample applications demonstrating SDK usage.
- CI pipeline with build, test, and code coverage.
- Strong name signing for assembly identity.
- Component governance and CodeQL security scanning.
