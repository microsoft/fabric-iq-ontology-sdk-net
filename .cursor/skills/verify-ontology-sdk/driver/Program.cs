using System.Text.Json;
using System.Globalization;
using System.Text.RegularExpressions;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk;
using Microsoft.Fabric.Ontology.Sdk.Models;

const string tokenVariable = "FABRIC_VERIFY_ACCESS_TOKEN";

Dictionary<string, string> arguments = ParseArguments(args);
string token = Environment.GetEnvironmentVariable(tokenVariable)
    ?? throw new InvalidOperationException($"{tokenVariable} is missing.");
Uri endpoint = new(Required(arguments, "endpoint"));
Guid workspaceId = Guid.Parse(Required(arguments, "workspace"));
Guid ontologyId = Guid.Parse(Required(arguments, "ontology"));
string scenario = Required(arguments, "scenario");
string evidencePath = Required(arguments, "evidence");
bool existingItem = arguments.ContainsKey("existing");
bool allowExistingMutation = arguments.ContainsKey("allow-existing-mutation");
int timeoutSeconds = int.Parse(Required(arguments, "timeout"), CultureInfo.InvariantCulture);
using var operationCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));

if (scenario == "MeasureEnrichmentRoundTrip" && existingItem)
{
    throw new InvalidOperationException(
        "MeasureEnrichmentRoundTrip requires an item created and deleted by this run.");
}

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(evidencePath))!);

var capture = new RequestCapturePolicy();
var options = new OntologyClientOptions();
options.AddPolicy(capture, HttpPipelinePosition.PerCall);
var client = new OntologyClient(endpoint, new StaticTokenCredential(token), options);
OntologyModel? original = null;
bool restoreRequired = existingItem && scenario != "ExpandedRead";
bool restoreSucceeded = !restoreRequired;
var assertions = new Dictionary<string, bool>(StringComparer.Ordinal);
Exception? failure = null;

try
{
    Response<OntologyModel> initial = await client.GetOntologyModelAsync(
        workspaceId,
        ontologyId,
        operationCancellation.Token);
    assertions["expandedRead"] =
        capture.Entries.Any(entry =>
            entry.Method == "GET"
            && entry.Status is >= 200 and < 300
            && entry.Uri.EndsWith("__private/definition?expand=true", StringComparison.Ordinal));

    if (scenario == "ExpandedRead")
    {
        assertions["modelReturned"] = initial.Value is not null;
    }
    else
    {
        if (existingItem && !allowExistingMutation)
        {
            throw new InvalidOperationException(
                "Mutating an existing ontology requires --allow-existing-mutation.");
        }

        original = initial.Value.DeepClone();

        if (scenario == "UpdateReadback")
        {
            string marker = $"verify-sdk-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}";
            OntologyModel edit = initial.Value;
            edit.Description = marker;

            Operation<OntologyModel> operation = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                edit,
                operationCancellation.Token);
            Response<OntologyModel> final = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId,
                operationCancellation.Token);

            assertions["operationCompleted"] = operation.HasCompleted;
            assertions["operationValueIsReadback"] = !ReferenceEquals(operation.Value, edit);
            assertions["operationValueHasMarker"] = operation.Value.Description == marker;
            assertions["finalGetHasMarker"] = final.Value.Description == marker;
            assertions["updateFollowedByExpandedGet"] = HasPostFollowedByExpandedGet(capture.Entries);
        }
        else if (scenario == "MeasureEnrichmentRoundTrip")
        {
            string suffix = DateTimeOffset.UtcNow.ToString(
                "yyyyMMddHHmmssfff",
                CultureInfo.InvariantCulture);
            string tableName = $"VerifyTable{suffix}";
            string measureName = $"VerifyMeasure{suffix}";
            string synonym = $"VerifySynonym{suffix}";
            var table = new OntologyTable { Name = tableName };
            var measure = new OntologyMeasure { Name = measureName, Expression = "1" };
            table.Measures.Add(measure);
            initial.Value.Tables.Add(table);
            initial.Value.Metrics.Add(new OntologyEnrichmentMetric
            {
                BackingMeasure = new OntologyMeasureReference(table, measure),
                Synonyms = { synonym }
            });

            Operation<OntologyModel> operation = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                initial.Value,
                operationCancellation.Token);
            Response<OntologyModel> final = await client.GetOntologyModelAsync(
                workspaceId,
                ontologyId,
                operationCancellation.Token);

            assertions["operationCompleted"] = operation.HasCompleted;
            assertions["measureEnrichmentRoundTrip"] =
                HasMeasureAndEnrichment(operation.Value, tableName, measureName, synonym)
                && HasMeasureAndEnrichment(final.Value, tableName, measureName, synonym);
            assertions["updateFollowedByExpandedGet"] = HasPostFollowedByExpandedGet(capture.Entries);
        }
        else
        {
            throw new ArgumentException($"Unknown scenario '{scenario}'.");
        }
    }
}
catch (Exception ex)
{
    failure = ex;
}
finally
{
    if (restoreRequired && original is not null)
    {
        try
        {
            using var restoreCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            Operation<OntologyModel> restore = await client.UpdateOntologyModelAsync(
                WaitUntil.Completed,
                workspaceId,
                ontologyId,
                original,
                restoreCancellation.Token);
            restoreSucceeded = restore.HasCompleted;
        }
        catch (Exception restoreException)
        {
            restoreSucceeded = false;
            failure = failure is null
                ? restoreException
                : new AggregateException(failure, restoreException);
        }
    }

    assertions["restoreSucceeded"] = restoreSucceeded;
    bool passed = failure is null && assertions.Values.All(value => value);
    var evidence = new
    {
        schemaVersion = 1,
        timestampUtc = DateTimeOffset.UtcNow,
        endpoint = endpoint.GetLeftPart(UriPartial.Authority),
        workspaceId,
        ontologyId,
        scenario,
        existingItem,
        passed,
        assertions,
        requests = capture.Entries,
        error = failure is null ? null : new
        {
            type = failure.GetType().FullName,
            message = RedactText(failure.Message)
        }
    };

    await File.WriteAllTextAsync(
        evidencePath,
        JsonSerializer.Serialize(evidence, SerializationSettings.Indented));
}

if (failure is not null)
{
    Console.Error.WriteLine($"{failure.GetType().Name}: {RedactText(failure.Message)}");
    Environment.ExitCode = 1;
    return;
}

if (assertions.Values.Any(value => !value))
{
    Console.Error.WriteLine("One or more verification assertions failed.");
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine($"Scenario {scenario} passed. Evidence: {evidencePath}");

static bool HasPostFollowedByExpandedGet(IReadOnlyList<RequestEntry> entries)
{
    int postIndex = -1;
    for (int i = 0; i < entries.Count; i++)
    {
        if (entries[i].Method == "POST" && entries[i].Uri.Contains("__private/definition", StringComparison.Ordinal))
        {
            postIndex = i;
        }

        if (postIndex >= 0
            && i > postIndex
            && entries[i].Method == "GET"
            && entries[i].Uri.EndsWith("__private/definition?expand=true", StringComparison.Ordinal))
        {
            return true;
        }
    }

    return false;
}

static bool HasMeasureAndEnrichment(
    OntologyModel model,
    string tableName,
    string measureName,
    string synonym)
{
    OntologyTable? table = model.Tables.SingleOrDefault(candidate => candidate.Name == tableName);
    bool hasMeasure = table?.Measures.Any(
        measure => measure.Name == measureName && measure.Expression == "1") == true;
    bool hasEnrichment = model.Metrics.OfType<OntologyEnrichmentMetric>().Any(
        metric =>
            metric.BackingMeasure?.Table == tableName
            && metric.BackingMeasure.Measure == measureName
            && metric.Synonyms.Contains(synonym));
    return hasMeasure && hasEnrichment;
}

static Dictionary<string, string> ParseArguments(string[] values)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < values.Length; i++)
    {
        string current = values[i];
        if (!current.StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Unexpected argument '{current}'.");
        }

        string key = current[2..];
        if (key is "existing" or "allow-existing-mutation")
        {
            result[key] = "true";
            continue;
        }

        if (++i >= values.Length)
        {
            throw new ArgumentException($"Missing value for '{current}'.");
        }

        result[key] = values[i];
    }

    return result;
}

static string Required(IReadOnlyDictionary<string, string> values, string name) =>
    values.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new ArgumentException($"Missing --{name}.");

static string RedactText(string value) =>
    Redaction.QueryValue().Replace(
        value,
        match => string.Equals(match.Groups[2].Value, "expand", StringComparison.OrdinalIgnoreCase)
            && string.Equals(match.Groups[3].Value, "true", StringComparison.OrdinalIgnoreCase)
                ? match.Value
                : $"{match.Groups[1].Value}{match.Groups[2].Value}=[REDACTED]");

sealed class StaticTokenCredential : TokenCredential
{
    private readonly string _token;

    public StaticTokenCredential(string token) => _token = token;

    public override AccessToken GetToken(
        TokenRequestContext requestContext,
        CancellationToken cancellationToken) =>
        new(_token, DateTimeOffset.UtcNow.AddMinutes(30));

    public override ValueTask<AccessToken> GetTokenAsync(
        TokenRequestContext requestContext,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(GetToken(requestContext, cancellationToken));
}

sealed record RequestEntry(string Method, string Uri, int Status);

sealed class RequestCapturePolicy : HttpPipelinePolicy
{
    private readonly List<RequestEntry> _entries = new();

    public IReadOnlyList<RequestEntry> Entries => _entries;

    public override void Process(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
    {
        ProcessNext(message, pipeline);
        Record(message);
    }

    public override async ValueTask ProcessAsync(
        HttpMessage message,
        ReadOnlyMemory<HttpPipelinePolicy> pipeline)
    {
        await ProcessNextAsync(message, pipeline).ConfigureAwait(false);
        Record(message);
    }

    private void Record(HttpMessage message)
    {
        string uri = RedactUri(message.Request.Uri.ToUri());
        _entries.Add(new RequestEntry(message.Request.Method.ToString(), uri, message.Response.Status));
    }

    private static string RedactUri(Uri uri)
    {
        if (string.IsNullOrEmpty(uri.Query))
        {
            return uri.AbsoluteUri;
        }

        string query = string.Join(
            "&",
            uri.Query.TrimStart('?').Split('&').Select(part =>
            {
                int separator = part.IndexOf('=');
                string name = separator < 0 ? part : part[..separator];
                string value = separator < 0 ? string.Empty : part[(separator + 1)..];
                return string.Equals(name, "expand", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                        ? "expand=true"
                        : name + "=[REDACTED]";
            }));
        return uri.GetLeftPart(UriPartial.Path) + "?" + query;
    }
}

static class SerializationSettings
{
    internal static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
}

static partial class Redaction
{
    [GeneratedRegex(@"([?&])([^=&\s]+)=([^&\s]+)", RegexOptions.CultureInvariant)]
    internal static partial Regex QueryValue();
}
