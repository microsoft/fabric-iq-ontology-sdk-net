# Sample 4: error handling

This fragment focuses on handling model update failures. It assumes that
the surrounding sample has already created `client`, `workspaceId`,
`ontologyId`, and `model`.

```csharp
using Azure;

try
{
    await client.ReplaceOntologyModelAsync(
        WaitUntil.Completed,
        workspaceId,
        ontologyId,
        model);
}
catch (Exception ex) when (ex.Data["OntologyModelWriteCommitted"] is true)
{
    Console.Error.WriteLine($"The write committed, but its result could not be read: {ex.Message}");
}
catch (RequestFailedException ex) when (ex.ErrorCode == "InvalidOntologyModel")
{
    Console.Error.WriteLine($"Model validation failed: {ex.ErrorCode} {ex.Message}");
}
catch (RequestFailedException ex) when (ex.Status == 409)
{
    Console.Error.WriteLine($"Model write conflicted: {ex.Message}");
}
```

An LRO poll can return HTTP 200 with a terminal `Failed` or `Cancelled` status.
The SDK preserves that poll response, so classify model failures by
`ErrorCode`. An actual write conflict still has HTTP status 409.

The SDK does not retry whole-document POST requests. The service contract does not yet provide a conditional-write token, so callers should avoid concurrent read-modify-write sessions against the same ontology.

A successful write returns its committed Expanded model. If the result cannot
be read, the SDK preserves the exception category and sets
`Data["OntologyModelWriteCommitted"]` to `true`. Check this marker before
classifying ordinary write failures. It also covers LRO result cancellation and
JSON errors, not just `RequestFailedException`. If you retained an operation from
`WaitUntil.Started`, retry `UpdateStatusAsync` to retrieve its result without
repeating the write. Otherwise, read the current model separately. The SDK does
not replay the POST.
