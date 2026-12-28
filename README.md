# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET creates and manages Fabric IQ Ontology items and authors or updates their models in .NET. If you are new to ontology concepts such as entities, relationships, rules, and data bindings, start with [What is ontology (preview)?][ontology_docs] on Microsoft Learn.

[Source code][source] | [Package][package] | [Ontology documentation][ontology_docs] | [Fabric REST API][fabric_docs]

> [!IMPORTANT]
> `Microsoft.Fabric.Ontology.Sdk` (`1.0.0-beta.x`) is currently in **Public Preview**.
> Minor breaking changes may occur before the `1.0.0` general availability (GA)
> release, and preview releases are provided without a service-level agreement.
> See [`SUPPORT.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/SUPPORT.md)
> for support scope.

## Install

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
dotnet add package Azure.Identity
```

The SDK targets .NET Standard 2.0 and accepts any `Azure.Core.TokenCredential`. Pass the Fabric API base endpoint (`https://api.fabric.microsoft.com`) when creating `OntologyClient`:

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    credential);
```

## Manage ontology items

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");

Response<OntologyItem> created = await client.CreateOntologyAsync(
    workspaceId,
    "Equipment",
    new CreateOntologyOptions
    {
        Description = "Equipment and operating sites",
        SensitivityLabelSettings = new OntologySensitivityLabelSettings(
            Guid.Parse("<sensitivity-label-id>"))
        {
            ApplyStrategy = OntologySensitivityLabelApplyStrategy.ApplyOrFail
        }
    });

OntologyItem item = created.Value;

await foreach (OntologyItem ontology in client.ListOntologiesAsync(workspaceId))
{
    Console.WriteLine(ontology.DisplayName);
}

await client.DeleteOntologyAsync(workspaceId, item.Id);
```

`CreateOntologyAsync` creates an empty ontology item. Populate or update its model with `ReplaceOntologyModelAsync`.

## Read, edit, and replace a model

`GetOntologyModelAsync` reads the ontology's current model into memory, and `ReplaceOntologyModelAsync` submits the updated `OntologyModel` back to Fabric:

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

Response<OntologyModel> response =
    await client.GetOntologyModelAsync(workspaceId, ontologyId);

OntologyModel model = response.Value;
model.Entities.Single(entity => entity.Name == "Pump").Description = "Industrial pump";

Operation<OntologyModel> update = await client.ReplaceOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel updatedModel = update.Value;
```

Use `update.Value` as the starting point for subsequent edits.

## Bind data sources

Define the entity once, add it to the model, then call `BindTo` with an `OntologyTableSourceBinding`. The same method works with Lakehouse, Fabric Warehouse, Eventhouse, KQL database, SQL, and Semantic Model sources.

```csharp
using Microsoft.Fabric.Ontology.Sdk.Models;

var model = new OntologyModel();

var room = new OntologyEntity
{
    Name = "Room",
    KeyProperties = { "RoomCode" },
    Properties =
    {
        new OntologyEntityProperty { Name = "RoomCode", DataType = "string" },
        new OntologyEntityProperty { Name = "DisplayName", DataType = "string" },
        new OntologyEntityProperty { Name = "Capacity", DataType = "int64" }
    }
};
model.Entities.Add(room);

var source = OntologyTableSourceBinding.CreateSqlTable(
    "Room", "server.database.windows.net", "Campus", "dbo", "rooms");

room.BindTo(source, columnMappings: new()
{
    ["RoomCode"] = "room_code",
    ["DisplayName"] = "display_name"
});
```

`Capacity` maps to the physical column `Capacity`. If all names match, use `room.BindTo(source)` instead. For a query, use its output column names. `BindTo` creates the `Room` backing table, its columns and partition, and explicit property references. It reuses a shared expression with the same name, kind and text and adds any supplied Fabric item link to the entity.

Use `BindTo` for an unbound entity without a base entity whose properties are all scalar (`string`, `int64`, `double`, `decimal`, `dateTime`, `boolean`, or `binary`). It won't replace an existing table or binding. For partial bindings, complex types, or multiple sources, author the tables and references directly as in [Sample 2](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/samples/Sample2_CreateOntologyWithDefinition.md).

Binding edits only the in-memory model. It doesn't inspect the source schema or publish changes. Fabric validates and completes the model when you call `ReplaceOntologyModelAsync`.

## Author namespaces, inheritance, and rules

You can author namespaces, reusable properties, entity inheritance, and business rules in memory before writing the model to Fabric:

```csharp
using Microsoft.Fabric.Ontology.Sdk.Models;

var model = new OntologyModel();
model.Namespaces.Add(OntologyNamespace.CreateDefault());
model.Namespaces.Add(new OntologyNamespace { Name = "urn:operations" });
model.ReusableProperties.Add(new OntologyReusableProperty
{
    Name = "Owner",
    Description = "The team responsible for this asset"
});

model.AddEntity(new OntologyEntity
{
    Name = "Asset",
    Properties =
    {
        new OntologyEntityProperty
        {
            Name = "Owner",
            DataType = "string",
            ReusableProperty = "Owner"
        }
    }
});

var pump = new OntologyEntity
{
    QualifiedName = new OntologyQualifiedName("urn:operations", "Pump"),
    BaseEntityType = "Asset"
};
pump.OverrideDescription("An industrial pump");
model.AddEntity(pump);

model.Rules.Add(new OntologyRule
{
    Name = "OwnerRequired",
    Statement = "Every pump must have a responsible team.",
    ReferencedEntities =
    {
        new OntologyRuleEntityReference
        {
            EntityQualifiedName = pump.QualifiedName,
            PropertyScope = "specific",
            Properties = { "Owner" }
        }
    }
});
```

## Diagnostics and logging

`OntologyClientOptions` inherits `Azure.Core.ClientOptions`, so you can capture HTTP request and response logs with `AzureEventSourceListener`. Add Fabric's `RequestId` and `x-ms-operation-id` response headers to `Diagnostics.LoggedHeaderNames` so correlation IDs appear unredacted alongside `x-ms-client-request-id`:

```csharp
using System.Diagnostics.Tracing;
using Azure;
using Azure.Core.Diagnostics;
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

using AzureEventSourceListener listener =
    AzureEventSourceListener.CreateConsoleLogger(EventLevel.Informational);

var options = new OntologyClientOptions();
options.Diagnostics.LoggedHeaderNames.Add("RequestId");
options.Diagnostics.LoggedHeaderNames.Add("x-ms-operation-id");

var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    new DefaultAzureCredential(),
    options);

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

try
{
    Response<OntologyModel> response =
        await client.GetOntologyModelAsync(workspaceId, ontologyId);

    Response raw = response.GetRawResponse();
    raw.Headers.TryGetValue("RequestId", out string? requestId);
    Console.WriteLine($"RequestId: {requestId}, ClientRequestId: {raw.ClientRequestId}");
}
catch (RequestFailedException ex)
{
    Response? raw = ex.GetRawResponse();
    string? requestId = ex.Data["requestId"] as string;
    if (requestId is null && raw is not null)
    {
        raw.Headers.TryGetValue("RequestId", out requestId);
    }

    Console.Error.WriteLine(
        $"Failed ({ex.Status} {ex.ErrorCode}): RequestId={requestId}, ClientRequestId={raw?.ClientRequestId}");
}
```

For long-running `ReplaceOntologyModelAsync` operations, `update.Id` also exposes `x-ms-operation-id`. Request and response bodies are not logged by default. For more runnable scenarios, see the [samples on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/samples).

## Contributing

See [`CONTRIBUTING.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CONTRIBUTING.md).

## Code of Conduct

This project has adopted the [Microsoft Open Source Code of Conduct](https://opensource.microsoft.com/codeofconduct/). For more information, see the [Code of Conduct FAQ](https://opensource.microsoft.com/codeofconduct/faq/), contact [opencode@microsoft.com](mailto:opencode@microsoft.com) with any additional questions or comments, or review [`CODE_OF_CONDUCT.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/CODE_OF_CONDUCT.md).

## Security

Please do not report security vulnerabilities through public GitHub issues. Instead, review the reporting instructions and policies in [`SECURITY.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/SECURITY.md) and [https://aka.ms/SECURITY.md](https://aka.ms/SECURITY.md).

## Data Collection

The software may collect information about you and your use of the software and send it to Microsoft. Microsoft may use this information to provide services and improve our products and services. You may turn off the telemetry as described in the repository. There are also some features in the software that may enable you and Microsoft to collect data from users of your applications. If you use these features, you must comply with applicable law, including providing appropriate notices to users of your applications together with a copy of Microsoft's privacy statement. Our privacy statement is located at https://go.microsoft.com/fwlink/?LinkID=824704. You can learn more about data collection and use in the help documentation and our privacy statement. Your use of the software operates as your consent to these practices.

To disable `User-Agent` telemetry on client requests, set `Diagnostics.IsTelemetryEnabled = false` on `OntologyClientOptions`:

```csharp
var options = new OntologyClientOptions();
options.Diagnostics.IsTelemetryEnabled = false;

var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    credential,
    options);
```

See [`PRIVACY.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/PRIVACY.md) for details.

## Trademarks

This project may contain trademarks or logos for projects, products, or services. Authorized use of Microsoft trademarks or logos is subject to and must follow [Microsoft's Trademark & Brand Guidelines](https://www.microsoft.com/en-us/legal/intellectualproperty/trademarks/usage/general). Use of Microsoft trademarks or logos in modified versions of this project must not cause confusion or imply Microsoft sponsorship. Any use of third-party trademarks or logos are subject to those third-party's policies.

## License

This project is licensed under the MIT License. See [`LICENSE` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/LICENSE).

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[ontology_docs]: https://learn.microsoft.com/fabric/iq/ontology/overview
[fabric_docs]: https://learn.microsoft.com/rest/api/fabric
