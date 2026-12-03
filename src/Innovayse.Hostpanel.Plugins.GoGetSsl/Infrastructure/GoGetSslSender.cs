using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer within the limits of
/// <see cref="GoGetSslLimits"/>, which <see cref="PluginHttp"/> keeps. An answer whose JSON is GoGetSSL's error envelope
/// (<c>"error": true</c>) is a clear refusal, classified from its documented <c>message</c> alone
/// (<see cref="GoGetSslErrors"/>). A rate limit, a server error, a redirect, an answer from another address, a body that
/// is not JSON, any other unsuccessful status, an answer that is too large or too slow, and a platform that cannot be
/// reached are thrown as a <see cref="GoGetSslApiException"/> without an inner exception. It logs the label of the call
/// and the HTTP status, never an address (which holds the auth key), a form or a body.
/// </summary>
internal sealed class GoGetSslSender
{
    /// <summary>The media type the plugin asks the API to answer in.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The client from the host's transport; the host owns its connection pool.</summary>
    private readonly HttpClient _client;

    /// <summary>Sends a request under a deadline and reads a body up to a limit.</summary>
    private readonly PluginHttp _http;

    /// <summary>Where the API answers.</summary>
    private readonly GoGetSslEndpoint _endpoint;

    /// <summary>Structured logger; it never receives an address, a form or a body.</summary>
    private readonly ILogger _logger;

    /// <summary>How much of an answer is read and for how long.</summary>
    private readonly GoGetSslLimits _limits;

    /// <summary>Initializes the sender.</summary>
    /// <param name="client">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public GoGetSslSender(HttpClient client, GoGetSslEndpoint endpoint, ILogger logger, GoGetSslLimits limits, TimeProvider time)
    {
        _client = client;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>Sends a call and reads the JSON it answers.</summary>
    /// <typeparam name="TWire">The shape of a successful answer.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear refusal.</returns>
    /// <exception cref="GoGetSslApiException">The answer leaves the outcome unknown.</exception>
    public async Task<GoGetSslResult<TWire>> SendAsync<TWire>(GoGetSslCall call, CancellationToken ct)
        where TWire : class
    {
        var exchange = await ExchangeAsync(call, ct);
        if (!exchange.IsAccepted(out var reply))
        {
            return GoGetSslResult<TWire>.Fail(exchange.Refusal);
        }

        return GoGetSslResult<TWire>.Accept(Read<TWire>(call, reply));
    }

    /// <summary>Reads the JSON of a successful answer.</summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call it answers.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The deserialized answer.</returns>
    /// <exception cref="GoGetSslApiException">The body is not the expected JSON.</exception>
    private static TWire Read<TWire>(GoGetSslCall call, GoGetSslReply reply)
        where TWire : class
    {
        try
        {
            return JsonSerializer.Deserialize<TWire>(reply.Text, GoGetSslJson.Options)
                ?? throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, call.Operation, reply.Status, "the answer is empty");
        }
        catch (JsonException)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, call.Operation, reply.Status, "the answer is not the expected JSON");
        }
    }

    /// <summary>Reads the error envelope of an answer, if the answer is one.</summary>
    /// <param name="text">The body.</param>
    /// <returns>The refusal, or <see langword="null"/> when the body is not an error envelope.</returns>
    /// <exception cref="JsonException">The body is not JSON.</exception>
    private static GoGetSslFailure? ReadError(string text)
    {
        using var document = JsonDocument.Parse(text);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var envelope = document.RootElement.Deserialize<GoGetSslErrorWire>(GoGetSslJson.Options);
        if (envelope is null || envelope.Error.ValueKind != JsonValueKind.True)
        {
            return null;
        }

        return GoGetSslErrors.Classify(GoGetSslWireValues.Text(envelope.Message));
    }

    /// <summary>Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.</summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    private static GoGetSslApiException Translate(GoGetSslCall call, HttpStatusCode? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Unexpected(call, status, "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Unexpected(call, status, "the answer did not come from the API's address");
            case PluginHttpFault.TimedOut:
                return new GoGetSslApiException(GoGetSslApiFailureKind.TimedOut, call.Operation, "the API did not answer within the deadline");
            case PluginHttpFault.Transport:
                return new GoGetSslApiException(GoGetSslApiFailureKind.Unreachable, call.Operation, "the API could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>Builds the exception of an answer that is not what the documentation describes.</summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static GoGetSslApiException Unexpected(GoGetSslCall call, HttpStatusCode? status, string problem)
    {
        return status is { } code
            ? new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, call.Operation, code, problem)
            : new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, call.Operation, problem);
    }

    /// <summary>Sends a call and reads the whole answer within the limits.</summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of a success, or a clear refusal.</returns>
    /// <exception cref="GoGetSslApiException">The answer leaves the outcome unknown.</exception>
    private async Task<GoGetSslResult<GoGetSslReply>> ExchangeAsync(GoGetSslCall call, CancellationToken ct)
    {
        using var message = BuildMessage(call);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            try
            {
                RequireApiAnswer(call, response);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                return Classify(call, response.StatusCode, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }
        }
    }

    /// <summary>Makes sure an answer is not a redirect and came from the API's own address.</summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="GoGetSslApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequireApiAnswer(GoGetSslCall call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw Unexpected(call, response.StatusCode, "the API answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>Classifies an answer that came from the API: a success, a clear refusal, or an outcome that is unknown.</summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The body.</param>
    /// <returns>The answer of a success, or a clear refusal.</returns>
    /// <exception cref="GoGetSslApiException">The answer is not a success and not a clear refusal.</exception>
    private GoGetSslResult<GoGetSslReply> Classify(GoGetSslCall call, HttpStatusCode status, string text)
    {
        if (status == HttpStatusCode.TooManyRequests)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.RateLimited, call.Operation, status, "rate limited");
        }

        if ((int)status >= (int)HttpStatusCode.InternalServerError)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.ServerError, call.Operation, status, "server error");
        }

        GoGetSslFailure? failure;
        try
        {
            failure = ReadError(text);
        }
        catch (JsonException)
        {
            throw Unexpected(call, status, "the answer is not JSON");
        }

        if (failure is { } refused)
        {
            _logger.LogWarning("GoGetSSL {Operation} was refused (HTTP {Status}, {Failure}).", call.Operation, (int)status, refused);
            return GoGetSslResult<GoGetSslReply>.Fail(refused);
        }

        if (!((int)status is >= 200 and < 300))
        {
            throw Unexpected(call, status, "unexpected answer");
        }

        return GoGetSslResult<GoGetSslReply>.Accept(new GoGetSslReply(status, text));
    }

    /// <summary>Builds the request of a call: its address with the query, and its form as URL encoded content.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(GoGetSslCall call)
    {
        var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, call.Query));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Form is { } form)
        {
            message.Content = new FormUrlEncodedContent(form);
        }

        return message;
    }
}
