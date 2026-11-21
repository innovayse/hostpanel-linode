using System.Text;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of a rebuild call. The root password is a secret and prints masked.
/// </summary>
/// <param name="Image">The id of the image to install.</param>
/// <param name="RootPass">The root password the platform sets. Secret.</param>
/// <param name="AuthorizedKeys">
/// The SSH public keys to authorize for root, or <see langword="null"/> for none; left out when <see langword="null"/>.
/// </param>
/// <param name="Booted">Whether the instance is booted once it is rebuilt.</param>
internal sealed record LinodeRebuildWire(
    [property: JsonPropertyName("image")] string Image,
    [property: JsonPropertyName("root_pass")] string RootPass,
    [property: JsonPropertyName("authorized_keys"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? AuthorizedKeys,
    [property: JsonPropertyName("booted")] bool Booted)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Image = ").Append(Image).Append(", RootPass = ").Append(SecretMask.Text);
        return true;
    }
}
