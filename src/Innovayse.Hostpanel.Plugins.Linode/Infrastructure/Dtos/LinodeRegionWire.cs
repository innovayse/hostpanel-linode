using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// A region as Linode describes it in <c>GET /regions</c>; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the region, for example <c>us-east</c>.</param>
/// <param name="Label">The description of the place, for example <c>Newark, NJ</c>.</param>
/// <param name="Country">The two letter country code, in lower case on the wire.</param>
/// <param name="Capabilities">The services the region offers; <c>Linodes</c> means instances can be created there.</param>
/// <param name="Status">The status word, <c>ok</c> or <c>outage</c>.</param>
internal sealed record LinodeRegionWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("label")] string? Label,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("capabilities")] List<string>? Capabilities,
    [property: JsonPropertyName("status")] string? Status);
