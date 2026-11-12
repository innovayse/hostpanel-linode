using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Application;

/// <summary>
/// The two operations that take a running instance off for a while: a plan change, which the platform runs by
/// powering the instance off, moving it and booting it again, and the reset of the root password, which the platform
/// does only on a powered off instance. Both write the <see cref="LinodeTags.WasRunning"/> mark before the instance
/// goes off and bring it back to the running state at the end, on a retry that finds the mark and after a refusal
/// that left the instance as it was, so an interrupted operation never leaves a client's server off for good.
/// </summary>
internal sealed class LinodeMaintenanceOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    public LinodeMaintenanceOperations(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Moves an instance to another plan. A plan with a smaller disk than the instance has now is refused, because the
    /// plugin lets the disks grow with the plan and never shrinks one.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance already on the plan that needs no restore, <c>PackageUnknown</c> for a
    /// plan that cannot be ordered in the region of the instance, otherwise the outcome of the move.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> ChangePlanAsync(
        ILinodeApi api,
        PanelChangePackageContext context,
        CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (instance.IsSuspended)
        {
            return LinodeInstanceAccess.Suspended();
        }

        var onPlan = instance.PlanId == context.Package.Name;
        if (onPlan && !instance.IsAwaitingPowerOn)
        {
            LinodeInstanceAccess.RequireSettled(instance);
            return PanelActionResult.AlreadyDone();
        }

        if (!onPlan && await RefuseOrNullAsync(api, instance, context.Package.Name, ct) is { } refusal)
        {
            return refusal;
        }

        LinodeInstanceAccess.RequireSettled(instance);
        if (!onPlan)
        {
            var moved = await MoveAsync(api, instance, context.Package.Name, ct);
            if (moved is not null)
            {
                return moved;
            }
        }
        else if (await LinodeRunningMark.RestoreAsync(api, instance.Id, ct) is { } notRestored)
        {
            return LinodeInstanceAccess.ActionFor(notRestored);
        }

        _logger.LogInformation(
            "Linode instance of service {ServiceId} moved to another plan.",
            context.Service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Sets the root password of an instance. The platform sets the password of one disk and only while the instance is
    /// off, so a running instance is marked, shut down, given the password and booted again.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A password answer that holds no generated password, because the requested one was applied; <c>Other</c> when the
    /// instance has no single disk that holds a system; <c>PasswordRejected</c> for a password outside the length
    /// limits of the platform; or the refusal of the platform.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        ILinodeApi api,
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var instance = loaded.Value;
        if (instance.IsSuspended)
        {
            return LinodeInstanceAccess.Suspended<VirtualServerRootPassword>();
        }

        var password = new LinodeRootPassword(context.NewPassword);
        if (!password.IsWithinLimits)
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(
                PanelRefusalReason.PasswordRejected);
        }

        LinodeInstanceAccess.RequireSettled(instance);
        var disks = await api.ListDisksAsync(instance.Id, ct);
        if (disks.Failure is { } disksFailure)
        {
            return LinodeInstanceAccess.ValueFor<VirtualServerRootPassword>(disksFailure);
        }

        if (disks.Value.Where(disk => disk.HoldsSystem).ToList() is not [{ } system])
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var failure = await SetPasswordAsync(api, instance, system, password, ct);
        if (failure is not null)
        {
            return LinodeInstanceAccess.ValueFor<VirtualServerRootPassword>(failure.Value);
        }

        _logger.LogInformation(
            "Linode instance of service {ServiceId} got a new root password.",
            context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));
    }

    /// <summary>
    /// Checks that an instance may be moved to a plan.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The instance.</param>
    /// <param name="plan">The id of the plan the host asked for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refusal, or <see langword="null"/> when the move may go ahead.</returns>
    private static async Task<PanelActionResult?> RefuseOrNullAsync(
        ILinodeApi api,
        LinodeInstance instance,
        string plan,
        CancellationToken ct)
    {
        if (!LinodeRegions.IsValid(instance.Region))
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var found = await api.FindPlanAsync(instance.Region, plan, ct);
        if (found.Failure is { } failure)
        {
            return failure == LinodeFailure.NotFound
                ? PanelActionResult.Refused(PanelRefusalReason.PackageUnknown)
                : LinodeInstanceAccess.ActionFor(failure);
        }

        var shrinks = found.Value.DiskBytes is { } target && instance.DiskBytes is { } current && target < current;
        return shrinks ? PanelActionResult.Refused(PanelRefusalReason.Other) : null;
    }

    /// <summary>
    /// Marks a running instance, resizes it and brings it back to the running state. A refusal of the resize leaves the
    /// instance as it was, so the mark is taken off again before the refusal is answered; the refusal is what the host
    /// needs to hear, so a failure of that clean up is not reported in its place.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The instance as it was read.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The refusal of the first step that was refused, or <see langword="null"/> when the move is done.
    /// </returns>
    private static async Task<PanelActionResult?> MoveAsync(
        ILinodeApi api,
        LinodeInstance instance,
        string plan,
        CancellationToken ct)
    {
        if (instance.IsRunning && !instance.IsAwaitingPowerOn
            && await LinodeRunningMark.SetAsync(api, instance, ct) is { } notMarked)
        {
            return LinodeInstanceAccess.ActionFor(notMarked);
        }

        var moved = await api.ResizeAsync(instance.Id, plan, ct);
        if (moved.Failure is { } notMoved)
        {
            _ = await LinodeRunningMark.RestoreAsync(api, instance.Id, ct);
            return LinodeInstanceAccess.ActionFor(notMoved);
        }

        return await LinodeRunningMark.RestoreAsync(api, instance.Id, ct) is { } notRestored
            ? LinodeInstanceAccess.ActionFor(notRestored)
            : null;
    }

    /// <summary>
    /// Sets the password of the disk that holds the system, with the instance off, and brings the instance back to the
    /// running state when it ran before.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The instance as it was read.</param>
    /// <param name="system">The disk that holds the system.</param>
    /// <param name="password">The password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The failure of the first step that was refused, or <see langword="null"/> when all is done.</returns>
    private static async Task<LinodeFailure?> SetPasswordAsync(
        ILinodeApi api,
        LinodeInstance instance,
        LinodeDisk system,
        LinodeRootPassword password,
        CancellationToken ct)
    {
        if (instance.IsRunning)
        {
            var failure = await PowerOffAsync(api, instance, ct);
            if (failure is not null)
            {
                return failure;
            }
        }

        var reset = await api.ResetDiskPasswordAsync(instance.Id, system.Id, password, ct);
        if (reset.Failure is { } notReset)
        {
            _ = await LinodeRunningMark.RestoreAsync(api, instance.Id, ct);
            return notReset;
        }

        return await LinodeRunningMark.RestoreAsync(api, instance.Id, ct);
    }

    /// <summary>
    /// Marks a running instance and shuts it down. A refusal of the shutdown leaves the instance running, so the mark
    /// is taken off again before the refusal is answered.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The running instance as it was read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, or <see langword="null"/> when the instance is off.
    /// </returns>
    private static async Task<LinodeFailure?> PowerOffAsync(
        ILinodeApi api,
        LinodeInstance instance,
        CancellationToken ct)
    {
        if (!instance.IsAwaitingPowerOn && await LinodeRunningMark.SetAsync(api, instance, ct) is { } notMarked)
        {
            return notMarked;
        }

        var stopped = await api.ShutdownAsync(instance.Id, ct);
        if (stopped.Failure is { } notStopped)
        {
            _ = await LinodeRunningMark.RestoreAsync(api, instance.Id, ct);
            return notStopped;
        }

        return null;
    }
}
