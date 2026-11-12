using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// The fake of the host's transport: it hands the plugin a client that talks to the fake platform and counts the
/// clients it created.
/// </summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>
    /// The handler every client talks to.
    /// </summary>
    private readonly HttpMessageHandler _platform;

    /// <summary>
    /// Initializes the transport.
    /// </summary>
    /// <param name="platform">The handler every client talks to.</param>
    public FakePanelTransport(HttpMessageHandler platform)
    {
        _platform = platform;
    }

    /// <summary>
    /// Gets how many clients the plugin asked for.
    /// </summary>
    public int ClientsCreated { get; private set; }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        ClientsCreated++;
        return new HttpClient(_platform, disposeHandler: false);
    }
}
