using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

/// <summary>
/// The paths of the Linode API below its version segment, and the names of the instance actions.
/// </summary>
public static class LinodePaths
{
    /// <summary>
    /// The version segment every path starts with.
    /// </summary>
    public const string Version = "v4";

    /// <summary>
    /// The collection of instances.
    /// </summary>
    public const string Instances = "linode/instances";

    /// <summary>
    /// The collection of plans, which Linode calls types.
    /// </summary>
    public const string Types = "linode/types";

    /// <summary>
    /// The collection of images.
    /// </summary>
    public const string Images = "images";

    /// <summary>
    /// The collection of regions.
    /// </summary>
    public const string Regions = "regions";

    /// <summary>
    /// The part of a path that names the plan stock of a region.
    /// </summary>
    public const string Availability = "availability";

    /// <summary>
    /// The part of a path that names the disks of an instance.
    /// </summary>
    public const string Disks = "disks";

    /// <summary>
    /// The action that powers an instance on.
    /// </summary>
    public const string Boot = "boot";

    /// <summary>
    /// The action that powers an instance off.
    /// </summary>
    public const string Shutdown = "shutdown";

    /// <summary>
    /// The action that restarts an instance.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// The action that moves an instance to another plan.
    /// </summary>
    public const string Resize = "resize";

    /// <summary>
    /// The action that rebuilds an instance from an image.
    /// </summary>
    public const string Rebuild = "rebuild";

    /// <summary>
    /// The action that sets the password of a disk.
    /// </summary>
    public const string Password = "password";

    /// <summary>
    /// Builds the path of one instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <returns>The path.</returns>
    public static string Instance(long id)
    {
        return $"{Instances}/{LinodeReferences.Format(id)}";
    }

    /// <summary>
    /// Builds the path of an action on one instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="action">The name of the action, one of the constants of this class.</param>
    /// <returns>The path.</returns>
    public static string InstanceAction(long id, string action)
    {
        return $"{Instance(id)}/{action}";
    }

    /// <summary>
    /// Builds the path of the disks of one instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <returns>The path.</returns>
    public static string InstanceDisks(long id)
    {
        return $"{Instance(id)}/{Disks}";
    }

    /// <summary>
    /// Builds the path that sets the password of one disk.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="diskId">The platform's id of the disk.</param>
    /// <returns>The path.</returns>
    public static string DiskPassword(long id, long diskId)
    {
        return $"{InstanceDisks(id)}/{LinodeReferences.Format(diskId)}/{Password}";
    }

    /// <summary>
    /// Builds the path of the plan stock of one region.
    /// </summary>
    /// <param name="region">The id of the region, which passed <see cref="LinodeRegions.IsValid"/>.</param>
    /// <returns>The path.</returns>
    public static string RegionAvailability(string region)
    {
        return $"{Regions}/{region}/{Availability}";
    }
}
