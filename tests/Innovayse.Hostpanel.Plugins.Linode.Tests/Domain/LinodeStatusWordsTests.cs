using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The vendor words the plugin reads by their exact names.
/// </summary>
public sealed class LinodeStatusWordsTests
{
    /// <summary>
    /// Every status word of the platform maps to its status.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="expected">The status.</param>
    [Theory]
    [InlineData("running", LinodeInstanceStatus.Running)]
    [InlineData("offline", LinodeInstanceStatus.Offline)]
    [InlineData("stopped", LinodeInstanceStatus.Stopped)]
    [InlineData("booting", LinodeInstanceStatus.Booting)]
    [InlineData("rebooting", LinodeInstanceStatus.Rebooting)]
    [InlineData("shutting_down", LinodeInstanceStatus.ShuttingDown)]
    [InlineData("provisioning", LinodeInstanceStatus.Provisioning)]
    [InlineData("busy", LinodeInstanceStatus.Busy)]
    [InlineData("deleting", LinodeInstanceStatus.Deleting)]
    [InlineData("migrating", LinodeInstanceStatus.Migrating)]
    [InlineData("rebuilding", LinodeInstanceStatus.Rebuilding)]
    [InlineData("cloning", LinodeInstanceStatus.Cloning)]
    [InlineData("restoring", LinodeInstanceStatus.Restoring)]
    [InlineData("billing_suspension", LinodeInstanceStatus.BillingSuspension)]
    public void Parse_KnownWord_IsTheStatus(string word, LinodeInstanceStatus expected)
    {
        Assert.Equal(expected, LinodeInstanceStatuses.Parse(word));
    }

    /// <summary>
    /// A number, a list, another case or no word is unknown: the parser is not a lenient enum parser.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Running")]
    [InlineData("1")]
    [InlineData("running,offline")]
    [InlineData("surprise")]
    public void Parse_AnythingElse_IsUnknown(string? word)
    {
        Assert.Equal(LinodeInstanceStatus.Unknown, LinodeInstanceStatuses.Parse(word));
    }

    /// <summary>
    /// Only an available image can be installed.
    /// </summary>
    /// <param name="status">The word.</param>
    /// <param name="expected">Whether the image can be installed.</param>
    [Theory]
    [InlineData("available", true)]
    [InlineData("creating", false)]
    [InlineData("Available", false)]
    [InlineData(null, false)]
    public void ImageStatus_IsInstallableOnlyWhenAvailable(string? status, bool expected)
    {
        Assert.Equal(expected, LinodeImageStatuses.IsInstallable(status));
    }

    /// <summary>
    /// Only ext3 and ext4 disks hold a system.
    /// </summary>
    /// <param name="filesystem">The word.</param>
    /// <param name="expected">Whether the disk holds a system.</param>
    [Theory]
    [InlineData("ext4", true)]
    [InlineData("ext3", true)]
    [InlineData("swap", false)]
    [InlineData("raw", false)]
    [InlineData("initrd", false)]
    [InlineData(null, false)]
    public void Filesystem_HoldsASystemOnlyForExt(string? filesystem, bool expected)
    {
        Assert.Equal(expected, LinodeFilesystems.HoldsSystem(filesystem));
    }
}
