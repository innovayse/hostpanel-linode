using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of a create call. The root password is a secret and prints masked.
/// </summary>
/// <param name="Region">The id of the region.</param>
/// <param name="Type">The id of the plan (the Linode type).</param>
/// <param name="Label">The label.</param>
/// <param name="Image">The id of the image to install.</param>
/// <param name="RootPass">The root password the platform sets. Secret.</param>
/// <param name="AuthorizedKeys">
/// The SSH public keys to authorize for root, or <see langword="null"/> for none; left out when <see langword="null"/>.
/// </param>
/// <param name="Tags">The tags the instance is created with.</param>
/// <param name="BackupsEnabled">Whether the paid automatic backups are switched on.</param>
/// <param name="Booted">Whether the instance is booted once it is created.</param>
internal sealed record LinodeCreateInstanceWire(
    [property: JsonPropertyName("region")] string Region,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("image")] string Image,
    [property: JsonPropertyName("root_pass")] string RootPass,
    [property: JsonPropertyName("authorized_keys"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? AuthorizedKeys,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("backups_enabled")] bool BackupsEnabled,
    [property: JsonPropertyName("booted")] bool Booted)
{
    /// <summary>
    /// Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.
    /// </summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Label = ").Append(Label).Append(", RootPass = ").Append(LinodeRootPassword.Mask);
        return true;
    }
}
