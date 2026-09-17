# Measure and enrichment authoring round-trip

## Sub-features

- Typed table-measure construction.
- Exact table and measure references from an enrichment.
- Whole-definition update.
- Expanded operation readback and final expanded GET.

The measure expression and enrichment synonym must survive both readbacks.

## How to get to it (user POV)

A user adds an `OntologyMeasure` to a table, creates an
`OntologyEnrichmentMetric` that references it, and updates the ontology.

## Driving it with <harness>

Use only a disposable item:

```powershell
pwsh .\.cursor\skills\verify-ontology-sdk\verify-ontology-sdk.ps1 `
  -Mode Drive `
  -WorkspaceId <workspace-guid> `
  -Scenario MeasureEnrichmentRoundTrip
```

The driver adds a run-unique table, measure, and enrichment. It asserts the
measure expression and enrichment synonym after update readback and final GET.

Do not run this scenario against an existing item. The helper rejects that
combination even with mutation opt-in.

Require successful POST and expanded GET requests plus
`measureEnrichmentRoundTrip: true` in `driver.json`.

## Gotchas

- Fabric may reject an otherwise small model if its table shape is incomplete.
- Exact table and measure names matter. Do not normalize them in the harness.
- Expanded projection may add fields that were not present in the edited model.
