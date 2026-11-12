namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls the plugin makes, used in log lines and exception messages instead of an address, so no
/// instance id or label appears in either.
/// </summary>
public static class LinodeOperations
{
    /// <summary>
    /// Reads one instance.
    /// </summary>
    public const string GetInstance = "get instance";

    /// <summary>
    /// Looks the instances up by label.
    /// </summary>
    public const string FindInstances = "find instances";

    /// <summary>
    /// Reads a page of instances.
    /// </summary>
    public const string ListInstances = "list instances";

    /// <summary>
    /// Reads the plans.
    /// </summary>
    public const string ListPlans = "list plans";

    /// <summary>
    /// Reads which plans a region has in stock.
    /// </summary>
    public const string ListAvailability = "list plan availability";

    /// <summary>
    /// Reads the images.
    /// </summary>
    public const string ListImages = "list images";

    /// <summary>
    /// Creates an instance.
    /// </summary>
    public const string CreateInstance = "create instance";

    /// <summary>
    /// Deletes an instance.
    /// </summary>
    public const string DeleteInstance = "delete instance";

    /// <summary>
    /// Replaces the tags of an instance.
    /// </summary>
    public const string SetTags = "set tags";

    /// <summary>
    /// Powers an instance on.
    /// </summary>
    public const string Boot = "boot";

    /// <summary>
    /// Powers an instance off.
    /// </summary>
    public const string Shutdown = "shutdown";

    /// <summary>
    /// Restarts an instance.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// Moves an instance to another plan.
    /// </summary>
    public const string Resize = "resize";

    /// <summary>
    /// Rebuilds an instance from an image.
    /// </summary>
    public const string Rebuild = "rebuild";

    /// <summary>
    /// Reads the disks of an instance.
    /// </summary>
    public const string ListDisks = "list disks";

    /// <summary>
    /// Sets the password of a disk.
    /// </summary>
    public const string ResetPassword = "reset root password";
}
