using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The rule for an instance name.
/// </summary>
public sealed class LinodeNamesTests
{
    /// <summary>
    /// Names that follow the rule are valid.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("web")]
    [InlineData("web-0142")]
    [InlineData("a_b.c-d1")]
    public void IsValid_NameThatFollowsTheRule_IsTrue(string name)
    {
        Assert.True(LinodeNames.IsValid(name));
    }

    /// <summary>
    /// Names that are too short, too long, start with a digit or a separator, end with a separator, hold two
    /// separators in a row, or hold a character outside the lower case subset are invalid.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("0abc")]
    [InlineData("9web")]
    [InlineData("-web")]
    [InlineData("_web")]
    [InlineData("web-")]
    [InlineData("web--01")]
    [InlineData("web-.01")]
    [InlineData("Web-01")]
    [InlineData("web 01")]
    [InlineData("web/01")]
    [InlineData("web\n01")]
    public void IsValid_NameThatBreaksTheRule_IsFalse(string? name)
    {
        Assert.False(LinodeNames.IsValid(name));
    }

    /// <summary>
    /// The length limits are inclusive.
    /// </summary>
    [Fact]
    public void IsValid_LengthLimits_AreInclusive()
    {
        Assert.True(LinodeNames.IsValid(new string('a', LinodeNames.MaxLength)));
        Assert.False(LinodeNames.IsValid(new string('a', LinodeNames.MaxLength + 1)));
        Assert.True(LinodeNames.IsValid(new string('a', LinodeNames.MinLength)));
    }
}
