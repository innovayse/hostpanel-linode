using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Reads and writes the provisioning reference of an instance: the platform's id, a positive whole number, as its plain
/// decimal text. Only that form is accepted, so a reference can never carry anything into a path.
/// </summary>
public static class LinodeReferences
{
    /// <summary>
    /// Reads a reference.
    /// </summary>
    /// <param name="reference">The reference the host stored, or <see langword="null"/> when it has none.</param>
    /// <param name="id">The id when the reference is one the plugin issued.</param>
    /// <returns>
    /// <see langword="true"/> when the reference is the canonical text of a positive whole number: digits only, no
    /// sign and no leading zero.
    /// </returns>
    public static bool TryParse(string? reference, out long id)
    {
        return long.TryParse(reference, NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0
            && string.Equals(reference, Format(id), StringComparison.Ordinal);
    }

    /// <summary>
    /// Writes the reference of an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <returns>The reference.</returns>
    public static string Format(long id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }
}
