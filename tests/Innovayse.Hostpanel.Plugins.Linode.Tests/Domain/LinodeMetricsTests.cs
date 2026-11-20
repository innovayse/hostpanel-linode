using Innovayse.Hostpanel.Plugins.Linode.Domain;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// The live figures of an instance.
/// </summary>
public sealed class LinodeMetricsTests
{
    /// <summary>
    /// The sample is a share of the virtual processors of the plan.
    /// </summary>
    /// <param name="sample">The raw sample.</param>
    /// <param name="vcpus">The number of virtual processors.</param>
    /// <param name="expected">The load the host shows.</param>
    [Theory]
    [InlineData(0d, 1, 0d)]
    [InlineData(40d, 1, 40d)]
    [InlineData(150d, 2, 75d)]
    [InlineData(400d, 4, 100d)]
    [InlineData(900d, 2, 100d)]
    public void CpuPercent_DividesBySizeOfThePlanAndStopsAtOneHundred(double sample, int vcpus, double expected)
    {
        Assert.Equal(expected, new LinodeMetrics(sample, null).CpuPercent(vcpus));
    }

    /// <summary>
    /// A load is not invented from a missing sample, an unknown processor count or a sample that is no usable number.
    /// </summary>
    /// <param name="sample">The raw sample, or <see langword="null"/>.</param>
    /// <param name="vcpus">The number of virtual processors, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null, 2)]
    [InlineData(10d, null)]
    [InlineData(10d, 0)]
    [InlineData(-1d, 1)]
    [InlineData(double.NaN, 1)]
    [InlineData(double.PositiveInfinity, 1)]
    public void CpuPercent_WithoutUsableInput_IsNull(double? sample, int? vcpus)
    {
        Assert.Null(new LinodeMetrics(sample, null).CpuPercent(vcpus));
    }
}
