namespace Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

/// <summary>
/// Why an operation on Linode ended with an unknown outcome and was thrown as a
/// <see cref="Exceptions.LinodeApiException"/>. A caller decides what to do from the kind, never from the message. The
/// values start at 1 and are never renumbered.
/// </summary>
public enum LinodeApiFailureKind
{
    /// <summary>
    /// An answer the plugin cannot act on: a client error that is not a clear refusal, a redirect, a body that is not
    /// the platform's JSON or is too large, or an answer from another host.
    /// </summary>
    Unexpected = 1,

    /// <summary>
    /// The platform answered HTTP 429: the account is calling too often.
    /// </summary>
    RateLimited = 2,

    /// <summary>
    /// The platform answered HTTP 500 or above.
    /// </summary>
    ServerError = 3,

    /// <summary>
    /// The platform could not be reached or the connection broke before the answer was complete.
    /// </summary>
    Unreachable = 4,

    /// <summary>
    /// The platform did not answer within the deadline of one call.
    /// </summary>
    TimedOut = 5,

    /// <summary>
    /// An instance is in the middle of another change, or a change did not show within the time the plugin waits.
    /// </summary>
    Unsettled = 6,
}
