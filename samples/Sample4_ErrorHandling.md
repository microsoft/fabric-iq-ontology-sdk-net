# Sample 4: Error Handling

This sample shows a practical error-handling pattern for the SDK, covering both:

- client-side parameter errors (`ArgumentNullException`)
- service-side API errors (`Azure.RequestFailedException`)

Use this pattern when calling `CreateOntologyAsync()`, `GetOntologyAsync()`, or `UpdateOntologyAsync()` in production services.

## Code

```csharp
using Azure;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

string workspaceId = "11111111-1111-1111-1111-111111111111";

var credential = new DefaultAzureCredential();
var client = new OntologyClient(new Uri("https://api.fabric.microsoft.com/v1"), credential);

try
{
    var options = new CreateOntologyOptions
    {
        Description = "Created by the error-handling sample."
    };

    Response<OntologyReference> created = await client.CreateOntologyAsync(
        workspaceId,
        "ErrorHandlingSample",
        options);

    Console.WriteLine($"Created ontology: {created.Value.Id}");
}
catch (ArgumentNullException ex)
{
    // Thrown before any HTTP call when required method arguments are null/empty.
    Console.Error.WriteLine($"Invalid SDK input: {ex.ParamName} is required.");
    throw;
}
catch (RequestFailedException ex) when (ex.Status == 403)
{
    Console.Error.WriteLine("Access denied. Verify Fabric permissions for this identity.");
    Console.Error.WriteLine($"Request ID: {ex.ClientRequestId}");
    throw;
}
catch (RequestFailedException ex) when (ex.Status == 404)
{
    Console.Error.WriteLine("Workspace or ontology item not found.");
    Console.Error.WriteLine($"Request ID: {ex.ClientRequestId}");
    throw;
}
catch (RequestFailedException ex) when (ex.Status == 409 || ex.Status == 422)
{
    Console.Error.WriteLine("Ontology definition conflict or validation failure.");
    Console.Error.WriteLine($"Status: {ex.Status}");
    Console.Error.WriteLine($"Service message: {ex.Message}");
    Console.Error.WriteLine($"Request ID: {ex.ClientRequestId}");
    throw;
}
catch (RequestFailedException ex)
{
    Console.Error.WriteLine("Unexpected Fabric service failure.");
    Console.Error.WriteLine($"Status: {ex.Status}");
    Console.Error.WriteLine($"ErrorCode: {ex.ErrorCode}");
    Console.Error.WriteLine($"Service message: {ex.Message}");
    Console.Error.WriteLine($"Request ID: {ex.ClientRequestId}");
    throw;
}
```

## What To Notice

- `ArgumentNullException` indicates a local coding/input issue and is typically fixed by validating your app inputs before invoking the SDK.
- `RequestFailedException` indicates the service rejected or failed the request; it includes HTTP status and service-provided details.
- Capturing `ClientRequestId` improves supportability when investigating failures with Fabric service logs.
- Do not add blind retries for validation failures (for example 409/422). Retries are useful for transient failures, not invalid ontology definitions.

## Suggested Production Pattern

- Validate user/application inputs before calling SDK methods.
- Catch and map known HTTP statuses to domain-specific error messages.
- Log request IDs and status codes at warning or error level.
- Re-throw (or wrap) exceptions so upstream layers can decide user-facing behavior.