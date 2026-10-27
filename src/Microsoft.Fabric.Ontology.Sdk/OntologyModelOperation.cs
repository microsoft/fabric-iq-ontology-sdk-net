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
    private Uri? _resultUri;
    private Uri? _pollUri;
    private Response _response;
    private OntologyModel? _value;
    private RequestFailedException? _failure;
    private bool _hasCompleted;
    private readonly bool _disposeCurrentResponseOnProtocolError;

    internal OntologyModelOperation(
        HttpPipeline pipeline,
        Uri requestUri,
        Response initialResponse,
        bool disposeCurrentResponseOnProtocolError)
    {
        _pipeline = pipeline;
        _response = initialResponse;
        _disposeCurrentResponseOnProtocolError = disposeCurrentResponseOnProtocolError;

        if (initialResponse.Status == 200)
        {
            Id = string.Empty;
            try
            {
                Complete(initialResponse);
            }
            catch (JsonException error)
            {
                throw CreateResultFailure(error);
            }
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

        if (_resultUri is not null)
        {
            ReadResult(cancellationToken);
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

        if (_resultUri is not null)
        {
            await ReadResultAsync(cancellationToken).ConfigureAwait(false);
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
            _resultUri = GetResultUri(response);
            _pollUri = null;
            ReadResult(cancellationToken);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        DisposeCurrentResponseOnProtocolError();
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
            _resultUri = GetResultUri(response);
            _pollUri = null;
            await ReadResultAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw CompleteWithFailure(response, status, code, message, requestId);
        }

        DisposeCurrentResponseOnProtocolError();
        throw new RequestFailedException(
            response.Status,
            "The operation status response contained an unknown status.");
    }

    private void Complete(Response response)
    {
        try
        {
            _value = ValidateModelResponse(response);
            _hasCompleted = true;
            _pollUri = null;
        }
        catch
        {
            DisposeCurrentResponseOnProtocolError();
            throw;
        }
    }

    private void ReplaceResponse(Response response)
    {
        if (ReferenceEquals(_response, response))
        {
            return;
        }

        _response.Dispose();
        _response = response;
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
            message ?? "The ontology model operation " + status + ".",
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

    private Request CreateGetRequest(Uri? uri)
    {
        Request request = _pipeline.CreateRequest();
        request.Method = RequestMethod.Get;
        request.Uri.Reset(uri!);
        return request;
    }

    private void ReadResult(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using Request request = CreateGetRequest(_resultUri);
            Response response = _pipeline.SendRequest(request, cancellationToken);
            CompleteResult(response);
        }
        catch (RequestFailedException error)
        {
            throw CreateResultFailure(error);
        }
        catch (JsonException error)
        {
            throw CreateResultFailure(error);
        }
        catch (OperationCanceledException error)
        {
            DisposeCurrentResponseOnProtocolError();
            throw MarkCommitted(new OperationCanceledException(ResultFailureMessage, error, error.CancellationToken));
        }
    }

    private async ValueTask ReadResultAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using Request request = CreateGetRequest(_resultUri);
            Response response = await _pipeline.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
            CompleteResult(response);
        }
        catch (RequestFailedException error)
        {
            throw CreateResultFailure(error);
        }
        catch (JsonException error)
        {
            throw CreateResultFailure(error);
        }
        catch (OperationCanceledException error)
        {
            DisposeCurrentResponseOnProtocolError();
            throw MarkCommitted(new OperationCanceledException(ResultFailureMessage, error, error.CancellationToken));
        }
    }

    private void CompleteResult(Response response)
    {
        ReplaceResponse(response);
        OntologyClient.ThrowIfError(response);
        if (response.Status != 200)
        {
            throw OntologyClient.CreateRequestFailedException(
                response,
                code: null,
                message: "The committed ontology model result returned unexpected status "
                    + response.Status.ToString(CultureInfo.InvariantCulture) + "; expected 200.",
                requestId: null);
        }
        Complete(response);
    }

    private const string ResultFailureMessage =
        "The ontology model write succeeded, but its committed model result could not be read. "
        + "The write was not rolled back. Do not repeat the write. "
        + "For a long-running operation, retry retrieving its result.";

    private RequestFailedException CreateResultFailure(RequestFailedException error)
    {
        string message = ResultFailureMessage + Environment.NewLine + error.Message;
        Response? response = error.GetRawResponse();
        if (response is null)
        {
            DisposeCurrentResponseOnProtocolError();
        }
        return MarkCommitted(response is null
            ? new RequestFailedException(error.Status, message, error.ErrorCode, error)
            : OntologyClient.CreateRequestFailedException(
                response, error.ErrorCode, message, error.Data["requestId"] as string, error));
    }

    private static JsonException CreateResultFailure(JsonException error) =>
        MarkCommitted(new JsonException(
            ResultFailureMessage + Environment.NewLine + error.Message,
            error.Path, error.LineNumber, error.BytePositionInLine, error));

    private static T MarkCommitted<T>(T error) where T : Exception
    {
        error.Data["OntologyModelWriteCommitted"] = true;
        return error;
    }

    private Uri GetResultUri(Response response)
    {
        if (response.Headers.TryGetValue("Location", out string? location)
            && Uri.TryCreate(location, UriKind.RelativeOrAbsolute, out Uri? parsedLocation))
        {
            Uri resultUri = parsedLocation.IsAbsoluteUri ? parsedLocation : new Uri(_pollUri!, parsedLocation);
            if (resultUri != _pollUri)
            {
                return resultUri;
            }
        }

        var builder = new UriBuilder(_pollUri!);
        builder.Path = builder.Path.TrimEnd('/') + "/result";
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
            DisposeCurrentResponseOnProtocolError();
            throw;
        }
    }

    private void DisposeCurrentResponseOnProtocolError()
    {
        if (_disposeCurrentResponseOnProtocolError)
        {
            _response.Dispose();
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
