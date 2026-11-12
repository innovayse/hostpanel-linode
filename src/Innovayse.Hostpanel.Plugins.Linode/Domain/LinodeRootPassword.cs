using System.Text;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// A root password the host chose and Linode applies. It is a secret: the generated <c>ToString</c> prints it masked,
/// so a log line or a failed assertion cannot leak it.
/// </summary>
/// <param name="Value">The password.</param>
public sealed record LinodeRootPassword(string Value)
{
    /// <summary>
    /// The fewest characters Linode accepts in a root password.
    /// </summary>
    public const int MinLength = 7;

    /// <summary>
    /// The most characters Linode accepts in a root password.
    /// </summary>
    public const int MaxLength = 128;

    /// <summary>
    /// The text that stands for a secret in a printed record.
    /// </summary>
    public const string Mask = "***";

    /// <summary>
    /// Gets a value indicating whether the password is within the length limits of the platform. Its strength rules
    /// are the platform's: a password it finds too weak is answered with an error, which is thrown.
    /// </summary>
    public bool IsWithinLimits => Value.Length is >= MinLength and <= MaxLength;

    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Value = ").Append(Mask);
        return true;
    }
}
