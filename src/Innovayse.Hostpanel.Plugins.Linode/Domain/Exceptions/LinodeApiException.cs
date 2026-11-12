using System.Net;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

/// <summary>
/// An answer or a state of Linode that leaves the outcome of an operation unknown: a rate limit, a server error, any
/// client error that is not a clear refusal, an answer that is not the platform's JSON, an answer that is too large or
/// too slow, a platform that cannot be reached, a state change that did not happen in time, or an instance in the
/// middle of another change. The host treats the operation as unfinished and retries it. The <see cref="Kind"/> says
/// which of these it was. The message names the operation, the HTTP status and a short problem, and nothing else: no
/// response body, no address, no token and no name. The exception never carries an inner exception, because the message
/// of a transport fault holds the host and the port.
/// </summary>
public sealed class LinodeApiException : Exception
{
    /// <summary>
    /// Initializes the exception for a problem that has no single call or HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public LinodeApiException(LinodeApiFailureKind kind, string problem)
        : base($"Linode: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for a problem with one call that has no single HTTP status.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get instance</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no platform text and no caller value.</param>
    public LinodeApiException(LinodeApiFailureKind kind, string operation, string problem)
        : base($"Linode {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Initializes the exception for an answer of the platform.
    /// </summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get instance</c>.</param>
    /// <param name="httpStatus">The HTTP status the platform answered.</param>
    /// <param name="problem">
    /// What was wrong with the answer, in words that carry no platform text and no caller value.
    /// </param>
    public LinodeApiException(LinodeApiFailureKind kind, string operation, HttpStatusCode httpStatus, string problem)
        : base($"Linode {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets why the outcome is unknown.
    /// </summary>
    public LinodeApiFailureKind Kind { get; }
}
