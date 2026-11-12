using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Infrastructure;

/// <summary>
/// Where the API is called and how the token is carried: only to the API's own host and port, only in a header,
/// only over HTTPS, and never in a printed form.
/// </summary>
public sealed class LinodeEndpointTests
{
    /// <summary>
    /// A server with the API's host name, SSL and a token gets the HTTPS address of the API on the standard port.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithSslAndToken_UsesHttpsOnTheStandardPort()
    {
        var endpoint = LinodeEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        Assert.Equal(new Uri("https://api.linode.com:443/"), endpoint.BaseAddress);
    }

    /// <summary>
    /// The standard port, written out, is the API's own and is accepted.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithTheStandardPort_IsAccepted()
    {
        var server = ProviderHarness.Server() with { Port = 443 };

        Assert.NotNull(LinodeEndpoint.TryCreate(server));
    }

    /// <summary>
    /// The host name is compared without regard to case.
    /// </summary>
    [Fact]
    public void TryCreate_HostNameInOtherCase_IsAccepted()
    {
        var server = ProviderHarness.Server() with { Hostname = "API.Linode.COM" };

        var endpoint = LinodeEndpoint.TryCreate(server);

        Assert.NotNull(endpoint);
        Assert.Equal("api.linode.com", endpoint.BaseAddress.Host);
    }

    /// <summary>
    /// A saved record that names any other host gets no endpoint, so the token can never be steered to a stranger.
    /// </summary>
    /// <param name="host">The host name.</param>
    [Theory]
    [InlineData("api.linode.example.test")]
    [InlineData("linode.com")]
    [InlineData("evil.example.test")]
    [InlineData("api.linode.com.evil.example.test")]
    [InlineData("203.0.113.7")]
    [InlineData(" api.linode.com")]
    [InlineData("api.linode.com ")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad host name")]
    public void TryCreate_OtherHost_IsNull(string host)
    {
        var server = ProviderHarness.Server() with { Hostname = host };

        Assert.Null(LinodeEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A saved record that names any other port gets no endpoint, whether or not the port could be reached.
    /// </summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(80)]
    [InlineData(8443)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void TryCreate_OtherPort_IsNull(int port)
    {
        var server = ProviderHarness.Server() with { Port = port };

        Assert.Null(LinodeEndpoint.TryCreate(server));
    }

    /// <summary>
    /// A server without SSL gets no endpoint, so the token can never travel in clear text.
    /// </summary>
    [Fact]
    public void TryCreate_ServerWithoutSsl_IsNull()
    {
        Assert.Null(LinodeEndpoint.TryCreate(ProviderHarness.Server(useSsl: false)));
    }

    /// <summary>
    /// A token that is missing, blank, or holds a space or a control character gets no endpoint.
    /// </summary>
    /// <param name="token">The token.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("token with space")]
    [InlineData("token\nbreak")]
    [InlineData("token\tTab")]
    public void TryCreate_UnusableToken_IsNull(string? token)
    {
        Assert.Null(LinodeEndpoint.TryCreate(ProviderHarness.Server(token)));
    }

    /// <summary>
    /// Only an HTTPS address of the API's own host and port is an address an answer may come from.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="expected">Whether the address is the API's.</param>
    [Theory]
    [InlineData("https://api.linode.com/v4/instances", true)]
    [InlineData("https://API.LINODE.COM:443/v4/instances", true)]
    [InlineData("https://api.linode.com:8443/v4/instances", false)]
    [InlineData("http://api.linode.com/v4/instances", false)]
    [InlineData("https://other.example.test/v4/instances", false)]
    [InlineData("https://api.linode.com.example.test/v4/instances", false)]
    public void IsApiAddress_DecidesByTheSchemeTheHostAndThePort(string address, bool expected)
    {
        Assert.Equal(expected, LinodeEndpoint.IsApiAddress(new Uri(address)));
    }

    /// <summary>
    /// An address is the version segment, the path and the escaped query, and never holds the token.
    /// </summary>
    [Fact]
    public void Resolve_BuildsTheVersionedAddressWithAnEscapedQueryAndNoToken()
    {
        var endpoint = LinodeEndpoint.TryCreate(ProviderHarness.Server())!;

        var address = endpoint.Resolve("instances", [new KeyValuePair<string, string>("label", "a b&c=d")]);

        Assert.Equal("/v4/instances", address.AbsolutePath);
        Assert.Equal("?label=a%20b%26c%3Dd", address.Query);
        Assert.DoesNotContain(FakeLinode.Token, address.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The authorization header is the bearer scheme with the token.
    /// </summary>
    [Fact]
    public void Authorization_IsABearerHeaderWithTheToken()
    {
        var header = LinodeEndpoint.TryCreate(ProviderHarness.Server())!.Authorization();

        Assert.Equal("Bearer", header.Scheme);
        Assert.Equal(FakeLinode.Token, header.Parameter);
    }

    /// <summary>
    /// The printed form shows the address and masks the token, so a log line or a failed assertion cannot leak it.
    /// </summary>
    [Fact]
    public void ToString_MasksTheToken()
    {
        var text = LinodeEndpoint.TryCreate(ProviderHarness.Server())!.ToString();

        Assert.DoesNotContain(FakeLinode.Token, text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
        Assert.Contains("api.linode.com", text, StringComparison.Ordinal);
    }
}
