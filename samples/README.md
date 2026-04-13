# Samples

This directory contains usage samples for the Microsoft Fabric IQ Ontology SDK.

Samples follow the Azure SDK naming convention:

- `Sample1_HelloWorld.md` - basic CRUD flow with the synchronous client APIs
- `Sample1_HelloWorldAsync.md` - the same flow using asynchronous APIs
- `Sample2_CreateOntologyWithDefinition.md` - create an ontology with entities, relationships, and data bindings in a single request
- `Sample3_UpdateExistingOntology.md` - load an existing ontology, add a property, add a relationship type, and persist the changes
- `Sample4_ErrorHandling.md` - handle client-side and service-side failures with actionable diagnostics

## Available Samples

- [Sample1_HelloWorld.md](Sample1_HelloWorld.md) shows how to create a client, list ontologies, create an ontology, load its full definition, add an entity type, and persist the updated model.
- [Sample1_HelloWorldAsync.md](Sample1_HelloWorldAsync.md) shows the same lifecycle using `async`/`await` and the `*Async` methods.
- [Sample2_CreateOntologyWithDefinition.md](Sample2_CreateOntologyWithDefinition.md) shows how to build a richer ontology definition up front, including static and time-series bindings plus a relationship binding.
- [Sample3_UpdateExistingOntology.md](Sample3_UpdateExistingOntology.md) shows how to load an ontology, modify existing entity types, add a new relationship type, and save the full updated definition.
- [Sample4_ErrorHandling.md](Sample4_ErrorHandling.md) shows a practical try/catch pattern for `ArgumentNullException` and `Azure.RequestFailedException`.

## Notes

- Replace the example GUIDs with IDs from your own Fabric workspace and items.
- The SDK uses a mutable in-memory model. Load or create an ontology, modify the object graph, then persist it with `UpdateOntology()` or `UpdateOntologyAsync()`.
- Validation is performed by the Fabric service when you create or update the ontology.
