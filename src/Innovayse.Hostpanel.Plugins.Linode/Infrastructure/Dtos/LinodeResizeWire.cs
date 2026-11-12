using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of a call that moves an instance to another plan.
/// </summary>
/// <param name="Type">The id of the plan (the Linode type).</param>
/// <param name="AllowAutoDiskResize">Whether the disks grow with the plan.</param>
internal sealed record LinodeResizeWire(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("allow_auto_disk_resize")] bool AllowAutoDiskResize);
