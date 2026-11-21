using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The product options of a create: their defaults, their two words each, and what is refused.
/// </summary>
public sealed class LinodeProductOptionsTests
{
    /// <summary>
    /// With no option set, the backups are off and the instance is booted.
    /// </summary>
    [Fact]
    public void Parse_NoOptions_GivesTheDefaults()
    {
        Assert.Equal(LinodeInstanceOptions.Default, LinodeProductOptions.Parse(null));
        Assert.Equal(LinodeInstanceOptions.Default, LinodeProductOptions.Parse(new Dictionary<string, string>()));
        Assert.False(LinodeInstanceOptions.Default.BackupsEnabled);
        Assert.True(LinodeInstanceOptions.Default.Booted);
    }

    /// <summary>
    /// Each option reads from its two words and leaves the other one at its default.
    /// </summary>
    /// <param name="key">The option name.</param>
    /// <param name="word">The word.</param>
    /// <param name="backups">The expected backups choice.</param>
    /// <param name="booted">The expected boot choice.</param>
    [Theory]
    [InlineData("backups", "enabled", true, true)]
    [InlineData("backups", "disabled", false, true)]
    [InlineData("booted", "true", false, true)]
    [InlineData("booted", "false", false, false)]
    public void Parse_KnownWord_IsRead(string key, string word, bool backups, bool booted)
    {
        var parsed = LinodeProductOptions.Parse(new Dictionary<string, string> { [key] = word });

        Assert.Equal(new LinodeInstanceOptions(backups, booted), parsed);
    }

    /// <summary>
    /// Both options can be set together.
    /// </summary>
    [Fact]
    public void Parse_BothOptions_AreRead()
    {
        var parsed = LinodeProductOptions.Parse(
            new Dictionary<string, string> { ["backups"] = "enabled", ["booted"] = "false" });

        Assert.Equal(new LinodeInstanceOptions(true, false), parsed);
    }

    /// <summary>
    /// A word that is not one of the two, in another case or a number, is refused.
    /// </summary>
    /// <param name="key">The option name.</param>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("backups", "Enabled")]
    [InlineData("backups", "true")]
    [InlineData("booted", "True")]
    [InlineData("booted", "1")]
    [InlineData("booted", "enabled")]
    public void Parse_UnknownWord_IsRefused(string key, string word)
    {
        Assert.Null(LinodeProductOptions.Parse(new Dictionary<string, string> { [key] = word }));
    }

    /// <summary>
    /// A known option with an empty or blank value is not set, the same as an absent one, so the default stays.
    /// </summary>
    /// <param name="key">The option name.</param>
    /// <param name="word">The empty or blank value.</param>
    [Theory]
    [InlineData("backups", "")]
    [InlineData("booted", "")]
    [InlineData("backups", "  ")]
    public void Parse_EmptyValue_IsNotSet(string key, string word)
    {
        var parsed = LinodeProductOptions.Parse(new Dictionary<string, string> { [key] = word });

        Assert.Equal(LinodeInstanceOptions.Default, parsed);
    }

    /// <summary>
    /// An option the plugin does not know is left alone.
    /// </summary>
    [Fact]
    public void Parse_UnknownOption_IsIgnored()
    {
        var parsed = LinodeProductOptions.Parse(new Dictionary<string, string> { ["region"] = "eu" });

        Assert.Equal(LinodeInstanceOptions.Default, parsed);
    }
}
