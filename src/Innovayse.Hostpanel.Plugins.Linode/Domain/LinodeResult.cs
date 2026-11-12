using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// How Linode answered a call that returns nothing: it did it, or it gave a clear, final refusal.
/// </summary>
/// <param name="Failure">Why the platform refused, or <see langword="null"/> when the call succeeded.</param>
public sealed record LinodeResult(LinodeFailure? Failure)
{
    /// <summary>
    /// Builds the answer for a call that succeeded.
    /// </summary>
    /// <returns>A result without a failure.</returns>
    public static LinodeResult Accept()
    {
        return new LinodeResult((LinodeFailure?)null);
    }

    /// <summary>
    /// Builds the answer for a refused call.
    /// </summary>
    /// <param name="failure">Why the platform refused.</param>
    /// <returns>A result carrying the failure.</returns>
    public static LinodeResult Fail(LinodeFailure failure)
    {
        return new LinodeResult(failure);
    }
}
