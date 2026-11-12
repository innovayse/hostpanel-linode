using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// One error of an error answer.
/// </summary>
/// <param name="Reason">The reason, or <see langword="null"/> when the entry has none.</param>
/// <param name="Field">The request field the error is about, or <see langword="null"/> when it names none.</param>
internal sealed record LinodeErrorEntryWire(
    [property: JsonPropertyName("reason")] string? Reason,
    [property: JsonPropertyName("field")] string? Field);
