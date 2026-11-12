namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// A disk of a Linode instance as far as the plugin needs to know it: which one holds the system, because that is the
/// disk whose root password a reset changes.
/// </summary>
/// <param name="Id">The platform's id of the disk.</param>
/// <param name="HoldsSystem">
/// Whether the disk has a file system a system is installed on, which excludes swap, raw and initrd disks.
/// </param>
public sealed record LinodeDisk(long Id, bool HoldsSystem);
