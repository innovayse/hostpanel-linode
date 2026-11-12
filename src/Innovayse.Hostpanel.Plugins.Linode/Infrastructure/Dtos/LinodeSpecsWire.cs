using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The resources of the plan an instance runs on.
/// </summary>
/// <param name="Disk">The disk in megabytes.</param>
/// <param name="Memory">The memory in megabytes.</param>
/// <param name="Transfer">The traffic the plan allows in a month, in gigabytes.</param>
internal sealed record LinodeSpecsWire(
    [property: JsonPropertyName("disk")] long? Disk,
    [property: JsonPropertyName("memory")] long? Memory,
    [property: JsonPropertyName("transfer")] long? Transfer);
