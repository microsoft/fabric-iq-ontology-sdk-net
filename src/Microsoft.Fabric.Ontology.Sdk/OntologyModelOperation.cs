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
    private readonly bool _ownsIntermediateResponses;

    internal OntologyModelOperation(
        HttpPipeline pipeline,
        Uri requestUri,
        Uri expandedDefinitionUri,
        Response initialResponse,
        bool ownsIntermediateResponses)
    {
        _pipeline = pipeline;
        _expandedDefinitionUri = expandedDefinitionUri;
        _response = initialResponse;
        _ownsIntermediateResponses = ownsIntermediateResponses;

        if (initialResponse.Status is 200 or 201)
        {
            Id = string.Empty;
            return;
        }

        if (initialResponse.Status != 202)
        {
            throw new RequestFailedException(initialResponse);
        }

        try
        {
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
        catch
        {
            initialResponse.Dispose();
            throw;
        }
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

        using Request request = CreateGetRequest(_pollUri);
        Response response = _pipeline.SendRequest(request, cancellationToken);
        ProcessPollResponse(response, cancellationToken);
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

        using Request request = CreateGetRequest(_pollUri);
        Response response = await _pipeline.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
        await ProcessPollResponseAsync(response, cancellationToken).ConfigureAwait(false);
        return _response;
    }

    private void ProcessPollResponse(Response response, CancellationToken cancellationToken)
    {
        ReplaceResponse(response);
        OntologyClient.ThrowIfError(response);
        if (response.Status == 202)
        {
            UpdatePollUri(response);
            return;
        }

        if (response.Status != 200)
        {
            throw new RequestFailedException(response);
        }

        (string status, string? code, string? message, string? requestId) = ReadOperationStatusOwned(response);
        if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "NotStarted", StringComparison.OrdinalIgnoreCase))
        {
            UpdatePollUri(response);
            return;
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            using Request resultRequest = CreateGetRequest(GetResultUri(response));
            Response resultResponse = _pipeline.SendRequest(resultRequest, cancellationToken);
            ValidateTransientResult(resultResponse);
            _pollUri = null;
            CompleteFromExpandedRead(cancellationToken);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        DisposeOwnedResponse();
        throw new RequestFailedException(
            response.Status,
            "The operation status response contained an unknown status.");
    }

    private async ValueTask ProcessPollResponseAsync(
        Response response,
        CancellationToken cancellationToken)
    {
        ReplaceResponse(response);
        OntologyClient.ThrowIfError(response);
        if (response.Status == 202)
        {
            UpdatePollUri(response);
            return;
        }

        if (response.Status != 200)
        {
            throw new RequestFailedException(response);
        }

        (string status, string? code, string? message, string? requestId) = ReadOperationStatusOwned(response);
        if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "NotStarted", StringComparison.OrdinalIgnoreCase))
        {
            UpdatePollUri(response);
            return;
        }

        if (string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase))
        {
            using Request resultRequest = CreateGetRequest(GetResultUri(response));
            Response resultResponse =
                await _pipeline.SendRequestAsync(resultRequest, cancellationToken).ConfigureAwait(false);
            ValidateTransientResult(resultResponse);
            _pollUri = null;
            await CompleteFromExpandedReadAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        DisposeOwnedResponse();
        throw new RequestFailedException(
            response.Status,
            "The operation status response contained an unknown status.");
    }

    private void CompleteFromExpandedRead(CancellationToken cancellationToken)
    {
        bool responseReplaced = false;
        try
        {
            using Request request = CreateGetRequest(_expandedDefinitionUri);
            Response response = _pipeline.SendRequest(request, cancellationToken);
            ReplaceResponse(response);
            responseReplaced = true;
            OntologyClient.ThrowIfError(response);
            Complete(response);
        }
        catch (RequestFailedException) when (responseReplaced)
        {
            throw;
        }
        catch
        {
            DisposeOwnedResponse();
            throw;
        }
    }

    private async ValueTask CompleteFromExpandedReadAsync(CancellationToken cancellationToken)
    {
        bool responseReplaced = false;
        try
        {
            using Request request = CreateGetRequest(_expandedDefinitionUri);
            Response response = await _pipeline.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
            ReplaceResponse(response);
            responseReplaced = true;
            OntologyClient.ThrowIfError(response);
            Complete(response);
        }
        catch (RequestFailedException) when (responseReplaced)
        {
            throw;
        }
        catch
        {
            DisposeOwnedResponse();
            throw;
        }
    }

    private void Complete(Response response)
    {
        ReplaceResponse(response);
        _value = ValidateModelResponse(response);
        _hasCompleted = true;
    }

    private void ReplaceResponse(Response response)
    {
        if (ReferenceEquals(_response, response))
        {
            return;
        }

        if (_ownsIntermediateResponses)
        {
            _response.Dispose();
        }

        _response = response;
    }

    private void DisposeOwnedResponse()
    {
        if (!_ownsIntermediateResponses)
        {
            return;
        }

        _response.Dispose();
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

    private void ValidateTransientResult(Response response)
    {
        try
        {
            OntologyClient.ThrowIfError(response);
            ValidateModelResponse(response);
        }
        catch (RequestFailedException)
        {
            DisposeOwnedResponse();
            throw;
        }
        catch
        {
            response.Dispose();
            DisposeOwnedResponse();
            throw;
        }

        response.Dispose();
    }

    private Request CreateGetRequest(Uri? uri)
    {
        Request request = _pipeline.CreateRequest();
        request.Method = RequestMethod.Get;
        request.Uri.Reset(uri!);
        return request;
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

    private (string Status, string? Code, string? Message, string? RequestId) ReadOperationStatusOwned(
        Response response)
    {
        try
        {
            return ReadOperationStatus(response);
        }
        catch
        {
            DisposeOwnedResponse();
            throw;
        }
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
