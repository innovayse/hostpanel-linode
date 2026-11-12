using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Reads the <c>status</c> words of a Linode instance. A word is matched by its exact name; nothing else is accepted.
/// </summary>
public static class LinodeInstanceStatuses
{
    /// <summary>
    /// The word for a powered on instance.
    /// </summary>
    public const string Running = "running";

    /// <summary>
    /// The word for a powered off instance.
    /// </summary>
    public const string Offline = "offline";

    /// <summary>
    /// The word for an instance that is powered off and stays so.
    /// </summary>
    public const string Stopped = "stopped";

    /// <summary>
    /// The word for an instance that is booting.
    /// </summary>
    public const string Booting = "booting";

    /// <summary>
    /// The word for an instance that is restarting.
    /// </summary>
    public const string Rebooting = "rebooting";

    /// <summary>
    /// The word for an instance that is shutting down.
    /// </summary>
    public const string ShuttingDown = "shutting_down";

    /// <summary>
    /// The word for an instance that is being created.
    /// </summary>
    public const string Provisioning = "provisioning";

    /// <summary>
    /// The word for an instance another operation holds.
    /// </summary>
    public const string Busy = "busy";

    /// <summary>
    /// The word for an instance that is being deleted.
    /// </summary>
    public const string Deleting = "deleting";

    /// <summary>
    /// The word for an instance that is being moved to another host. The platform documents a plan change as such a
    /// move, and the status list has no word of its own for it.
    /// </summary>
    public const string Migrating = "migrating";

    /// <summary>
    /// The word for an instance that is being rebuilt.
    /// </summary>
    public const string Rebuilding = "rebuilding";

    /// <summary>
    /// The word for an instance that is being cloned.
    /// </summary>
    public const string Cloning = "cloning";

    /// <summary>
    /// The word for an instance that is being restored from a backup.
    /// </summary>
    public const string Restoring = "restoring";

    /// <summary>
    /// The word for an instance Linode holds back for billing.
    /// </summary>
    public const string BillingSuspension = "billing_suspension";

    /// <summary>
    /// Reads a status word.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of an instance, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>The status; <see cref="LinodeInstanceStatus.Unknown"/> for a word the plugin does not know.</returns>
    public static LinodeInstanceStatus Parse(string? status)
    {
        return status switch
        {
            Running => LinodeInstanceStatus.Running,
            Offline => LinodeInstanceStatus.Offline,
            Stopped => LinodeInstanceStatus.Stopped,
            Booting => LinodeInstanceStatus.Booting,
            Rebooting => LinodeInstanceStatus.Rebooting,
            ShuttingDown => LinodeInstanceStatus.ShuttingDown,
            Provisioning => LinodeInstanceStatus.Provisioning,
            Busy => LinodeInstanceStatus.Busy,
            Deleting => LinodeInstanceStatus.Deleting,
            Migrating => LinodeInstanceStatus.Migrating,
            Rebuilding => LinodeInstanceStatus.Rebuilding,
            Cloning => LinodeInstanceStatus.Cloning,
            Restoring => LinodeInstanceStatus.Restoring,
            BillingSuspension => LinodeInstanceStatus.BillingSuspension,
            _ => LinodeInstanceStatus.Unknown,
        };
    }
}
