using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

/// <summary>
/// The body of an error answer. Only the list of reasons is read, to tell Linode's own error from an answer of a proxy
/// and to recognise its <c>Not found</c>; no other text is deserialized.
/// </summary>
/// <param name="Errors">The errors, or <see langword="null"/> when the body holds none.</param>
internal sealed record LinodeErrorWire([property: JsonPropertyName("errors")] List<LinodeErrorEntryWire?>? Errors);
