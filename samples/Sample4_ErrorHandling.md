# Sample 4: error handling

This fragment focuses on handling definition update failures. It assumes that
the surrounding sample has already created `client`, `workspaceId`,
`ontologyId`, and `model`.

```csharp
using Azure;

try
{
    await client.UpdateOntologyModelAsync(
        WaitUntil.Completed,
        workspaceId,
        ontologyId,
        model);
}
catch (RequestFailedException ex) when (ex.Status == 400)
{
    Console.Error.WriteLine($"Definition validation failed: {ex.ErrorCode} {ex.Message}");
}
catch (RequestFailedException ex) when (ex.Status == 409)
{
    Console.Error.WriteLine($"Definition write conflicted: {ex.Message}");
}
```

The SDK does not retry whole-document POST requests. The service contract does not yet provide a conditional-write token, so callers should avoid concurrent read-modify-write sessions against the same ontology.
