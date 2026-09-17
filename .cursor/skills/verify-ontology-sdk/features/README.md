# Feature index

The verification skill maps these user-visible behaviors:

- [Item lifecycle prerequisite](item-lifecycle.md): validates authentication,
  workspace access, disposable item creation, and exact cleanup.
- [Expanded definition read](expanded-definition-read.md): proves every SDK GET
  requests the expanded definition.
- [Update with expanded readback](update-expanded-readback.md): proves an update
  returns a fresh expanded GET after Fabric processes the edited definition.
- [Update LRO behavior](lro-update.md): distinguishes immediate completion from
  the HTTP 202 polling path.
- [Measure and enrichment authoring round-trip](measure-enrichment-roundtrip.md):
  verifies typed measure and enrichment authoring through update and readback.

Start with item lifecycle. If creation is blocked, use its read-only existing-item
probe before selecting an ontology for an expanded-read drive.
