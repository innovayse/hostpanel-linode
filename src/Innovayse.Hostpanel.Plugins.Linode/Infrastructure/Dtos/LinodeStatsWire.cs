using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The answer of the statistics call of an instance; only the member the plugin reads.
/// </summary>
/// <param name="Data">The series, or <see langword="null"/> when the answer has none.</param>
internal sealed record LinodeStatsWire([property: JsonPropertyName("data")] LinodeStatsDataWire? Data);
