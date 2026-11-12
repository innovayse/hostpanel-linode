using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// A disk of an instance as Linode describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the disk.</param>
/// <param name="Filesystem">The file system word.</param>
internal sealed record LinodeDiskWire(
    [property: JsonPropertyName("id")] long? Id,
    [property: JsonPropertyName("filesystem")] string? Filesystem);
