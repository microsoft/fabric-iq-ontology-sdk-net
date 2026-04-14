# Samples

The following samples demonstrate common scenarios for the Microsoft Fabric IQ Ontology SDK for .NET.
Each sample is a self-contained C# snippet with an explanation of the key concepts it covers.

| Sample | Description |
|--------|-------------|
| [Hello World (sync)](samples/Sample1_HelloWorld.md) | List ontologies, create one, add an entity type, and persist — using the synchronous API. |
| [Hello World (async)](samples/Sample1_HelloWorldAsync.md) | Same workflow as Hello World but using the `async`/`await` API. |
| [Create Ontology with Definition](samples/Sample2_CreateOntologyWithDefinition.md) | Bootstrap a full ontology — entity types, relationship types, and data bindings — in a single `CreateOntologyAsync` call. |
| [Update Existing Ontology](samples/Sample3_UpdateExistingOntology.md) | Load an existing ontology, inspect its current model, add new definitions, and persist changes. |
| [Error Handling](samples/Sample4_ErrorHandling.md) | Handle client-side parameter errors and service-side `RequestFailedException` responses. |
