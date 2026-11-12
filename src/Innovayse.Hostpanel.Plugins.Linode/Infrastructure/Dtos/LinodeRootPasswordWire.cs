using System.Text;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of a call that sets the root password of an instance. The password is a secret and prints masked.
/// </summary>
/// <param name="RootPass">The password to set. Secret.</param>
internal sealed record LinodeRootPasswordWire(
    [property: JsonPropertyName(LinodeRootPassword.FieldName)] string RootPass)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("RootPass = ").Append(SecretMask.Text);
        return true;
    }
}
