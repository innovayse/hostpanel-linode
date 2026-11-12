using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Reads the addresses of an instance. Linode lists every IPv4 address of an instance, the public one and any private
/// one, and reports the IPv6 address as a range with its prefix length, so an address counts only when it is a real one
/// of the right family and, for IPv4, a public one.
/// </summary>
public static class LinodeAddresses
{
    /// <summary>
    /// The number of dots in the dotted text of an IPv4 address.
    /// </summary>
    private const int Ipv4DotCount = 3;

    /// <summary>
    /// The character that separates the numbers of an IPv4 address.
    /// </summary>
    private const char Ipv4Separator = '.';

    /// <summary>
    /// The character the text of an IPv6 address always holds.
    /// </summary>
    private const char Ipv6Separator = ':';

    /// <summary>
    /// The character that separates an IPv6 address from its prefix length.
    /// </summary>
    private const char PrefixSeparator = '/';

    /// <summary>
    /// The first byte of the private network 10.0.0.0/8.
    /// </summary>
    private const byte PrivateTenBlock = 10;

    /// <summary>
    /// The first byte of the private network 172.16.0.0/12.
    /// </summary>
    private const byte PrivateOneSevenTwoBlock = 172;

    /// <summary>
    /// The smallest second byte of the private network 172.16.0.0/12.
    /// </summary>
    private const byte PrivateOneSevenTwoLow = 16;

    /// <summary>
    /// The largest second byte of the private network 172.16.0.0/12.
    /// </summary>
    private const byte PrivateOneSevenTwoHigh = 31;

    /// <summary>
    /// The first byte of the private network 192.168.0.0/16.
    /// </summary>
    private const byte PrivateOneNineTwoBlock = 192;

    /// <summary>
    /// The second byte of the private network 192.168.0.0/16.
    /// </summary>
    private const byte PrivateOneNineTwoSecond = 168;

    /// <summary>
    /// Reads the primary public IPv4 address of an instance.
    /// </summary>
    /// <param name="addresses">
    /// The <c>ipv4</c> member: every IPv4 address of the instance, or <see langword="null"/>.
    /// </param>
    /// <returns>
    /// The first address that is a real, public IPv4 address, or <see langword="null"/> when there is none.
    /// </returns>
    public static string? Ipv4From(IReadOnlyList<string>? addresses)
    {
        return addresses?.Select(PublicIpv4).FirstOrDefault(address => address is not null);
    }

    /// <summary>
    /// Reads the IPv6 address of an instance.
    /// </summary>
    /// <param name="text">
    /// The <c>ipv6</c> member: an address with its prefix length, such as <c>2001:db8::1/128</c>, or
    /// <see langword="null"/>.
    /// </param>
    /// <returns>
    /// The address without the prefix length, or <see langword="null"/> when the text is missing, not IPv6 or the
    /// unspecified address.
    /// </returns>
    public static string? Ipv6From(string? text)
    {
        var address = text?.Split(PrefixSeparator)[0];
        if (string.IsNullOrWhiteSpace(address) || !address.Contains(Ipv6Separator, StringComparison.Ordinal))
        {
            return null;
        }

        return IPAddress.TryParse(address, out var parsed)
            && parsed.AddressFamily == AddressFamily.InterNetworkV6
            && !parsed.Equals(IPAddress.IPv6Any)
                ? parsed.ToString()
                : null;
    }

    /// <summary>
    /// Reads one IPv4 address and keeps it only when it is public.
    /// </summary>
    /// <param name="text">The address text.</param>
    /// <returns>The address, or <see langword="null"/> when it is not dotted IPv4, unassigned or private.</returns>
    private static string? PublicIpv4(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Count(character => character == Ipv4Separator) != Ipv4DotCount)
        {
            return null;
        }

        if (!IPAddress.TryParse(text, out var address)
            || address.AddressFamily != AddressFamily.InterNetwork
            || address.Equals(IPAddress.Any))
        {
            return null;
        }

        return IsPrivate(address.GetAddressBytes()) ? null : address.ToString();
    }

    /// <summary>
    /// Tells whether the bytes of an IPv4 address lie in a private network.
    /// </summary>
    /// <param name="bytes">The four bytes of the address.</param>
    /// <returns><see langword="true"/> for an address of 10.0.0.0/8, 172.16.0.0/12 or 192.168.0.0/16.</returns>
    private static bool IsPrivate(byte[] bytes)
    {
        return bytes[0] == PrivateTenBlock
            || (bytes[0] == PrivateOneSevenTwoBlock
                && bytes[1] is >= PrivateOneSevenTwoLow and <= PrivateOneSevenTwoHigh)
            || (bytes[0] == PrivateOneNineTwoBlock && bytes[1] == PrivateOneNineTwoSecond);
    }
}
