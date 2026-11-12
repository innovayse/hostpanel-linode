using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// An instance as Linode describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the instance.</param>
/// <param name="Label">The label.</param>
/// <param name="Status">The status word.</param>
/// <param name="Type">The id of the plan (the Linode type).</param>
/// <param name="Region">The id of the region.</param>
/// <param name="Tags">The tags, or <see langword="null"/> when the answer has none.</param>
/// <param name="Ipv4">Every IPv4 address of the instance, public and private.</param>
/// <param name="Ipv6">The IPv6 address with its prefix length, or <see langword="null"/> when there is none.</param>
/// <param name="Specs">The resources of the plan.</param>
internal sealed record LinodeInstanceWire(
    [property: JsonPropertyName("id")] long? Id,
    [property: JsonPropertyName("label")] string? Label,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("tags")] List<string>? Tags,
    [property: JsonPropertyName("ipv4")] List<string>? Ipv4,
    [property: JsonPropertyName("ipv6")] string? Ipv6,
    [property: JsonPropertyName("specs")] LinodeSpecsWire? Specs);
