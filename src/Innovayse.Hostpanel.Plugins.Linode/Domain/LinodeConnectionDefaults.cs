namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Where the Linode API answers. There is one address, and the plugin sends the API token nowhere else.
/// </summary>
public static class LinodeConnectionDefaults
{
    /// <summary>
    /// The host name of the Linode API, the only host the plugin talks to.
    /// </summary>
    public const string Host = "api.linode.com";

    /// <summary>
    /// The port the API answers on, the standard HTTPS port.
    /// </summary>
    public const int Port = 443;
}
