using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The filter that narrows a list of instances to the ones with a label, sent in the filter header.
/// </summary>
/// <param name="Label">The label to match.</param>
internal sealed record LinodeLabelFilterWire([property: JsonPropertyName("label")] string Label);
