using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// How the plugin reads and writes the platform's JSON. The options are the plain defaults: member names match exactly,
/// as the Wire records pin them with <c>JsonPropertyName</c>, and a number is read from a number only, never from text,
/// so an answer that only looks like the platform's is not taken for it.
/// </summary>
internal static class LinodeJson
{
    /// <summary>
    /// The options every read and write uses.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new();
}
