using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Decides what an error answer of Linode means. Linode answers an error with an <c>errors</c> list in which every
/// entry has a <c>reason</c>, and that shape is what tells an answer of Linode from an answer of a proxy in front of
/// it. The decision uses the HTTP status and that shape. The one reason that is compared is <c>Not found</c>, the
/// platform's own text for a resource that does not exist, and only for the status 404; no other text is read, because
/// a reason can echo what the caller sent. A 400 covers any invalid data in a request, so it is a refusal only on a
/// call that names what it means and only when an error of the answer names the field of that meaning, so a 400 about
/// the state of the resource is not taken for a refusal of the data. An answer that is not one of the clear, final
/// refusals below is not classified, and the caller throws, so the host retries.
/// </summary>
public static class LinodeErrors
{
    /// <summary>
    /// The reason Linode gives in its error body for a resource that does not exist.
    /// </summary>
    public const string NotFoundReason = "Not found";

    /// <summary>
    /// Decides whether an error answer is one of the clear, final refusals.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <param name="errors">
    /// Every entry of the <c>errors</c> list of the body, or <see langword="null"/> when the body is not Linode's error
    /// shape (no list, an empty list, an entry without a reason, or not JSON at all).
    /// </param>
    /// <param name="badRequest">
    /// What an HTTP 400 stands for on the call that was answered, or <see langword="null"/> when a 400 to that call
    /// leaves the outcome unknown. A call names a meaning only when the body it sent is the only data the platform
    /// could find invalid, and the meaning applies only when an error names its field.
    /// </param>
    /// <returns>
    /// The failure, or <see langword="null"/> when the answer is transient or unknown and the caller must throw.
    /// </returns>
    public static LinodeFailure? Classify(
        HttpStatusCode httpStatus,
        IReadOnlyList<LinodeErrorEntry>? errors,
        LinodeBadRequestMeaning? badRequest = null)
    {
        if (errors is null || errors.Count == 0)
        {
            return null;
        }

        return httpStatus switch
        {
            HttpStatusCode.NotFound => errors is [{ Reason: NotFoundReason }] ? LinodeFailure.NotFound : null,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => LinodeFailure.AccessDenied,
            HttpStatusCode.BadRequest when badRequest is { } meaning
                && errors.Any(error => error.Field == meaning.Field) => meaning.Failure,
            _ => null,
        };
    }

    /// <summary>
    /// Turns a failure into the reason the host shows.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The refusal reason.</returns>
    /// <exception cref="LinodeApiException">
    /// <paramref name="failure"/> is <see cref="LinodeFailure.NotFound"/>: a missing resource is an outcome of its own
    /// where it is expected, and anywhere else it is an answer the plugin cannot act on.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="failure"/> is a value this code does not handle.
    /// </exception>
    public static PanelRefusalReason ToRefusal(LinodeFailure failure)
    {
        return failure switch
        {
            LinodeFailure.AccessDenied => PanelRefusalReason.AccessDenied,
            LinodeFailure.PasswordRejected => PanelRefusalReason.PasswordRejected,
            LinodeFailure.NotFound => throw new LinodeApiException(
                LinodeApiFailureKind.Unexpected,
                "the platform answered that a resource does not exist where it was expected"),
            _ => throw new InvalidOperationException("The failure is a value this code does not handle."),
        };
    }

    /// <summary>
    /// Decides why an error answer that is not a clear refusal leaves the outcome unknown.
    /// </summary>
    /// <param name="httpStatus">The HTTP status of the answer.</param>
    /// <returns>
    /// <see cref="LinodeApiFailureKind.RateLimited"/> for 429, <see cref="LinodeApiFailureKind.ServerError"/> for 500
    /// and above, otherwise <see cref="LinodeApiFailureKind.Unexpected"/>.
    /// </returns>
    public static LinodeApiFailureKind KindOf(HttpStatusCode httpStatus)
    {
        return httpStatus switch
        {
            HttpStatusCode.TooManyRequests => LinodeApiFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => LinodeApiFailureKind.ServerError,
            _ => LinodeApiFailureKind.Unexpected,
        };
    }
}
