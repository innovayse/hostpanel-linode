namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The rule for the SSH public key the host may send for the root user. Linode takes the key in the
/// <c>authorized_keys</c> member of a create and of a rebuild; the key is checked first, so only one OpenSSH key on
/// one line ever reaches the platform.
/// </summary>
public static class LinodeSshKeys
{
    /// <summary>
    /// The most characters a public key may have.
    /// </summary>
    public const int MaxKeyLength = 8192;

    /// <summary>
    /// The words an OpenSSH public key type starts with.
    /// </summary>
    private static readonly string[] KeyTypePrefixes = ["ssh-", "ecdsa-", "sk-"];

    /// <summary>
    /// Tells whether a text looks like one OpenSSH public key on one line.
    /// </summary>
    /// <param name="key">The key the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the key is one line, within the size limit and starts with an OpenSSH key type.
    /// </returns>
    public static bool IsValid(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength || key.Any(char.IsControl))
        {
            return false;
        }

        return KeyTypePrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));
    }
}
