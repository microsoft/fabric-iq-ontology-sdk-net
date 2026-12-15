# Privacy

## Data Collection

The software may collect information about you and your use of the software and send it to Microsoft. Microsoft may use this information to provide services and improve our products and services. You may turn off the telemetry as described in the repository. There are also some features in the software that may enable you and Microsoft to collect data from users of your applications. If you use these features, you must comply with applicable law, including providing appropriate notices to users of your applications together with a copy of Microsoft's privacy statement. Our privacy statement is located at https://go.microsoft.com/fwlink/?LinkID=824704. You can learn more about data collection and use in the help documentation and our privacy statement. Your use of the software operates as your consent to these practices.

## Telemetry Configuration

By default, `OntologyClient` identifies `Microsoft.Fabric.Ontology.Sdk`, its package version, and standard runtime and platform information in the HTTP `User-Agent` header on requests sent to Microsoft Fabric. To disable this telemetry header, set `OntologyClientOptions.Diagnostics.IsTelemetryEnabled = false` when constructing the client:

```csharp
var options = new OntologyClientOptions();
options.Diagnostics.IsTelemetryEnabled = false;

var client = new OntologyClient(endpoint, credential, options);
```

For additional client diagnostics details, see [`README.md` on GitHub](https://github.com/microsoft/fabric-iq-ontology-sdk-net/blob/main/README.md#diagnostics-and-logging).
