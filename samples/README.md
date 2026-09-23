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

Use one `OntologyClient` for both parts of the workflow. Item lifecycle calls use
the generated Fabric SDK and its `v1` item routes. Ontology item lifecycle and
definition operations are preview APIs. Definition reads and updates use an
additional private preview operation.
