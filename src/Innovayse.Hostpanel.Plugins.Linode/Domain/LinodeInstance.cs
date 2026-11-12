using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// An instance of Linode as far as the plugin needs to know it.
/// </summary>
/// <param name="Id">The platform's id of the instance, a whole number; its text is the provisioning reference.</param>
/// <param name="Label">The label; the plugin sets it to the name the host chose.</param>
/// <param name="Status">The status the platform reports.</param>
/// <param name="PlanId">The id of the plan (the Linode type) the instance runs on.</param>
/// <param name="Region">The id of the region the instance runs in.</param>
/// <param name="Tags">Every tag the instance carries.</param>
/// <param name="Ipv4Address">
/// The primary public IPv4 address, or <see langword="null"/> when the instance has none.
/// </param>
/// <param name="Ipv6Address">The IPv6 address, or <see langword="null"/> when the instance has none.</param>
/// <param name="MemoryBytes">
/// The memory of the plan in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="DiskBytes">
/// The disk of the plan in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="BandwidthBytes">
/// The traffic the plan allows in a month in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
public sealed record LinodeInstance(
    long Id,
    string Label,
    LinodeInstanceStatus Status,
    string PlanId,
    string Region,
    IReadOnlyList<string> Tags,
    string? Ipv4Address,
    string? Ipv6Address,
    long? MemoryBytes,
    long? DiskBytes,
    long? BandwidthBytes)
{
    /// <summary>
    /// Gets the provisioning reference of the instance: its id as text.
    /// </summary>
    public string Reference => LinodeReferences.Format(Id);

    /// <summary>
    /// Gets a value indicating whether the host suspended the instance.
    /// </summary>
    public bool IsSuspended => LinodeTags.IsSuspended(Tags);

    /// <summary>
    /// Gets a value indicating whether the instance carries the mark of an operation that powers it off and has yet to
    /// power it on again.
    /// </summary>
    public bool IsAwaitingPowerOn => LinodeTags.WasRunningBeforeChange(Tags);

    /// <summary>
    /// Gets a value indicating whether the instance is powered on.
    /// </summary>
    public bool IsRunning => Status == LinodeInstanceStatus.Running;

    /// <summary>
    /// Gets a value indicating whether the instance is powered off.
    /// </summary>
    public bool IsPoweredOff => Status is LinodeInstanceStatus.Offline or LinodeInstanceStatus.Stopped;

    /// <summary>
    /// Gets a value indicating whether the instance is in no change of state, so an operation can act on it.
    /// </summary>
    public bool IsSettled => IsRunning || IsPoweredOff;

    /// <summary>
    /// Gets a value indicating whether the instance is settled in the state it had before an operation powered it off:
    /// it runs when it carries the mark of that operation, and any settled state will do when it carries none.
    /// </summary>
    public bool IsBackInItsState => IsSettled && (!IsAwaitingPowerOn || IsRunning);

    /// <summary>
    /// Gets the power state the host shows: suspended wins over the platform's status; a state in between is shown as
    /// provisioning.
    /// </summary>
    /// <exception cref="InvalidOperationException">The status is a value this code does not handle.</exception>
    public VirtualServerPowerState? PowerState
    {
        get
        {
            if (IsSuspended)
            {
                return VirtualServerPowerState.Suspended;
            }

            return Status switch
            {
                LinodeInstanceStatus.Running => VirtualServerPowerState.Running,
                LinodeInstanceStatus.Offline or LinodeInstanceStatus.Stopped => VirtualServerPowerState.Stopped,
                LinodeInstanceStatus.BillingSuspension => VirtualServerPowerState.Suspended,
                LinodeInstanceStatus.Provisioning
                    or LinodeInstanceStatus.Booting
                    or LinodeInstanceStatus.Rebooting
                    or LinodeInstanceStatus.Rebuilding
                    or LinodeInstanceStatus.Migrating
                    or LinodeInstanceStatus.Cloning
                    or LinodeInstanceStatus.Restoring
                    or LinodeInstanceStatus.Busy => VirtualServerPowerState.Provisioning,
                LinodeInstanceStatus.ShuttingDown
                    or LinodeInstanceStatus.Deleting
                    or LinodeInstanceStatus.Unknown => null,
                _ => throw new InvalidOperationException("The instance has a status this code does not handle."),
            };
        }
    }
}
