using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The answer of the traffic call of an instance; only the member the plugin reads.
/// </summary>
/// <param name="Used">The traffic used this month, in bytes.</param>
internal sealed record LinodeTransferWire([property: JsonPropertyName("used")] long? Used);
