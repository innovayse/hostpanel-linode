using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The provisioning reference of an instance.
/// </summary>
public sealed class LinodeReferencesTests
{
    /// <summary>
    /// A reference the plugin wrote reads back to the same id.
    /// </summary>
    [Fact]
    public void TryParse_FormattedId_RoundTrips()
    {
        Assert.True(LinodeReferences.TryParse(LinodeReferences.Format(12345678901), out var id));
        Assert.Equal(12345678901, id);
    }

    /// <summary>
    /// Anything but the canonical text of a positive whole number is not a reference.
    /// </summary>
    /// <param name="reference">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("007")]
    [InlineData(" 5")]
    [InlineData("5 ")]
    [InlineData("5/disks")]
    [InlineData("1e3")]
    [InlineData("99999999999999999999")]
    public void TryParse_NotACanonicalPositiveNumber_IsFalse(string? reference)
    {
        Assert.False(LinodeReferences.TryParse(reference, out _));
    }
}
