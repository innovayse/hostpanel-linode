using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// The files of the repository the tests read as they are written there, and the reading of an image header. It is the
/// one place that finds the repository root, reads the manifest and measures a WebP picture.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>
    /// The folder of the plugin project below <c>src</c>.
    /// </summary>
    public const string ProjectFolder = "Innovayse.Hostpanel.Plugins.Linode";

    /// <summary>
    /// The shortest header a WebP image can be measured from, in bytes.
    /// </summary>
    private const int MinWebpBytes = 30;

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file lies above the test output.</exception>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Builds the path of a file below the repository root.
    /// </summary>
    /// <param name="parts">The folders and the file name.</param>
    /// <returns>The absolute path.</returns>
    public static string FilePath(params string[] parts)
    {
        return Path.Combine([Root(), .. parts]);
    }

    /// <summary>
    /// Builds the path of a file of the plugin project.
    /// </summary>
    /// <param name="parts">The folders and the file name below the project folder.</param>
    /// <returns>The absolute path.</returns>
    public static string ProjectFilePath(params string[] parts)
    {
        return Path.Combine([Root(), "src", ProjectFolder, .. parts]);
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(ProjectFilePath("plugin.json"));
    }

    /// <summary>
    /// Parses the manifest as written in the repository.
    /// </summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>
    /// Reads the pixel size of a WebP image from its header.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpBytes
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        switch (Encoding.ASCII.GetString(bytes, 12, 4))
        {
            case "VP8 ":
                return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, 21);
                return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
            case "VP8X":
                return (
                    (bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1,
                    (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1);
            default:
                return null;
        }
    }
}
