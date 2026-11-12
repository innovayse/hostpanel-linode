using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// What an instance says about itself.
/// </summary>
public sealed class LinodeInstanceTests
{
    /// <summary>
    /// Builds an instance with a status and tags.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>The instance.</returns>
    private static LinodeInstance Instance(LinodeInstanceStatus status, params string[] tags)
    {
        return new LinodeInstance(7, "web-0142", status, "g6-nanode-1", "us-east", tags, null, null, null, null, null);
    }

    /// <summary>
    /// Only a running or a powered off instance is settled.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="settled">Whether the instance is settled.</param>
    [Theory]
    [InlineData(LinodeInstanceStatus.Running, true)]
    [InlineData(LinodeInstanceStatus.Offline, true)]
    [InlineData(LinodeInstanceStatus.Stopped, true)]
    [InlineData(LinodeInstanceStatus.Booting, false)]
    [InlineData(LinodeInstanceStatus.ShuttingDown, false)]
    [InlineData(LinodeInstanceStatus.Provisioning, false)]
    [InlineData(LinodeInstanceStatus.Busy, false)]
    [InlineData(LinodeInstanceStatus.BillingSuspension, false)]
    [InlineData(LinodeInstanceStatus.Unknown, false)]
    public void IsSettled_DependsOnTheStatus(LinodeInstanceStatus status, bool settled)
    {
        Assert.Equal(settled, Instance(status).IsSettled);
    }

    /// <summary>
    /// An instance that carries the mark of a power off is back in its state only when it runs; an unmarked one is
    /// back as soon as it is settled.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="marked">Whether the instance carries the mark.</param>
    /// <param name="expected">Whether the instance is back in its state.</param>
    [Theory]
    [InlineData(LinodeInstanceStatus.Running, true, true)]
    [InlineData(LinodeInstanceStatus.Offline, true, false)]
    [InlineData(LinodeInstanceStatus.Booting, true, false)]
    [InlineData(LinodeInstanceStatus.Running, false, true)]
    [InlineData(LinodeInstanceStatus.Offline, false, true)]
    [InlineData(LinodeInstanceStatus.Migrating, false, false)]
    public void IsBackInItsState_DependsOnTheStatusAndTheMark(
        LinodeInstanceStatus status,
        bool marked,
        bool expected)
    {
        var instance = marked ? Instance(status, "hostpanel-was-running") : Instance(status);

        Assert.Equal(expected, instance.IsBackInItsState);
    }

    /// <summary>
    /// The power state the host shows follows the status for every status the plugin knows.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="expected">The power state, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(LinodeInstanceStatus.Running, VirtualServerPowerState.Running)]
    [InlineData(LinodeInstanceStatus.Offline, VirtualServerPowerState.Stopped)]
    [InlineData(LinodeInstanceStatus.Stopped, VirtualServerPowerState.Stopped)]
    [InlineData(LinodeInstanceStatus.Provisioning, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Booting, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Rebooting, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Rebuilding, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Migrating, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Cloning, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Restoring, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.Busy, VirtualServerPowerState.Provisioning)]
    [InlineData(LinodeInstanceStatus.BillingSuspension, VirtualServerPowerState.Suspended)]
    [InlineData(LinodeInstanceStatus.ShuttingDown, null)]
    [InlineData(LinodeInstanceStatus.Deleting, null)]
    [InlineData(LinodeInstanceStatus.Unknown, null)]
    public void PowerState_FollowsTheStatus(LinodeInstanceStatus status, VirtualServerPowerState? expected)
    {
        Assert.Equal(expected, Instance(status).PowerState);
    }

    /// <summary>
    /// The suspended tag wins over the status.
    /// </summary>
    [Fact]
    public void PowerState_SuspendedTag_Wins()
    {
        var instance = Instance(LinodeInstanceStatus.Running, LinodeTags.Suspended);

        Assert.True(instance.IsSuspended);
        Assert.Equal(VirtualServerPowerState.Suspended, instance.PowerState);
    }

    /// <summary>
    /// A status value the code does not handle is thrown, not guessed.
    /// </summary>
    [Fact]
    public void PowerState_UnhandledStatus_Throws()
    {
        var instance = Instance((LinodeInstanceStatus)99);

        Assert.Throws<InvalidOperationException>(() => instance.PowerState);
    }

    /// <summary>
    /// The running mark and the reference are read from the instance.
    /// </summary>
    [Fact]
    public void Properties_ReadTheMarkAndTheReference()
    {
        var instance = Instance(LinodeInstanceStatus.Offline, LinodeTags.WasRunning);

        Assert.True(instance.IsAwaitingPowerOn);
        Assert.True(instance.IsPoweredOff);
        Assert.False(instance.IsRunning);
        Assert.Equal("7", instance.Reference);
    }
}
