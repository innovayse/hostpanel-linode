namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// One plan the fake Linode offers.
/// </summary>
/// <param name="Id">The id of the plan.</param>
/// <param name="Cpu">The number of virtual processors.</param>
/// <param name="RamMegabytes">The memory in megabytes.</param>
/// <param name="DiskMegabytes">The disk in megabytes.</param>
/// <param name="Regions">The ids of the regions that have the plan in stock.</param>
/// <param name="SoldOut">The ids of the regions that list the plan but have none left.</param>
internal sealed record FakePlan(
    string Id,
    int Cpu,
    int RamMegabytes,
    int DiskMegabytes,
    string[] Regions,
    string[] SoldOut);
