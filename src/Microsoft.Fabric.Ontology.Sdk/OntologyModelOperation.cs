// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Fabric.Ontology.Sdk.Models;

namespace Microsoft.Fabric.Ontology.Sdk;

internal sealed class OntologyModelOperation : Operation<OntologyModel>
{
    private readonly HttpPipeline _pipeline;
    private readonly Uri _expandedDefinitionUri;
    private Uri? _pollUri;
    private Response _response;
    private OntologyModel? _value;
    private RequestFailedException? _failure;
    private bool _hasCompleted;

    internal OntologyModelOperation(
        HttpPipeline pipeline,
        Uri requestUri,
        Uri expandedDefinitionUri,
        Response initialResponse)
    {
        _pipeline = pipeline;
        _expandedDefinitionUri = expandedDefinitionUri;
        _response = initialResponse;

        if (initialResponse.Status is 200 or 201)
        {
            ValidateModelResponse(initialResponse);
            Id = string.Empty;
            return;
        }

        if (initialResponse.Status != 202)
        {
            throw new RequestFailedException(initialResponse);
        }

        Id = GetRequiredHeader(initialResponse, "x-ms-operation-id");
        string location = GetRequiredHeader(initialResponse, "Location");
        ValidateRetryAfter(initialResponse);
        if (!Uri.TryCreate(location, UriKind.RelativeOrAbsolute, out Uri? parsedLocation))
        {
            throw new RequestFailedException(
                initialResponse.Status,
                "The 202 response contained an invalid Location header.");
        }

        _pollUri = parsedLocation.IsAbsoluteUri ? parsedLocation : new Uri(requestUri, parsedLocation);
    }

    public override string Id { get; }

    public override OntologyModel Value
    {
        get
        {
            if (_failure is not null)
            {
                throw _failure;
            }

            return HasValue
                ? _value!
                : throw new InvalidOperationException("The operation has not completed successfully.");
        }
    }

    public override bool HasValue => _value is not null;

    public override bool HasCompleted => _hasCompleted;

    public override Response GetRawResponse() => _response;

    public override Response UpdateStatus(CancellationToken cancellationToken = default)
    {
        if (HasCompleted)
        {
            return _response;
        }

        if (_pollUri is null)
        {
            CompleteFromExpandedRead(cancellationToken);
            return _response;
        }

        HttpMessage message = CreatePollMessage();
        _pipeline.Send(message, cancellationToken);
        ProcessPollResponse(message.Response, cancellationToken);
        return _response;
    }

    public override async ValueTask<Response> UpdateStatusAsync(CancellationToken cancellationToken = default)
    {
        if (HasCompleted)
        {
            return _response;
        }

        if (_pollUri is null)
        {
            await CompleteFromExpandedReadAsync(cancellationToken).ConfigureAwait(false);
            return _response;
        }

        HttpMessage message = CreatePollMessage();
        await _pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
        await ProcessPollResponseAsync(message.Response, cancellationToken).ConfigureAwait(false);
        return _response;
    }

    private HttpMessage CreatePollMessage()
    {
        HttpMessage message = _pipeline.CreateMessage();
        message.Request.Method = RequestMethod.Get;
        message.Request.Uri.Reset(_pollUri!);
        return message;
    }

    private void ProcessPollResponse(Response response, CancellationToken cancellationToken)
    {
        OntologyClient.ThrowIfError(response);
        _response = response;
        if (response.Status == 202)
        {
            UpdatePollUri(response);
            return;
        }

        if (response.Status != 200)
        {
            throw new RequestFailedException(response);
        }

        (string status, string? code, string? message, string? requestId) = ReadOperationStatus(response);
        if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "NotStarted", StringComparison.OrdinalIgnoreCase))
        {
            UpdatePollUri(response);
            return;
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            HttpMessage resultMessage = CreateGetMessage(GetResultUri(response));
            _pipeline.Send(resultMessage, cancellationToken);
            OntologyClient.ThrowIfError(resultMessage.Response);
            ValidateModelResponse(resultMessage.Response);
            _pollUri = null;
            CompleteFromExpandedRead(cancellationToken);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        throw new RequestFailedException(
            response.Status,
            "The operation status response contained an unknown status.");
    }

    private async ValueTask ProcessPollResponseAsync(
        Response response,
        CancellationToken cancellationToken)
    {
        OntologyClient.ThrowIfError(response);
        _response = response;
        if (response.Status == 202)
        {
            UpdatePollUri(response);
            return;
        }

        if (response.Status != 200)
        {
            throw new RequestFailedException(response);
        }

        (string status, string? code, string? message, string? requestId) = ReadOperationStatus(response);
        if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "NotStarted", StringComparison.OrdinalIgnoreCase))
        {
            UpdatePollUri(response);
            return;
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            HttpMessage resultMessage = CreateGetMessage(GetResultUri(response));
            await _pipeline.SendAsync(resultMessage, cancellationToken).ConfigureAwait(false);
            OntologyClient.ThrowIfError(resultMessage.Response);
            ValidateModelResponse(resultMessage.Response);
            _pollUri = null;
            await CompleteFromExpandedReadAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        throw new RequestFailedException(
            response.Status,
            "The operation status response contained an unknown status.");
    }

    private void CompleteFromExpandedRead(CancellationToken cancellationToken)
    {
        HttpMessage message = CreateGetMessage(_expandedDefinitionUri);
        _pipeline.Send(message, cancellationToken);
        OntologyClient.ThrowIfError(message.Response);
        Complete(message.Response);
    }

    private async ValueTask CompleteFromExpandedReadAsync(CancellationToken cancellationToken)
    {
        HttpMessage message = CreateGetMessage(_expandedDefinitionUri);
        await _pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
        OntologyClient.ThrowIfError(message.Response);
        Complete(message.Response);
    }

    private void Complete(Response response)
    {
        _value = ValidateModelResponse(response);
        _response = response;
        _hasCompleted = true;
    }

    private RequestFailedException CompleteWithFailure(
        Response response,
        string status,
        string? code,
        string? message,
        string? requestId)
    {
        _hasCompleted = true;
        _failure = OntologyClient.CreateRequestFailedException(
            response,
            code,
            message ?? "The ontology definition operation " + status + ".",
            requestId);
        return _failure;
    }

    private static OntologyModel ValidateModelResponse(Response response)
    {
        if (response.ContentStream is null)
        {
            throw new JsonException("The committed ontology response did not contain a JSON document.");
        }

        return OntologyModelSerializer.Deserialize(response.ContentStream);
    }

    private HttpMessage CreateGetMessage(Uri uri)
    {
        HttpMessage message = _pipeline.CreateMessage();
        message.Request.Method = RequestMethod.Get;
        message.Request.Uri.Reset(uri);
        return message;
    }

    private Uri GetResultUri(Response statusResponse)
    {
        if (statusResponse.Headers.TryGetValue("Location", out string? location)
            && Uri.TryCreate(location, UriKind.RelativeOrAbsolute, out Uri? parsedLocation))
        {
            return parsedLocation.IsAbsoluteUri
                ? parsedLocation
                : new Uri(_pollUri!, parsedLocation);
        }

        Uri pollUri = _pollUri!;
        var builder = new UriBuilder(pollUri)
        {
            Path = pollUri.AbsolutePath.TrimEnd('/') + "/result"
        };
        return builder.Uri;
    }

    private void UpdatePollUri(Response response)
    {
        if (response.Headers.TryGetValue("Location", out string? location)
            && Uri.TryCreate(location, UriKind.RelativeOrAbsolute, out Uri? parsedLocation))
        {
            _pollUri = parsedLocation.IsAbsoluteUri ? parsedLocation : new Uri(_pollUri!, parsedLocation);
        }
    }

    private static (string Status, string? Code, string? Message, string? RequestId) ReadOperationStatus(
        Response response)
    {
        if (response.ContentStream is null)
        {
            throw new JsonException("The operation status response did not contain JSON.");
        }

        JsonNode? node = JsonNode.Parse(response.Content.ToMemory().Span);
        if (node is JsonObject statusObject
            && statusObject["status"] is JsonValue value
            && value.TryGetValue(out string? status)
            && !string.IsNullOrWhiteSpace(status))
        {
            string? code = null;
            string? message = null;
            string? requestId = null;
            if (statusObject["error"] is JsonObject error)
            {
                code = TryGetString(error, "errorCode") ?? TryGetString(error, "code");
                message = TryGetString(error, "message");
                requestId = TryGetString(error, "requestId");
            }

            requestId ??= TryGetString(statusObject, "requestId");
            return (status, code, message, requestId);
        }

        throw new JsonException("The operation status response did not contain a status.");
    }

    private static string? TryGetString(JsonObject value, string propertyName)
    {
        return value[propertyName] is JsonValue property
            && property.TryGetValue(out string? result)
            ? result
            : null;
    }

    private static string GetRequiredHeader(Response response, string name)
    {
        if (response.Headers.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        throw new RequestFailedException(
            response.Status,
            "The 202 response did not contain the required " + name + " header.");
    }

    private static void ValidateRetryAfter(Response response)
    {
        string value = GetRequiredHeader(response, "Retry-After");
        bool validSeconds = int.TryParse(
            value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out int seconds) && seconds >= 0;
        bool validDate = DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out _);
        if (!validSeconds && !validDate)
        {
            throw new RequestFailedException(
                response.Status,
                "The 202 response contained an invalid Retry-After header.");
        }
    }
}
