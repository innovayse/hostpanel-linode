using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Storage;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Infrastructure;

/// <summary>
/// The marks of the instances in the host's plugin store.
/// </summary>
public sealed class LinodeMarkStoreTests
{
    /// <summary>
    /// Gets the store the marks are kept in.
    /// </summary>
    private InMemoryPluginStore Backing { get; } = new();

    /// <summary>
    /// Builds the store of marks over the backing store.
    /// </summary>
    /// <returns>The store of marks.</returns>
    private LinodeMarkStore Marks()
    {
        return new LinodeMarkStore(Backing);
    }

    /// <summary>
    /// A mark that was never set is not set.
    /// </summary>
    [Fact]
    public async Task IsSet_NeverSet_IsFalse()
    {
        Assert.False(await Marks().IsSetAsync(1001, LinodeMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Setting a mark writes the key named by the domain, and setting it again changes nothing.
    /// </summary>
    [Fact]
    public async Task Set_Present_WritesTheKeyOnceHoweverOftenItIsRepeated()
    {
        var marks = Marks();

        await marks.SetAsync(1001, LinodeMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(1001, LinodeMark.Suspended, true, CancellationToken.None);

        Assert.True(await marks.IsSetAsync(1001, LinodeMark.Suspended, CancellationToken.None));
        Assert.Equal(
            LinodeMarkKeys.SetValue,
            await Backing.GetAsync(LinodeMarkKeys.For(1001, LinodeMark.Suspended), CancellationToken.None));
    }

    /// <summary>
    /// Clearing a mark removes it, leaves the other mark and the other instance alone, and is safe to repeat.
    /// </summary>
    [Fact]
    public async Task Set_Absent_RemovesOnlyThatMark()
    {
        var marks = Marks();
        await marks.SetAsync(1001, LinodeMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(1001, LinodeMark.WasRunning, true, CancellationToken.None);
        await marks.SetAsync(1002, LinodeMark.Suspended, true, CancellationToken.None);

        await marks.SetAsync(1001, LinodeMark.Suspended, false, CancellationToken.None);
        await marks.SetAsync(1001, LinodeMark.Suspended, false, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(1001, LinodeMark.Suspended, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(1001, LinodeMark.WasRunning, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(1002, LinodeMark.Suspended, CancellationToken.None));
    }

    /// <summary>
    /// Clearing an instance removes every mark of it and none of another instance.
    /// </summary>
    [Fact]
    public async Task Clear_RemovesEveryMarkOfTheInstanceOnly()
    {
        var marks = Marks();
        await marks.SetAsync(1001, LinodeMark.Suspended, true, CancellationToken.None);
        await marks.SetAsync(1001, LinodeMark.WasRunning, true, CancellationToken.None);
        await marks.SetAsync(1002, LinodeMark.WasRunning, true, CancellationToken.None);

        await marks.ClearAsync(1001, CancellationToken.None);

        Assert.False(await marks.IsSetAsync(1001, LinodeMark.Suspended, CancellationToken.None));
        Assert.False(await marks.IsSetAsync(1001, LinodeMark.WasRunning, CancellationToken.None));
        Assert.True(await marks.IsSetAsync(1002, LinodeMark.WasRunning, CancellationToken.None));
    }
}
