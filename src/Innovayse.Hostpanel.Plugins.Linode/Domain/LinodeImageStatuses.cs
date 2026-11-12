namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Tells which <c>status</c> words of a Linode image mean the image can be installed. A word is matched by its exact
/// name.
/// </summary>
public static class LinodeImageStatuses
{
    /// <summary>
    /// The word for an image that is ready to be installed.
    /// </summary>
    public const string Available = "available";

    /// <summary>
    /// Tells whether an image with a status can be installed.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of the image, or <see langword="null"/> when there is none.
    /// </param>
    /// <returns><see langword="true"/> only for an image that is available.</returns>
    public static bool IsInstallable(string? status)
    {
        return status == Available;
    }
}
