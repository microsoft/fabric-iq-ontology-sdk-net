# Stacked PR Review Process

This workflow breaks long-running work into small, coherent PRs while preserving the original branch and its history.

## Safety Rules
- Treat `dev/nalehman/init` as read-only source of truth.
- Do all slicing work on `stack/*` branches.
- Never rebase or force-push `dev/nalehman/init`.

## Branch Stack (current)
1. `stack/nalehman/init-pr1-foundation`
2. `stack/nalehman/init-pr2-schema` (based on PR1)
3. `stack/nalehman/init-pr3-api-cleanup` (based on PR2)

## Open PR Order
1. Open PR1 into `main`.
2. Open PR2 into `stack/nalehman/init-pr1-foundation`.
3. Open PR3 into `stack/nalehman/init-pr2-schema`.

After PR1 merges to `main`, retarget PR2 to `main`.
After PR2 merges to `main`, retarget PR3 to `main`.

## Per-PR Review Loop
For each PR:
1. Fill out `.github/pull_request_template.md`.
2. Keep scope small (target ~300-600 net LOC).
3. Capture reviewer input in the Decisions and Suggestions Log.
4. Resolve each suggestion with one of two actions:
   - **Do now** (within current PR scope)
   - **Defer** (add a checklist item to next stacked PR)
5. Before merge, ensure no unchecked deferred item is orphaned.

## Coherence Guardrails
- Preserve API intent across slices.
- Avoid mixing contract rewrites and naming cleanup in one PR.
- Keep tests aligned with behavior changes in the same PR.
- Prefer additive migration notes in PR text when semantics change.

## Verification Baseline
- `dotnet restore Microsoft.FabricIQ.Ontology.sln`
- `dotnet build Microsoft.FabricIQ.Ontology.sln -c Release`
- `dotnet test tests/Microsoft.FabricIQ.Ontology.Tests/Microsoft.FabricIQ.Ontology.Tests.csproj -c Release`

## If Feedback Changes Direction
- Record the design decision in the current PR log.
- Apply the minimal change in the current PR needed to remain coherent.
- Push larger redesign items into the next PR with explicit tracking.
- If direction invalidates stack order, pause and restack from the latest merged PR only.
