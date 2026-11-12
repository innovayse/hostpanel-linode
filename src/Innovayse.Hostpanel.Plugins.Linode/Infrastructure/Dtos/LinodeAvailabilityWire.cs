using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// Whether a region can give out a plan, as Linode describes it.
/// </summary>
/// <param name="Region">The id of the region.</param>
/// <param name="Plan">The id of the plan.</param>
/// <param name="Available">Whether the region has the plan in stock.</param>
internal sealed record LinodeAvailabilityWire(
    [property: JsonPropertyName("region")] string? Region,
    [property: JsonPropertyName("plan")] string? Plan,
    [property: JsonPropertyName("available")] bool? Available);
