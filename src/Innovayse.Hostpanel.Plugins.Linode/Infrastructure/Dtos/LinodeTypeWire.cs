using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// A plan as Linode describes it, under its word <c>type</c>; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the plan.</param>
/// <param name="Vcpus">The number of virtual processors.</param>
/// <param name="Memory">The memory in megabytes.</param>
/// <param name="Disk">The disk in megabytes.</param>
internal sealed record LinodeTypeWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("vcpus")] int? Vcpus,
    [property: JsonPropertyName("memory")] long? Memory,
    [property: JsonPropertyName("disk")] long? Disk);
