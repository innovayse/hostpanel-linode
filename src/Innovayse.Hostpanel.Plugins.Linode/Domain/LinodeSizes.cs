namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// Converts the sizes Linode reports, memory and disk in megabytes and traffic in gigabytes, into bytes, the unit
/// of the host. A megabyte is 1024 * 1024 bytes and a gigabyte is 1024 * 1024 * 1024 bytes.
/// </summary>
public static class LinodeSizes
{
    /// <summary>
    /// The number of bytes in one megabyte as the plugin counts them.
    /// </summary>
    public const long BytesPerMegabyte = 1_048_576;

    /// <summary>
    /// The number of bytes in one gigabyte as the plugin counts them.
    /// </summary>
    public const long BytesPerGigabyte = 1_073_741_824;

    /// <summary>
    /// Converts a memory or disk figure Linode reported in megabytes to whole bytes.
    /// </summary>
    /// <param name="megabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative or too large).
    /// </returns>
    public static long? FromMegabytes(long? megabytes)
    {
        return Scale(megabytes, BytesPerMegabyte);
    }

    /// <summary>
    /// Converts a traffic figure Linode reported in gigabytes to whole bytes.
    /// </summary>
    /// <param name="gigabytes">The figure, or <see langword="null"/> when the answer had none.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when there is no usable figure (missing, negative or too large).
    /// </returns>
    public static long? FromGigabytes(long? gigabytes)
    {
        return Scale(gigabytes, BytesPerGigabyte);
    }

    /// <summary>
    /// Multiplies a figure by the size of its unit.
    /// </summary>
    /// <param name="value">The figure, or <see langword="null"/>.</param>
    /// <param name="bytesPerUnit">The number of bytes in one unit.</param>
    /// <returns>
    /// The size in bytes, or <see langword="null"/> when the figure is missing, negative or would overflow.
    /// </returns>
    private static long? Scale(long? value, long bytesPerUnit)
    {
        if (value is not { } figure || figure < 0 || figure > long.MaxValue / bytesPerUnit)
        {
            return null;
        }

        return figure * bytesPerUnit;
    }
}
