using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The rule for a region id.
/// </summary>
public sealed class LinodeRegionsTests
{
    /// <summary>
    /// Ids of the platform's shape are valid.
    /// </summary>
    /// <param name="region">The id.</param>
    [Theory]
    [InlineData("us-east")]
    [InlineData("fr-par")]
    [InlineData("id-cgk")]
    [InlineData("us-iad2")]
    public void IsValid_RegionId_IsTrue(string region)
    {
        Assert.True(LinodeRegions.IsValid(region));
    }

    /// <summary>
    /// Ids that could change an address or are not of the platform's shape are invalid.
    /// </summary>
    /// <param name="region">The id.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("US-EAST")]
    [InlineData("1-east")]
    [InlineData("-east")]
    [InlineData("us east")]
    [InlineData("us/../east")]
    [InlineData("us-east?x=1")]
    public void IsValid_NotARegionId_IsFalse(string? region)
    {
        Assert.False(LinodeRegions.IsValid(region));
    }

    /// <summary>
    /// The length limit is inclusive.
    /// </summary>
    [Fact]
    public void IsValid_LengthLimit_IsInclusive()
    {
        Assert.True(LinodeRegions.IsValid(new string('a', LinodeRegions.MaxLength)));
        Assert.False(LinodeRegions.IsValid(new string('a', LinodeRegions.MaxLength + 1)));
    }
}
