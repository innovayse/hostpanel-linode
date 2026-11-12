using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// Reading the addresses of an instance.
/// </summary>
public sealed class LinodeAddressesTests
{
    /// <summary>
    /// The first public IPv4 address wins, whatever private addresses come before it.
    /// </summary>
    [Fact]
    public void Ipv4From_PrivateAddressFirst_ReturnsThePublicOne()
    {
        var address = LinodeAddresses.Ipv4From(["192.168.130.5", "10.0.0.4", "172.20.1.1", "192.0.2.10"]);

        Assert.Equal("192.0.2.10", address);
    }

    /// <summary>
    /// A list without a real public IPv4 address gives none.
    /// </summary>
    /// <param name="first">The first address.</param>
    /// <param name="second">The second address.</param>
    [Theory]
    [InlineData("0.0.0.0", "192.168.1.1")]
    [InlineData("not an address", "2001:db8::1")]
    [InlineData("1.2.3", "")]
    public void Ipv4From_NoPublicAddress_IsNull(string first, string second)
    {
        Assert.Null(LinodeAddresses.Ipv4From([first, second]));
        Assert.Null(LinodeAddresses.Ipv4From(null));
        Assert.Null(LinodeAddresses.Ipv4From([]));
    }

    /// <summary>
    /// An address next to the private ranges is public.
    /// </summary>
    [Fact]
    public void Ipv4From_AddressNextToAPrivateRange_IsPublic()
    {
        Assert.Equal("172.32.0.1", LinodeAddresses.Ipv4From(["172.32.0.1"]));
        Assert.Equal("172.15.0.1", LinodeAddresses.Ipv4From(["172.15.0.1"]));
    }

    /// <summary>
    /// The prefix length is cut off the IPv6 address.
    /// </summary>
    [Fact]
    public void Ipv6From_AddressWithPrefix_ReturnsTheAddress()
    {
        Assert.Equal("2001:db8::10", LinodeAddresses.Ipv6From("2001:db8::10/128"));
        Assert.Equal("2001:db8::10", LinodeAddresses.Ipv6From("2001:db8::10"));
    }

    /// <summary>
    /// Text that is not a real IPv6 address gives none.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("::/128")]
    [InlineData("192.0.2.1")]
    [InlineData("zz::1")]
    public void Ipv6From_NotAnIpv6Address_IsNull(string? text)
    {
        Assert.Null(LinodeAddresses.Ipv6From(text));
    }
}
