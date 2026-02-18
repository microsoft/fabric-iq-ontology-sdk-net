## PR Type
- [ ] Stack PR (part of a sequence)
- [ ] Standalone PR

## Stack Context
- Stack name: 
- PR number in stack: 
- Base branch for this PR: 
- Depends on: 
- Followed by: 

## Scope for This PR
- Included:
  - 
- Explicitly not included:
  - 

## Coherence Invariants (must remain true)
- [ ] Public API behavior remains coherent with stack goals
- [ ] Serialization/deserialization contracts stay consistent
- [ ] Tests cover changed behavior in this slice
- [ ] Build and tests pass for this slice

## Reviewer Guidance
- Review this PR commit-by-commit if possible.
- Propose changes freely; if a suggestion is better handled later in the stack, mark it as "defer" and reference the follow-up item.

## Decisions and Suggestions Log
| Type | Summary | Action | Where handled |
| --- | --- | --- | --- |
| Decision |  | Keep / Change | This PR / Next PR |
| Suggestion |  | Do now / Defer | This PR / Next PR |

## Deferred Follow-ups
- [ ] 

## Verification
- Commands run:
  - `dotnet build Microsoft.FabricIQ.Ontology.sln -c Release`
  - `dotnet test tests/Microsoft.FabricIQ.Ontology.Tests/Microsoft.FabricIQ.Ontology.Tests.csproj -c Release`
- Notes:
  - 
