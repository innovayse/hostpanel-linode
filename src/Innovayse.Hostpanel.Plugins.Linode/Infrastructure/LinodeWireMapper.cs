using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// The one place the platform's JSON shapes become Domain types. A member the plugin cannot do without (an instance's
/// id or plan) that is missing means the answer is not the platform's, and is thrown instead of guessed.
/// </summary>
internal static class LinodeWireMapper
{
    /// <summary>
    /// Maps an instance.
    /// </summary>
    /// <param name="wire">
    /// The instance as the platform described it, or <see langword="null"/> when the answer held none.
    /// </param>
    /// <returns>The instance.</returns>
    /// <exception cref="LinodeApiException">The instance, its id or its plan is missing.</exception>
    public static LinodeInstance ToInstance(LinodeInstanceWire? wire)
    {
        if (wire is null || wire.Id is not { } id || id <= 0 || string.IsNullOrEmpty(wire.Type))
        {
            throw new LinodeApiException(
                LinodeApiFailureKind.Unexpected,
                "the answer holds an instance without an id or a plan");
        }

        return new LinodeInstance(
            id,
            wire.Label ?? string.Empty,
            LinodeInstanceStatuses.Parse(wire.Status),
            wire.Type,
            wire.Region ?? string.Empty,
            wire.Tags ?? [],
            LinodeAddresses.Ipv4From(wire.Ipv4),
            LinodeAddresses.Ipv6From(wire.Ipv6),
            LinodeSizes.FromMegabytes(wire.Specs?.Memory),
            LinodeSizes.FromMegabytes(wire.Specs?.Disk),
            LinodeSizes.FromGigabytes(wire.Specs?.Transfer),
            wire.Specs?.Vcpus);
    }

    /// <summary>
    /// Maps the statistics and the traffic of an instance. Only the latest processor sample is kept.
    /// </summary>
    /// <param name="stats">The statistics answer.</param>
    /// <param name="transfer">The traffic answer.</param>
    /// <returns>The figures; a figure the answers do not hold is <see langword="null"/>.</returns>
    public static LinodeMetrics ToMetrics(LinodeStatsWire stats, LinodeTransferWire transfer)
    {
        var latest = stats.Data?.Cpu?.LastOrDefault(sample => sample is { Count: 2 });
        var used = transfer.Used is >= 0 ? transfer.Used : null;
        return new LinodeMetrics(latest?[1], used);
    }

    /// <summary>
    /// Maps a plan, leaving it out unless the region has it in stock. A plan the stock list does not name is not
    /// offered.
    /// </summary>
    /// <param name="wire">The plan.</param>
    /// <param name="inStock">The ids of the plans the region has in stock.</param>
    /// <returns>
    /// The plan, or <see langword="null"/> for a plan without an id or one the region does not offer.
    /// </returns>
    public static VirtualServerPlan? ToPlan(LinodeTypeWire wire, ISet<string> inStock)
    {
        if (string.IsNullOrEmpty(wire.Id) || !inStock.Contains(wire.Id))
        {
            return null;
        }

        return new VirtualServerPlan(
            wire.Id,
            wire.Vcpus,
            LinodeSizes.FromMegabytes(wire.Memory),
            LinodeSizes.FromMegabytes(wire.Disk));
    }

    /// <summary>
    /// Maps an image. Its id is the one Linode gives it, such as <c>linode/ubuntu24.04</c>.
    /// </summary>
    /// <param name="wire">The image.</param>
    /// <returns>
    /// The image, or <see langword="null"/> for an image without an id or a name, one Linode does not offer to every
    /// account, one it no longer recommends, or one that cannot be installed yet.
    /// </returns>
    public static VirtualServerImage? ToImage(LinodeImageWire wire)
    {
        if (string.IsNullOrEmpty(wire.Id)
            || string.IsNullOrWhiteSpace(wire.Label)
            || wire.IsPublic != true
            || wire.Deprecated == true
            || !LinodeImageStatuses.IsInstallable(wire.Status))
        {
            return null;
        }

        return new VirtualServerImage(wire.Id, wire.Label);
    }

    /// <summary>
    /// Maps a region to a location without its plans, leaving it out unless instances can be created there now: the
    /// region must offer the <c>Linodes</c> capability and report the status <c>ok</c>. The label is the name; Linode
    /// gives no separate city, so the city is not set. The country code is upper cased and kept only when it is two
    /// ASCII letters.
    /// </summary>
    /// <param name="wire">The region.</param>
    /// <returns>The location, or <see langword="null"/> for a region the plugin leaves out.</returns>
    public static VirtualServerLocation? ToLocation(LinodeRegionWire wire)
    {
        if (wire.Id is not { } id
            || !LinodeRegions.IsValid(id)
            || string.IsNullOrWhiteSpace(wire.Label)
            || wire.Status != LinodeRegionFacts.StatusOk
            || wire.Capabilities?.Contains(LinodeRegionFacts.InstancesCapability, StringComparer.Ordinal) != true)
        {
            return null;
        }

        var country = wire.Country is { Length: 2 } code && code.All(char.IsAsciiLetter)
            ? code.ToUpperInvariant()
            : null;
        return new VirtualServerLocation(id, wire.Label, country, null, null);
    }

    /// <summary>
    /// Collects the plans a region has in stock.
    /// </summary>
    /// <param name="wire">The answer: one entry for each plan of the region.</param>
    /// <param name="region">The id of the region that was asked.</param>
    /// <returns>The ids of the plans the region has in stock.</returns>
    public static HashSet<string> ToStock(List<LinodeAvailabilityWire> wire, string region)
    {
        return wire
            .Where(entry => entry is { Available: true, Region: not null, Plan: not null } && entry.Region == region)
            .Select(entry => entry.Plan)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Maps a page of a list.
    /// </summary>
    /// <typeparam name="TWire">The shape of one item as the platform describes it.</typeparam>
    /// <typeparam name="TItem">The kind of item the plugin keeps.</typeparam>
    /// <param name="wire">The answer.</param>
    /// <param name="map">Maps one item; it answers <see langword="null"/> for an item the plugin leaves out.</param>
    /// <returns>The page.</returns>
    /// <exception cref="LinodeApiException">
    /// The answer does not say where the page stands, or holds an empty item.
    /// </exception>
    public static LinodePage<TItem> ToPage<TWire, TItem>(LinodePageWire<TWire> wire, Func<TWire, TItem?> map)
        where TWire : class
        where TItem : class
    {
        if (wire.Page is not { } page || wire.Pages is not { } pages)
        {
            throw new LinodeApiException(LinodeApiFailureKind.Unexpected, "the answer holds a list without its paging");
        }

        var items = new List<TItem>();
        foreach (var item in wire.Data ?? [])
        {
            if (item is null)
            {
                throw new LinodeApiException(LinodeApiFailureKind.Unexpected, "the answer holds an empty list entry");
            }

            if (map(item) is { } mapped)
            {
                items.Add(mapped);
            }
        }

        return new LinodePage<TItem>(items, LinodePaging.NextCursor(page, pages), wire.Results);
    }
}
