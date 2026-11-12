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
    /// The fewest characters the API documents for a root password in a create and a rebuild. The documentation names
    /// no limit for a reset; the plugin applies this one there too, as its own cautious choice.
    /// </summary>
    public const int MinLength = 7;

    /// <summary>
    /// The most characters the API documents for a root password in a create and a rebuild. The documentation names no
    /// limit for a reset; the plugin applies this one there too, as its own cautious choice.
    /// </summary>
    public const int MaxLength = 128;

    /// <summary>
    /// The name of the request field that holds the password, which the platform also names in an error about it.
    /// </summary>
    public const string FieldName = "root_pass";

    /// <summary>
    /// The text that stands for a secret in a printed record.
    /// </summary>
    public const string Mask = "***";

    /// <summary>
    /// Gets a value indicating whether the password is within the length limits the plugin applies. Its strength is the
    /// platform's to judge: it is calculated internally, so the plugin cannot repeat it. A create or a rebuild with a
    /// password the platform finds too weak is answered with HTTP 400, which is thrown; a reset turns the 400 that
    /// names the password field into a <c>PasswordRejected</c> refusal
    /// (see <see cref="Enums.LinodeFailure.PasswordRejected"/>).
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
