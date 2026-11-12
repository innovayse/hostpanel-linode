using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer, within the limits of
/// <see cref="LinodeLimits"/>, which <see cref="PluginHttp"/> keeps: a deadline for the headers and again for the body,
/// and a size for the body. A success is the JSON the caller asked for. An error answer is decided from its HTTP
/// status and the shape of its body (<see cref="LinodeErrors.Classify"/>): a clear, final refusal comes back as a
/// failure, everything else (a rate limit, a server error, any client error that is not a clear refusal, a 400 included
/// unless the call names its meaning, a redirect, an answer from another address, a body that is not the platform's
/// JSON, an answer that is too large or too slow, a platform that cannot be reached) is thrown as a
/// <see cref="LinodeApiException"/> that has a kind and no inner exception, because the message of a transport fault
/// holds the host and the port. It logs the label of the call and the HTTP status, and nothing the platform said.
/// </summary>
internal sealed class LinodeSender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in and sends.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the token the requests are signed with.
    /// </summary>
    private readonly LinodeEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives the token, a label or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly LinodeLimits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the token to sign with.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public LinodeSender(
        HttpClient http,
        LinodeEndpoint endpoint,
        ILogger logger,
        LinodeLimits limits,
        TimeProvider time)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call whose answer carries nothing the caller needs.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or a clear, final refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<LinodeResult> SendAsync(LinodeCall call, CancellationToken ct)
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure ? LinodeResult.Fail(failure) : LinodeResult.Accept();
    }

    /// <summary>
    /// Sends a call and reads the JSON it answers.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or a clear, final refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<LinodeResult<TWire>> SendAsync<TWire>(LinodeCall call, CancellationToken ct)
        where TWire : class
    {
        var exchange = await ExchangeAsync(call, ct);
        return exchange.Failure is { } failure
            ? LinodeResult<TWire>.Fail(failure)
            : LinodeResult<TWire>.Accept(Read<TWire>(call, exchange.Value));
    }

    /// <summary>
    /// Reads the errors a body lists.
    /// </summary>
    /// <param name="text">The body, which may be anything: a proxy can answer in its own words.</param>
    /// <returns>
    /// Every error with its reason and field, or <see langword="null"/> when the body is not the platform's error
    /// shape.
    /// </returns>
    private static List<LinodeErrorEntry>? ReadErrors(string text)
    {
        try
        {
            var errors = JsonSerializer.Deserialize<LinodeErrorWire>(text, LinodeJson.Options)?.Errors;
            if (errors is null)
            {
                return null;
            }

            var entries = new List<LinodeErrorEntry>();
            foreach (var error in errors)
            {
                if (string.IsNullOrEmpty(error?.Reason))
                {
                    return null;
                }

                entries.Add(new LinodeErrorEntry(error.Reason, error.Field));
            }

            return entries;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the JSON of a successful answer.
    /// </summary>
    /// <typeparam name="TWire">The shape of the answer.</typeparam>
    /// <param name="call">The call it answers.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>The deserialized answer.</returns>
    /// <exception cref="LinodeApiException">The body is not the expected JSON.</exception>
    private static TWire Read<TWire>(LinodeCall call, LinodeReply reply)
        where TWire : class
    {
        try
        {
            return JsonSerializer.Deserialize<TWire>(reply.Text, LinodeJson.Options)
                ?? throw new LinodeApiException(
                    LinodeApiFailureKind.Unexpected,
                    call.Operation,
                    reply.Status,
                    "the answer is empty");
        }
        catch (JsonException)
        {
            throw new LinodeApiException(
                LinodeApiFailureKind.Unexpected,
                call.Operation,
                reply.Status,
                "the answer is not the expected JSON");
        }
    }

    /// <summary>
    /// Makes sure an answer is not a redirect and came from the API's own address. The transport the host provides may
    /// follow redirects, so the address the answer finally came from is checked, and a redirect that was not followed
    /// leaves the outcome unknown.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="LinodeApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequireApiAnswer(LinodeCall call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw new LinodeApiException(
                LinodeApiFailureKind.Unexpected,
                call.Operation,
                response.StatusCode,
                "the platform answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>
    /// Sends a call and reads the whole answer within the limits.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of a success, or a clear, final refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The answer is not a clear refusal, comes from another address, is too large, is not complete within the
    /// deadline, or the platform could not be reached.
    /// </exception>
    private async Task<LinodeResult<LinodeReply>> ExchangeAsync(LinodeCall call, CancellationToken ct)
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
                return Classify(call, response, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }
        }
    }

    /// <summary>
    /// Classifies an answer that came from the API: a success, a clear and final refusal, or an outcome that is
    /// unknown.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="text">The body.</param>
    /// <returns>The answer of a success, or a clear, final refusal.</returns>
    /// <exception cref="LinodeApiException">The answer is not a clear refusal.</exception>
    private LinodeResult<LinodeReply> Classify(LinodeCall call, HttpResponseMessage response, string text)
    {
        if (response.IsSuccessStatusCode)
        {
            return LinodeResult<LinodeReply>.Accept(new LinodeReply(response.StatusCode, text));
        }

        if (LinodeErrors.Classify(response.StatusCode, ReadErrors(text), call.BadRequest) is { } failure)
        {
            _logger.LogWarning(
                "Linode {Operation} was refused (HTTP {Status}).",
                call.Operation,
                (int)response.StatusCode);
            return LinodeResult<LinodeReply>.Fail(failure);
        }

        throw new LinodeApiException(
            LinodeErrors.KindOf(response.StatusCode),
            call.Operation,
            response.StatusCode,
            "unexpected answer");
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    private static LinodeApiException Translate(LinodeCall call, HttpStatusCode? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Refuse(call, status, "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Refuse(call, status, "the answer did not come from the platform's address");
            case PluginHttpFault.TimedOut:
                return new LinodeApiException(
                    LinodeApiFailureKind.TimedOut,
                    call.Operation,
                    "the platform did not answer within the deadline");
            case PluginHttpFault.Transport:
                return new LinodeApiException(
                    LinodeApiFailureKind.Unreachable,
                    call.Operation,
                    "the platform could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>
    /// Builds the exception for a fault that concerns an answer, naming its HTTP status when there is one.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static LinodeApiException Refuse(LinodeCall call, HttpStatusCode? status, string problem)
    {
        return status is { } code
            ? new LinodeApiException(LinodeApiFailureKind.Unexpected, call.Operation, code, problem)
            : new LinodeApiException(LinodeApiFailureKind.Unexpected, call.Operation, problem);
    }

    /// <summary>
    /// Builds the request of a call, signed with the token.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(LinodeCall call)
    {
        var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, call.Query));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Filter is { } filter)
        {
            message.Headers.Add(LinodeQuery.FilterHeader, filter);
        }

        if (call.Body is { } body)
        {
            message.Content = new StringContent(body, Encoding.UTF8, JsonMediaType);
        }

        return message;
    }
}
