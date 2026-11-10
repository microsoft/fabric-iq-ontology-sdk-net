# Samples

The samples use `DefaultAzureCredential`. Add both packages to the application
that hosts the sample code:

```dotnetcli
dotnet add package Microsoft.Fabric.Ontology.Sdk --prerelease
dotnet add package Azure.Identity
```

- [Synchronous model update](Sample1_HelloWorld.md)
- [Asynchronous model update](Sample1_HelloWorldAsync.md)
- [Author and write a model](Sample2_CreateOntologyWithDefinition.md)
- [Update an existing model](Sample3_UpdateExistingOntology.md)
- [Error handling](Sample4_ErrorHandling.md)

Use one `OntologyClient` for both parts of the workflow. Item lifecycle calls use
the generated Fabric SDK and its `v1` item routes. Model reads and
updates use the public Ontology `/model` resource.

Model operations require a Gen2 ontology with the public model API and Expanded
projection enabled. Every SDK model read requests Expanded. Successful updates
return the committed Expanded model in `Operation.Value`, ready for the next edit.
The result represents that write's version, not a later independent read.
