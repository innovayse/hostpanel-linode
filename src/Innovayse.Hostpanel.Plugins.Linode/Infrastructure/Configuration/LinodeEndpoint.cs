using System.Net.Http.Headers;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

/// <summary>
/// Where the Linode API answers and the API token the plugin signs its requests with. The API has one address,
/// <see cref="LinodeConnectionDefaults.Host"/> over HTTPS on port <see cref="LinodeConnectionDefaults.Port"/>, and
/// the plugin sends a token nowhere else: a server record that names another host or port gets no endpoint, so a
/// saved record can never steer the token to a stranger. The token goes only in the authorization header, never in
/// an address, and never appears in <see cref="ToString"/>. A server saved without SSL gets no endpoint either, so
/// the token can never travel in clear text.
/// </summary>
public sealed class LinodeEndpoint
{
    /// <summary>
    /// The scheme of the authorization header.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The separator between two query arguments.
    /// </summary>
    private const string ArgumentSeparator = "&";

    /// <summary>
    /// The separator between the name and the value of a query argument.
    /// </summary>
    private const string ValueSeparator = "=";

    /// <summary>
    /// The address of the API: the one host, HTTPS, the standard port.
    /// </summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, LinodeConnectionDefaults.Host, LinodeConnectionDefaults.Port).Uri;

    /// <summary>
    /// The API token, kept private so only the header builder can read it.
    /// </summary>
    private readonly string _token;

    /// <summary>
    /// Initializes the endpoint.
    /// </summary>
    /// <param name="token">The API token.</param>
    private LinodeEndpoint(string token)
    {
        _token = token;
    }

    /// <summary>
    /// Gets the address of the API, ending at its root.
    /// </summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Builds the endpoint of a server the host saved.
    /// </summary>
    /// <param name="server">
    /// The server: host name, optional port, the SSL setting and the API token.
    /// </param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when there is no token, the token holds a space or a control
    /// character, the server is not saved with SSL, or the host name or the port is not the API's.
    /// </returns>
    public static LinodeEndpoint? TryCreate(PanelServerConnection server)
    {
        if (!server.UseSsl || string.IsNullOrWhiteSpace(server.ApiToken) || server.ApiToken.Any(IsUnsafeInHeader))
        {
            return null;
        }

        return IsApiServer(server) ? new LinodeEndpoint(server.ApiToken) : null;
    }

    /// <summary>
    /// Tells whether an address is on the API's host and port, which is what a call may be answered from.
    /// </summary>
    /// <param name="address">The address a request was finally sent to.</param>
    /// <returns><see langword="true"/> for an HTTPS address of the API's host and port.</returns>
    public static bool IsApiAddress(Uri address)
    {
        return address.Scheme == Uri.UriSchemeHttps
            && address.Port == ApiAddress.Port
            && string.Equals(address.Host, ApiAddress.Host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds the address of a call.
    /// </summary>
    /// <param name="path">The path below the version segment, such as <c>instances/42</c>.</param>
    /// <param name="query">The query arguments, holding every name and value in clear text.</param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            ArgumentSeparator,
            query.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = $"/{LinodePaths.Version}/{path}", Query = text }.Uri;
    }

    /// <summary>
    /// Builds the authorization header of a request.
    /// </summary>
    /// <returns>The bearer header; its value is a secret.</returns>
    public AuthenticationHeaderValue Authorization()
    {
        return new AuthenticationHeaderValue(BearerScheme, _token);
    }

    /// <summary>
    /// Describes the endpoint without its token, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"LinodeEndpoint {{ BaseAddress = {BaseAddress}, Token = *** }}";
    }

    /// <summary>
    /// Tells whether a saved server names the API: its host name, and no port or the standard one.
    /// </summary>
    /// <param name="server">The server.</param>
    /// <returns><see langword="true"/> when requests to the server would reach the API and nothing else.</returns>
    private static bool IsApiServer(PanelServerConnection server)
    {
        var host = server.Hostname;
        var isApiHost = string.Equals(host, LinodeConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        return isApiHost && (server.Port is null || server.Port == LinodeConnectionDefaults.Port);
    }

    /// <summary>
    /// Tells whether a character of a token would break a header: a space or a control character.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a space or a control character.</returns>
    private static bool IsUnsafeInHeader(char character)
    {
        return char.IsWhiteSpace(character) || char.IsControl(character);
    }
}
