using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Linode.Application;

/// <summary>
/// The reads: usage, console, the plan and image lists, the instance listing and the connection test. None of them
/// changes an instance.
/// </summary>
internal sealed class LinodeReadOperations
{
    /// <summary>
    /// The clock the usage figures are stamped with.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// The marks of the instances, which say whether one is suspended.
    /// </summary>
    private readonly ILinodeMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="time">The clock the usage figures are stamped with.</param>
    /// <param name="marks">The marks of the instances.</param>
    public LinodeReadOperations(TimeProvider time, ILinodeMarks marks)
    {
        _time = time;
        _marks = marks;
    }

    /// <summary>
    /// Reads the figures the platform reports for an instance: the power state, the processor load and the traffic used
    /// this month (from the statistics and the traffic calls), and the memory and disk of the plan and the traffic the
    /// plan allows in a month. The platform reports no memory or disk in use, so those figures are absent. The
    /// processor load is the latest sample, as a share of the virtual processors of the plan. The statistics and the
    /// traffic are asked only for a running instance that is not suspended, and a failed read of them leaves those
    /// figures absent instead of failing the usage.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, or <c>NotFound</c>.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> UsageAsync(
        ILinodeApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ValueFor<VirtualServerUsage>(missing);
        }

        var instance = loaded.Value;
        var suspended = await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct);
        var metrics = new LinodeMetrics(null, null);
        if (!suspended && instance.IsRunning)
        {
            var read = await api.GetMetricsAsync(instance.Id, ct);
            metrics = read.Failure is null ? read.Value : metrics;
        }

        return ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(
                instance.PowerStateWhen(suspended),
                metrics.CpuPercent(instance.Vcpus),
                null,
                instance.MemoryBytes,
                null,
                instance.DiskBytes,
                metrics.TransferUsedBytes,
                instance.BandwidthBytes,
                _time.GetUtcNow()));
    }

    /// <summary>
    /// Answers a console request. The plugin has no call that opens a console session, so an instance the account holds
    /// is answered <c>NotSupported</c>.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for an instance the account does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> ConsoleAsync(
        ILinodeApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        return loaded.Failure is { } missing
            ? LinodeInstanceAccess.ValueFor<VirtualServerConsole>(missing)
            : ValueResult<VirtualServerConsole, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Lists the images that can be installed.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every image once, or a refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        ILinodeApi api,
        CancellationToken ct)
    {
        var images = await api.ListImagesAsync(ct);
        return images.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Refused(
                LinodeErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.Done(images.Value);
    }

    /// <summary>
    /// Lists the plans the region of the plugin settings has in stock.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="region">
    /// The region id from the plugin settings, or <see langword="null"/> when there is none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every plan once, <c>Other</c> when the settings hold no usable region, or a refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        ILinodeApi api,
        string? region,
        CancellationToken ct)
    {
        if (region is null || !LinodeRegions.IsValid(region))
        {
            return ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var plans = await api.ListPlansAsync(region, ct);
        return plans.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Refused(
                LinodeErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>.Done(plans.Value);
    }

    /// <summary>
    /// Lists the regions instances can be created in, each with the plans it has in stock.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every location once, or a refusal.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>> ListLocationsAsync(
        ILinodeApi api,
        CancellationToken ct)
    {
        var locations = await api.ListLocationsAsync(ct);
        return locations.Failure is { } failure
            ? ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Refused(
                LinodeErrors.ToRefusal(failure))
            : ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>.Done(locations.Value);
    }

    /// <summary>
    /// Lists one page of the instances of the account. The cursor is the number of the next page that the previous
    /// page handed out, so a listing that follows the cursors to the end sees every instance that exists throughout
    /// it; one that is created or deleted while the listing runs can shift the pages.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="cursor">The cursor of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page, or a refusal: <c>Other</c> for a cursor that cannot be one this plugin handed out, which is refused
    /// before any request is sent.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelAccountListResult> ListServersAsync(ILinodeApi api, string? cursor, CancellationToken ct)
    {
        if (cursor is not null && !LinodePaging.IsValidCursor(cursor))
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var listed = await api.ListInstancesAsync(cursor, ct);
        if (listed.Failure is { } failure)
        {
            return PanelAccountListResult.Refused(LinodeErrors.ToRefusal(failure));
        }

        var accounts = new List<PanelAccount>();
        foreach (var instance in listed.Value.Items)
        {
            var suspended = await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct);
            accounts.Add(new PanelAccount(
                instance.Reference,
                instance.Label,
                suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
                instance.PlanId,
                null));
        }

        return PanelAccountListResult.Page(accounts, listed.Value.NextCursor);
    }

    /// <summary>
    /// Checks that the token is accepted by reading one page of instances. It never throws for a platform that cannot
    /// be reached: that is the answer it exists to give. Linode reports no version, so none is returned.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Connected</c> with the number of instances, <c>AuthenticationFailed</c> when the token is refused,
    /// <c>Unreachable</c> otherwise.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The platform's failure is a value this code does not handle.
    /// </exception>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(ILinodeApi api, CancellationToken ct)
    {
        try
        {
            var listed = await api.ListInstancesAsync(null, ct);
            return listed.Failure switch
            {
                null => PanelConnectionTestResult.Connected(null, listed.Value.Total ?? listed.Value.Items.Count),
                LinodeFailure.AccessDenied => PanelConnectionTestResult.Failed(
                    PanelConnectionOutcome.AuthenticationFailed),
                LinodeFailure.NotFound => PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable),
                _ => throw new InvalidOperationException("The failure is a value this code does not handle."),
            };
        }
        catch (LinodeApiException)
        {
            // Every transport fault, deadline and unusable answer is a LinodeApiException: it is the answer asked for.
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
