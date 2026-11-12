using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// An image as Linode describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the image, for example <c>linode/ubuntu24.04</c>.</param>
/// <param name="Label">The display name.</param>
/// <param name="IsPublic">Whether Linode offers the image to every account.</param>
/// <param name="Deprecated">Whether Linode no longer recommends the image.</param>
/// <param name="Status">The status word.</param>
internal sealed record LinodeImageWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("label")] string? Label,
    [property: JsonPropertyName("is_public")] bool? IsPublic,
    [property: JsonPropertyName("deprecated")] bool? Deprecated,
    [property: JsonPropertyName("status")] string? Status);
