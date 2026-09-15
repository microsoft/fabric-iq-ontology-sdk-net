# Microsoft Fabric IQ Ontology SDK for .NET

The Microsoft Fabric IQ Ontology SDK for .NET reads and updates TMSL++ definitions for existing Ontology items:

- `OntologyModel` is the editable TMSL++ document.
- `OntologyModelSerializer` reads and writes TMSL++ JSON without calling Fabric.

Use the Microsoft Fabric REST API or `Microsoft.Fabric.Api` to create, list, or delete Ontology items.

[Source code][source] | [Package][package] | [Microsoft Fabric documentation][fabric_docs]

> [!IMPORTANT]
> The definition transport currently targets the workload's `__private/definition` preview route. Do not treat this package as a public definition API release until the matching Fabric Public API contract is approved.

## Install

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
dotnet add package Azure.Identity
```

The SDK targets .NET Standard 2.0 and accepts any `Azure.Core.TokenCredential`.
The second package supplies `DefaultAzureCredential` for the example below.

```csharp
using Azure.Identity;
using Microsoft.Fabric.Ontology.Sdk;

var credential = new DefaultAzureCredential();
var client = new OntologyClient(
    new Uri("https://api.fabric.microsoft.com"),
    credential);
```

## Read, edit, and replace a definition

```csharp
using Azure;
using Microsoft.Fabric.Ontology.Sdk.Models;

Guid workspaceId = Guid.Parse("<workspace-id>");
Guid ontologyId = Guid.Parse("<ontology-id>");

Response<OntologyModel> response =
    await client.GetOntologyModelAsync(workspaceId, ontologyId);

OntologyModel model = response.Value;
model.Entities.Single(entity => entity.Name == "Pump").Description = "Industrial pump";

Operation<OntologyModel> update = await client.UpdateOntologyModelAsync(
    WaitUntil.Completed,
    workspaceId,
    ontologyId,
    model);

OntologyModel committed = update.Value;
```

The update replaces the whole document. Use the returned canonical model for the next edit because the service may assign IDs, lineage tags, or other canonical values.

Use `expand=true` when projected concepts must be materialized:

```csharp
Response<OntologyModel> expanded = await client.GetOntologyModelAsync(
    workspaceId,
    ontologyId,
    new GetOntologyModelOptions { Expand = true });
```

## Compatibility behavior

The model is backed by the original JSON tree. Editing a known property changes its original JSON object, so unrelated unknown properties and unknown collection entries survive serialization. Service-defined string values remain open rather than closed C# enums.

The SDK accepts documents with no `compatibilityLevel` and classic semantic-model levels at or above `OntologyModelSerializer.MinimumSupportedCompatibilityLevel`, currently `1700`. TMSL++ ontology constructs require `OntologyModelSerializer.OntologyPreviewCompatibilityLevel`, currently `1000000`. New models use the preview level. A deserialized document also moves to the preview level when you add ontology entities or entity relationships. The SDK rejects older integer levels with `NotSupportedException` and a present non-integer level with `JsonException`.

The SDK does not depend on or package TOM, TMDL, Microsoft.AnalysisServices, or the Analysis Services runtime. Fabric owns projection, completion, minimization, opinionated linting, authoritative semantic validation, and canonical persistence. The SDK checks the JSON root, compatibility level, and required unique entity names while parsing.

The current contract does not expose ETags or `If-Match`. The SDK does not automatically retry a whole-document POST, but two independent readers can still overwrite each other's changes.

Azure.Core diagnostics do not log request or response bodies by default. If you set
`OntologyClientOptions.Diagnostics.IsLoggingContentEnabled` to `true`, definition JSON can appear
in diagnostic logs. Enable content logging only when the log destination is approved for ontology data.

## Offline serialization

```csharp
OntologyModel model = OntologyModelSerializer.Deserialize(json);
model.Tables.Single(table => table.Name == "Sales").Name = "Orders";
string updatedJson = OntologyModelSerializer.Serialize(model);
```

`Deserialize` also accepts a stream, UTF-8 `byte[]`, `JsonDocument`, `JsonElement`, or `JsonObject`. The serializer clones JSON inputs so later model edits do not change caller-owned JSON. `SerializeToUtf8Bytes` and `SerializeToJsonObject` return owned outputs.

Normal serialization preserves the source document's property and array order. `SerializeNormalized` is an explicit JSON normalization helper that sorts object properties ordinally while preserving arrays and values; it is not the service's canonical TMSL++ form. `OntologyModel.JsonStructurallyEquals` compares that normalized JSON and treats array order, number representation, explicit nulls, and unknown content as significant. True TMSL++ semantic equality remains blocked on approved schema and canonicalization rules. `DeepClone` copies the complete document, including lineage tags and unknown content.

Use `OntologyQualifiedName` for entity, entity-property, and entity-relationship names and typed references. It keeps namespace and display name separate while encoding only `#` and `%` in the wire `name`. New `OntologyEntity` and `OntologyEntityProperty` instances mint one stable offline lineage tag as required by the SDK model contract. Fabric still owns lineage completion, normalization, and canonical persistence. New relationships do not mint a tag.

`Namespace` and `DisplayName` are server-derived projections. Setting `QualifiedName` writes only the composite `name` accepted by the service. Property column bindings use `backingConfiguration.type` and `backingConfiguration.valueColumn`; relationship bindings use `backingConfiguration.type` and `backingConfiguration.relationship`:

```csharp
var property = new OntologyEntityProperty
{
    QualifiedName = new OntologyQualifiedName("default", "Id"),
    DataType = "int64",
    BackingColumn = new OntologyColumnReference { Table = "Orders", Column = "Id" }
};

var relationship = new OntologyEntityRelationship
{
    QualifiedName = new OntologyQualifiedName("sales", "PlacedBy"),
    BackingConfiguration = new OntologyEntityRelationshipBackingConfiguration
    {
        Type = "relationship",
        Relationship = "OrderCustomer"
    }
};
```

See [samples](samples/README.md) for model updates, expanded reads, and error handling.
See [TMSL++ schema coverage](docs/schema-coverage.md) for typed concepts,
lossless passthrough behavior, and intentional deferrals.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

This project is licensed under the MIT License.

[source]: https://github.com/microsoft/fabric-iq-ontology-sdk-net/tree/main/src/Microsoft.Fabric.Ontology.Sdk
[package]: https://www.nuget.org/packages/Microsoft.Fabric.Ontology.Sdk
[fabric_docs]: https://learn.microsoft.com/rest/api/fabric
