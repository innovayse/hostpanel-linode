using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The keys of the plugin store that hold the marks of an instance.
/// </summary>
public sealed class LinodeMarkKeysTests
{
    /// <summary>
    /// A key names the instance and the mark, and the two marks of one instance have different keys.
    /// </summary>
    [Fact]
    public void For_NamesTheInstanceAndTheMark()
    {
        Assert.Equal("instance:1042:suspended", LinodeMarkKeys.For(1042, LinodeMark.Suspended));
        Assert.Equal("instance:1042:was-running", LinodeMarkKeys.For(1042, LinodeMark.WasRunning));
    }

    /// <summary>
    /// Every key is one the host's store accepts, whatever the id.
    /// </summary>
    /// <param name="id">The id of the instance.</param>
    [Theory]
    [InlineData(1L)]
    [InlineData(1042L)]
    [InlineData(long.MaxValue)]
    public void For_EveryMark_IsAValidStoreKey(long id)
    {
        foreach (var mark in Enum.GetValues<LinodeMark>())
        {
            Assert.True(PluginStoreKeys.IsValidKey(LinodeMarkKeys.For(id, mark)));
        }
    }

    /// <summary>
    /// A mark this code does not know is thrown, not turned into a key.
    /// </summary>
    [Fact]
    public void For_UnknownMark_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => LinodeMarkKeys.For(7, (LinodeMark)99));
    }
}
