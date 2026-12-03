using System.Globalization;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// Calls one Linode account over the client the host's transport provides. Reads are GET; every change is a POST
/// or DELETE with a JSON body, so no secret is ever in an address. A call that starts a change returns only after the
/// change has happened; a clear, final refusal is a failed result, and any other unexpected answer is thrown (see
/// <see cref="LinodeSender"/> and <see cref="LinodeWaiter"/>).
/// </summary>
internal sealed class LinodeApiClient : ILinodeApi
{
    /// <summary>
    /// Whether an instance is booted once it is rebuilt.
    /// </summary>
    private const bool BootAfterwards = true;

    /// <summary>
    /// Whether the disks of an instance grow with a larger plan.
    /// </summary>
    private const bool GrowDisks = true;

    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly LinodeSender _sender;

    /// <summary>
    /// Waits for the changes the calls start.
    /// </summary>
    private readonly LinodeWaiter _waiter;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the token to sign with.</param>
    /// <param name="time">The clock the waits for a change are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public LinodeApiClient(
        HttpClient http,
        LinodeEndpoint endpoint,
        TimeProvider time,
        ILogger logger,
        LinodeLimits limits)
    {
        _sender = new LinodeSender(http, endpoint, logger, limits, time);
        _waiter = new LinodeWaiter(GetInstanceAsync, time);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodeInstance>> GetInstanceAsync(long id, CancellationToken ct)
    {
        var call = LinodeCall.Get(LinodeOperations.GetInstance, LinodePaths.Instance(id), []);
        var reply = await _sender.SendAsync<LinodeInstanceWire>(call, ct);
        return reply.Failure is { } failure
            ? LinodeResult<LinodeInstance>.Fail(failure)
            : LinodeResult<LinodeInstance>.Accept(LinodeWireMapper.ToInstance(reply.Value));
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodeMetrics>> GetMetricsAsync(long id, CancellationToken ct)
    {
        var statsCall = LinodeCall.Get(
            LinodeOperations.GetStats,
            LinodePaths.InstanceAction(id, LinodePaths.Stats),
            []);
        var stats = await _sender.SendAsync<LinodeStatsWire>(statsCall, ct);
        if (stats.Failure is { } statsFailure)
        {
            return LinodeResult<LinodeMetrics>.Fail(statsFailure);
        }

        var transferCall = LinodeCall.Get(
            LinodeOperations.GetTransfer,
            LinodePaths.InstanceAction(id, LinodePaths.Transfer),
            []);
        var transfer = await _sender.SendAsync<LinodeTransferWire>(transferCall, ct);
        return transfer.Failure is { } transferFailure
            ? LinodeResult<LinodeMetrics>.Fail(transferFailure)
            : LinodeResult<LinodeMetrics>.Accept(LinodeWireMapper.ToMetrics(stats.Value, transfer.Value));
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<IReadOnlyList<LinodeInstance>>> FindInstancesByLabelAsync(
        string label,
        CancellationToken ct)
    {
        var filter = new LinodeLabelFilterWire(label);
        var found = await ReadAllAsync<LinodeInstanceWire, LinodeInstance>(
            query => LinodeCall.Get(LinodeOperations.FindInstances, LinodePaths.Instances, query, filter),
            LinodeWireMapper.ToInstance,
            ct);
        return found.Failure is { } failure
            ? LinodeResult<IReadOnlyList<LinodeInstance>>.Fail(failure)
            : LinodeResult<IReadOnlyList<LinodeInstance>>.Accept(
                found.Value.Where(instance => instance.Label == label).ToList());
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodePage<LinodeInstance>>> ListInstancesAsync(string? cursor, CancellationToken ct)
    {
        var call = LinodeCall.Get(LinodeOperations.ListInstances, LinodePaths.Instances, PageQuery(cursor));
        var reply = await _sender.SendAsync<LinodePageWire<LinodeInstanceWire>>(call, ct);
        return reply.Failure is { } failure
            ? LinodeResult<LinodePage<LinodeInstance>>.Fail(failure)
            : LinodeResult<LinodePage<LinodeInstance>>.Accept(
                LinodeWireMapper.ToPage<LinodeInstanceWire, LinodeInstance>(reply.Value, LinodeWireMapper.ToInstance));
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(
        string region,
        CancellationToken ct)
    {
        var stock = await StockAsync(region, ct);
        if (stock.Failure is { } stockFailure)
        {
            return LinodeResult<IReadOnlyList<VirtualServerPlan>>.Fail(stockFailure);
        }

        if (stock.Value.Count == 0)
        {
            return LinodeResult<IReadOnlyList<VirtualServerPlan>>.Accept([]);
        }

        var plans = await ReadPlansAsync(ct);
        return plans.Failure is { } failure
            ? LinodeResult<IReadOnlyList<VirtualServerPlan>>.Fail(failure)
            : LinodeResult<IReadOnlyList<VirtualServerPlan>>.Accept(InStock(plans.Value, stock.Value));
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct)
    {
        var regions = await ReadAllAsync<LinodeRegionWire, VirtualServerLocation>(
            query => LinodeCall.Get(LinodeOperations.ListRegions, LinodePaths.Regions, query),
            LinodeWireMapper.ToLocation,
            ct);
        if (regions.Failure is { } regionFailure)
        {
            return LinodeResult<IReadOnlyList<VirtualServerLocation>>.Fail(regionFailure);
        }

        var unique = regions.Value.DistinctBy(location => location.Id).ToList();
        if (unique.Count == 0)
        {
            return LinodeResult<IReadOnlyList<VirtualServerLocation>>.Accept([]);
        }

        // The plans are read once and matched against the stock list of each region.
        var plans = await ReadPlansAsync(ct);
        if (plans.Failure is { } planFailure)
        {
            return LinodeResult<IReadOnlyList<VirtualServerLocation>>.Fail(planFailure);
        }

        var locations = new List<VirtualServerLocation>(unique.Count);
        foreach (var location in unique)
        {
            var stock = await StockAsync(location.Id, ct);
            if (stock.Failure is { } stockFailure)
            {
                return LinodeResult<IReadOnlyList<VirtualServerLocation>>.Fail(stockFailure);
            }

            var available = InStock(plans.Value, stock.Value).Select(plan => plan.Name).ToList();
            locations.Add(location with { AvailablePlans = available });
        }

        return LinodeResult<IReadOnlyList<VirtualServerLocation>>.Accept(locations);
    }

    /// <summary>
    /// Reads every plan of the account, as the platform describes it.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans, or the refusal.</returns>
    private Task<LinodeResult<IReadOnlyList<LinodeTypeWire>>> ReadPlansAsync(CancellationToken ct)
    {
        return ReadAllAsync<LinodeTypeWire, LinodeTypeWire>(
            query => LinodeCall.Get(LinodeOperations.ListPlans, LinodePaths.Types, query),
            wire => wire,
            ct);
    }

    /// <summary>
    /// Reads the ids of the plans a region has in stock from <c>GET /regions/{region}/availability</c>.
    /// </summary>
    /// <param name="region">The id of the region, which passed <see cref="LinodeRegions.IsValid"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The ids; empty for a region the platform does not know.</returns>
    private async Task<LinodeResult<HashSet<string>>> StockAsync(string region, CancellationToken ct)
    {
        var call = LinodeCall.Get(LinodeOperations.ListAvailability, LinodePaths.RegionAvailability(region), []);
        var stock = await _sender.SendAsync<List<LinodeAvailabilityWire>>(call, ct);
        if (stock.Failure == LinodeFailure.NotFound)
        {
            // A region the platform does not know has no plans to order in it.
            return LinodeResult<HashSet<string>>.Accept([]);
        }

        return stock.Failure is { } failure
            ? LinodeResult<HashSet<string>>.Fail(failure)
            : LinodeResult<HashSet<string>>.Accept(LinodeWireMapper.ToStock(stock.Value, region));
    }

    /// <summary>
    /// Maps the plans a stock list names as in stock, once each.
    /// </summary>
    /// <param name="plans">Every plan of the account.</param>
    /// <param name="inStock">The ids of the plans in stock.</param>
    /// <returns>The plans in stock, in the order the platform lists them.</returns>
    private static List<VirtualServerPlan> InStock(IReadOnlyList<LinodeTypeWire> plans, ISet<string> inStock)
    {
        return plans
            .Select(wire => LinodeWireMapper.ToPlan(wire, inStock))
            .OfType<VirtualServerPlan>()
            .DistinctBy(plan => plan.Name)
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<VirtualServerPlan>> FindPlanAsync(
        string region,
        string planId,
        CancellationToken ct)
    {
        var plans = await ListPlansAsync(region, ct);
        return PickOne(plans, plan => plan.Name == planId);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct)
    {
        var images = await ReadAllAsync<LinodeImageWire, VirtualServerImage>(
            query => LinodeCall.Get(LinodeOperations.ListImages, LinodePaths.Images, query),
            LinodeWireMapper.ToImage,
            ct);
        return images.Failure is { } failure
            ? LinodeResult<IReadOnlyList<VirtualServerImage>>.Fail(failure)
            : LinodeResult<IReadOnlyList<VirtualServerImage>>.Accept(
                images.Value.DistinctBy(image => image.Id).ToList());
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<VirtualServerImage>> FindImageAsync(string imageId, CancellationToken ct)
    {
        var images = await ListImagesAsync(ct);
        return PickOne(images, image => image.Id == imageId);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodeInstance>> CreateInstanceAsync(
        LinodeNewInstance instance,
        CancellationToken ct)
    {
        var body = new LinodeCreateInstanceWire(
            instance.Region,
            instance.PlanId,
            instance.Label,
            instance.ImageId,
            instance.RootPassword.Value,
            instance.SshPublicKey is { } key ? new[] { key } : null,
            [LinodeTags.ForService(instance.ServiceId)],
            instance.Options.BackupsEnabled,
            instance.Options.Booted);
        var call = LinodeCall.Post(LinodeOperations.CreateInstance, LinodePaths.Instances, body);
        var reply = await _sender.SendAsync<LinodeInstanceWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return LinodeResult<LinodeInstance>.Fail(failure);
        }

        var created = LinodeWireMapper.ToInstance(reply.Value);
        var ready = await _waiter.WaitForAsync(
            created.Id,
            LinodeOperations.CreateInstance,
            current => instance.Options.Booted ? current.IsRunning : current.IsPoweredOff,
            LinodePolling.CreateWait,
            ct);
        return LinodeResult<LinodeInstance>.Accept(ready);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult> BootAsync(long id, CancellationToken ct)
    {
        var call = LinodeCall.Post(LinodeOperations.Boot, LinodePaths.InstanceAction(id, LinodePaths.Boot));
        return await RunAsync(call, id, instance => instance.IsRunning, ct);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult> ShutdownAsync(long id, CancellationToken ct)
    {
        var call = LinodeCall.Post(LinodeOperations.Shutdown, LinodePaths.InstanceAction(id, LinodePaths.Shutdown));
        return await RunAsync(call, id, instance => instance.IsPoweredOff, ct);
    }

    /// <inheritdoc/>
    public Task<LinodeResult> RebootAsync(long id, CancellationToken ct)
    {
        var call = LinodeCall.Post(LinodeOperations.Reboot, LinodePaths.InstanceAction(id, LinodePaths.Reboot));
        return _sender.SendAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult> DeleteInstanceAsync(long id, CancellationToken ct)
    {
        var call = LinodeCall.Delete(LinodeOperations.DeleteInstance, LinodePaths.Instance(id));
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        await _waiter.WaitUntilGoneAsync(id, LinodeOperations.DeleteInstance, LinodePolling.ChangeWait, ct);
        return sent;
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodeInstance>> ResizeAsync(
        long id,
        string planId,
        bool ranBefore,
        CancellationToken ct)
    {
        var body = new LinodeResizeWire(planId, GrowDisks);
        var call = LinodeCall.Post(
            LinodeOperations.Resize,
            LinodePaths.InstanceAction(id, LinodePaths.Resize),
            body);
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is { } failure)
        {
            return LinodeResult<LinodeInstance>.Fail(failure);
        }

        // The platform can show the new plan while the instance still runs, so the plan alone does not prove that the
        // move is over: the wait accepts it only after the instance has been seen in a state in between.
        var settled = await _waiter.WaitForAsync(
            id,
            call.Operation,
            instance => !instance.IsSettled,
            instance => instance.PlanId == planId && instance.IsSettled && (!ranBefore || instance.IsRunning),
            LinodePolling.ChangeWait,
            ct);
        return LinodeResult<LinodeInstance>.Accept(settled);
    }

    /// <inheritdoc/>
    public async Task<LinodeResult<LinodeInstance>> RebuildAsync(
        long id,
        string imageId,
        LinodeRootPassword password,
        string? sshPublicKey,
        CancellationToken ct)
    {
        var body = new LinodeRebuildWire(
            imageId,
            password.Value,
            sshPublicKey is { } key ? new[] { key } : null,
            BootAfterwards);
        var call = LinodeCall.Post(
            LinodeOperations.Rebuild,
            LinodePaths.InstanceAction(id, LinodePaths.Rebuild),
            body);
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is { } failure)
        {
            return LinodeResult<LinodeInstance>.Fail(failure);
        }

        // The platform can go on showing the instance as it was for a moment after it accepted the call, and an
        // instance that ran before runs after, so the wait accepts the running state only once the change was seen.
        var ready = await _waiter.WaitForAsync(
            id,
            call.Operation,
            instance => !instance.IsRunning,
            instance => instance.IsRunning,
            LinodePolling.ChangeWait,
            ct);
        return LinodeResult<LinodeInstance>.Accept(ready);
    }

    /// <inheritdoc/>
    public Task<LinodeResult> ResetRootPasswordAsync(long id, LinodeRootPassword password, CancellationToken ct)
    {
        var call = LinodeCall.Post(
            LinodeOperations.ResetPassword,
            LinodePaths.InstanceAction(id, LinodePaths.Password),
            new LinodeRootPasswordWire(password.Value),
            new LinodeBadRequestMeaning(LinodeFailure.PasswordRejected, LinodeRootPassword.FieldName));
        return _sender.SendAsync(call, ct);
    }

    /// <summary>
    /// Builds one query argument.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Builds the arguments that ask for one page of the full size.
    /// </summary>
    /// <param name="cursor">The cursor of the page, or <see langword="null"/> for the first page.</param>
    /// <returns>The arguments.</returns>
    private static List<KeyValuePair<string, string>> PageQuery(string? cursor)
    {
        LinodePaging.TryReadPage(cursor, out var page);
        return
        [
            Pair(LinodeQuery.Page, page.ToString(CultureInfo.InvariantCulture)),
            Pair(LinodeQuery.PageSize, LinodePaging.PageSize.ToString(CultureInfo.InvariantCulture)),
        ];
    }

    /// <summary>
    /// Picks the one item a lookup is after out of a list answer.
    /// </summary>
    /// <typeparam name="T">The kind of item.</typeparam>
    /// <param name="list">The answer to the list call.</param>
    /// <param name="match">Tells whether an item is the one wanted.</param>
    /// <returns>The item, <c>NotFound</c> when the list holds none, or the list's own refusal.</returns>
    private static LinodeResult<T> PickOne<T>(LinodeResult<IReadOnlyList<T>> list, Func<T, bool> match)
        where T : class
    {
        if (list.Failure is { } failure)
        {
            return LinodeResult<T>.Fail(failure);
        }

        var found = list.Value.FirstOrDefault(match);
        return found is null ? LinodeResult<T>.Fail(LinodeFailure.NotFound) : LinodeResult<T>.Accept(found);
    }

    /// <summary>
    /// Reads every page of a list, following the page numbers, for at most <see cref="LinodePaging.MaxPages"/> pages.
    /// </summary>
    /// <typeparam name="TWire">The shape of one item as the platform describes it.</typeparam>
    /// <typeparam name="TItem">The kind of item the list holds.</typeparam>
    /// <param name="describe">Describes the call that reads a page, from the arguments that ask for it.</param>
    /// <param name="map">Maps one item; it answers <see langword="null"/> for an item the plugin leaves out.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every item.</returns>
    /// <exception cref="LinodeApiException">
    /// The list goes on for more than <see cref="LinodePaging.MaxPages"/> pages.
    /// </exception>
    private async Task<LinodeResult<IReadOnlyList<TItem>>> ReadAllAsync<TWire, TItem>(
        Func<IReadOnlyList<KeyValuePair<string, string>>, LinodeCall> describe,
        Func<TWire, TItem?> map,
        CancellationToken ct)
        where TWire : class
        where TItem : class
    {
        var items = new List<TItem>();
        string? cursor = null;
        while (true)
        {
            var call = describe(PageQuery(cursor));
            var reply = await _sender.SendAsync<LinodePageWire<TWire>>(call, ct);
            if (reply.Failure is { } failure)
            {
                return LinodeResult<IReadOnlyList<TItem>>.Fail(failure);
            }

            var current = LinodeWireMapper.ToPage(reply.Value, map);
            items.AddRange(current.Items);
            if (current.NextCursor is not { } next)
            {
                return LinodeResult<IReadOnlyList<TItem>>.Accept(items);
            }

            if (!LinodePaging.IsValidCursor(next))
            {
                throw new LinodeApiException(LinodeApiFailureKind.Unexpected, call.Operation, "the list does not end");
            }

            cursor = next;
        }
    }

    /// <summary>
    /// Sends a call that starts a change and waits for the instance to show it.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="reached">Tells whether the instance shows the change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    private async Task<LinodeResult> RunAsync(
        LinodeCall call,
        long id,
        Func<LinodeInstance, bool> reached,
        CancellationToken ct)
    {
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        await _waiter.WaitForAsync(id, call.Operation, reached, LinodePolling.ChangeWait, ct);
        return sent;
    }
}
