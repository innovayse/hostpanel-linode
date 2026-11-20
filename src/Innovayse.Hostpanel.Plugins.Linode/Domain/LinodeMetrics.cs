namespace Innovayse.Hostpanel.Plugins.Linode.Domain;

/// <summary>
/// The live figures Linode reports for one instance, as the platform gave them.
/// </summary>
/// <param name="CpuSample">
/// The latest processor sample, in percent of one virtual processor (so it can pass 100 on a plan with several), or
/// <see langword="null"/> when the platform has no sample yet.
/// </param>
/// <param name="TransferUsedBytes">
/// The traffic the instance used this month in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
public sealed record LinodeMetrics(double? CpuSample, long? TransferUsedBytes)
{
    /// <summary>
    /// Works out the processor load as a percentage of what the plan gives, which the host shows as 0 to 100.
    /// </summary>
    /// <param name="vcpus">The number of virtual processors of the plan, or <see langword="null"/> when unknown.</param>
    /// <returns>
    /// The load between 0 and 100, or <see langword="null"/> when there is no sample, no usable processor count or the
    /// sample is not a finite, non negative number.
    /// </returns>
    public double? CpuPercent(int? vcpus)
    {
        if (CpuSample is not { } sample || vcpus is not > 0 || !double.IsFinite(sample) || sample < 0)
        {
            return null;
        }

        return Math.Min(100d, sample / vcpus.Value);
    }
}
