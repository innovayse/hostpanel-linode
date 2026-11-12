using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of a call that sets the password of a disk. The password is a secret and prints masked.
/// </summary>
/// <param name="Password">The password to set. Secret.</param>
internal sealed record LinodeDiskPasswordWire([property: JsonPropertyName("password")] string Password)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Password = ").Append(LinodeRootPassword.Mask);
        return true;
    }
}
