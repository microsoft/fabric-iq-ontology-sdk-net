# Samples

The samples use `DefaultAzureCredential`. Add both packages to the application
that hosts the sample code:

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
dotnet add package Azure.Identity
```

- [Synchronous definition update](Sample1_HelloWorld.md)
- [Asynchronous definition update](Sample1_HelloWorldAsync.md)
- [Author and write a definition](Sample2_CreateOntologyWithDefinition.md)
- [Update an existing model](Sample3_UpdateExistingOntology.md)
- [Error handling](Sample4_ErrorHandling.md)

The definition API is staged under `__private/definition` while its Fabric Public API contract is under review. The samples use the SDK abstraction and do not call that route directly.
