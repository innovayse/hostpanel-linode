namespace Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

/// <summary>
/// The <c>status</c> Linode reports for an instance. The values start at 1; a word the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
public enum LinodeInstanceStatus
{
    /// <summary>
    /// The instance is powered on.
    /// </summary>
    Running = 1,

    /// <summary>
    /// The instance is powered off.
    /// </summary>
    Offline = 2,

    /// <summary>
    /// The instance is powered off and stays so until it is booted.
    /// </summary>
    Stopped = 3,

    /// <summary>
    /// The instance is booting.
    /// </summary>
    Booting = 4,

    /// <summary>
    /// The instance is restarting.
    /// </summary>
    Rebooting = 5,

    /// <summary>
    /// The instance is shutting down.
    /// </summary>
    ShuttingDown = 6,

    /// <summary>
    /// The instance is being created.
    /// </summary>
    Provisioning = 7,

    /// <summary>
    /// Another operation holds the instance.
    /// </summary>
    Busy = 8,

    /// <summary>
    /// The instance is being deleted.
    /// </summary>
    Deleting = 9,

    /// <summary>
    /// The instance is being moved to another host, which is also what a plan change does.
    /// </summary>
    Migrating = 10,

    /// <summary>
    /// The instance is being rebuilt from an image.
    /// </summary>
    Rebuilding = 11,

    /// <summary>
    /// The instance is being cloned.
    /// </summary>
    Cloning = 12,

    /// <summary>
    /// The instance is being restored from a backup.
    /// </summary>
    Restoring = 13,

    /// <summary>
    /// Linode itself holds the instance back for billing.
    /// </summary>
    BillingSuspension = 14,

    /// <summary>
    /// The platform reported a word the plugin does not know, or none.
    /// </summary>
    Unknown = 15,
}
