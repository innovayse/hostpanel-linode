namespace Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

/// <summary>
/// The final answers of Linode that the plugin turns into an outcome instead of an exception. Every other answer (a
/// rate limit, a server error, any other client error, an answer that is not Linode's own) leaves the result unknown
/// and is thrown. The values start at 1.
/// </summary>
public enum LinodeFailure
{
    /// <summary>
    /// The platform has no such resource: it answered HTTP 404 with its own <c>Not found</c> error body.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The API token is invalid or may not do this: HTTP 401 or 403 with an error body in the platform's error shape.
    /// </summary>
    AccessDenied = 2,

    /// <summary>
    /// The platform refused the root password: it answered HTTP 400, with an error body in the platform's error shape,
    /// to the call that resets a root password. That call carries nothing else the platform could find invalid, so the
    /// call names this meaning for a 400 (see <see cref="LinodeErrors.Classify"/>).
    /// </summary>
    PasswordRejected = 3,
}
