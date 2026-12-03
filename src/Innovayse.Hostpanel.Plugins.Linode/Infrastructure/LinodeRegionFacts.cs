namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// The words of <c>GET /regions</c> the plugin reads, as the Linode API documents them.
/// </summary>
internal static class LinodeRegionFacts
{
    /// <summary>
    /// The capability a region lists when instances can be created in it.
    /// </summary>
    public const string InstancesCapability = "Linodes";

    /// <summary>
    /// The status of a region that works normally; the other documented word is <c>outage</c>.
    /// </summary>
    public const string StatusOk = "ok";
}
