namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// One entry of the <c>errors</c> list of a Linode error answer.
/// </summary>
/// <param name="Reason">The reason the platform gives.</param>
/// <param name="Field">
/// The request field the platform names, or <see langword="null"/> when the entry names none.
/// </param>
public sealed record LinodeErrorEntry(string Reason, string? Field = null);
