namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Tells which file systems of a Linode disk can hold an installed system. A file system is matched by its exact name.
/// </summary>
public static class LinodeFilesystems
{
    /// <summary>
    /// The name of the ext3 file system.
    /// </summary>
    public const string Ext3 = "ext3";

    /// <summary>
    /// The name of the ext4 file system.
    /// </summary>
    public const string Ext4 = "ext4";

    /// <summary>
    /// Tells whether a disk with a file system can hold an installed system.
    /// </summary>
    /// <param name="filesystem">
    /// The <c>filesystem</c> member of the disk, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns><see langword="true"/> for ext3 and ext4, <see langword="false"/> for anything else.</returns>
    public static bool HoldsSystem(string? filesystem)
    {
        return filesystem is Ext3 or Ext4;
    }
}
