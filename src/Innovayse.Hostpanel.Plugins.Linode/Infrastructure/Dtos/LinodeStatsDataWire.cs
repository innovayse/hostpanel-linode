using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The series of the statistics of the last 24 hours; only the processor series is read.
/// </summary>
/// <param name="Cpu">
/// The processor samples, each a pair of the time in milliseconds and the percent of one virtual processor, oldest
/// first; <see langword="null"/> when the answer has none.
/// </param>
internal sealed record LinodeStatsDataWire([property: JsonPropertyName("cpu")] List<List<double?>>? Cpu);
