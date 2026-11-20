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
/// does only on a powered off instance. Both set the <see cref="LinodeMark.WasRunning"/> mark before the instance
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
    /// The marks of the instances: suspended, and running before a power off.
    /// </summary>
    private readonly ILinodeMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public LinodeMaintenanceOperations(ILogger logger, ILinodeMarks marks)
    {
        _logger = logger;
        _marks = marks;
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
        if (await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
        {
            return LinodeInstanceAccess.Suspended();
        }

        var onPlan = instance.PlanId == context.Package.Name;
        var awaitingPowerOn = await _marks.IsSetAsync(instance.Id, LinodeMark.WasRunning, ct);
        if (onPlan && !awaitingPowerOn)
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
            var moved = await MoveAsync(api, instance, awaitingPowerOn, context.Package.Name, ct);
            if (moved is not null)
            {
                return moved;
            }
        }
        else if (await LinodeRunningMark.RestoreAsync(api, _marks, instance.Id, ct) is { } notRestored)
        {
            return LinodeInstanceAccess.ActionFor(notRestored);
        }

        _logger.LogInformation(
            "Linode instance of service {ServiceId} moved to another plan.",
            context.Service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Sets the root password of an instance. The platform does it only while the instance is off, so a running
    /// instance is marked, shut down, given the password and booted again. The length of the password is checked before
    /// anything is changed. Its strength cannot be: the platform calculates it internally and the documentation names
    /// no call that checks a password without applying it. A password the platform refuses (HTTP 400) is answered as
    /// <c>PasswordRejected</c>, a final answer the host does not retry, so a weak password costs one shutdown and boot
    /// and not one for every retry. An answer that leaves the outcome unknown, once the instance has been shut down,
    /// makes the plugin try to bring the instance back to the running state and is then thrown again.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A password answer that holds no generated password, because the requested one was applied;
    /// <c>PasswordRejected</c> for a password outside the length limits of the plugin or one the platform refuses; or
    /// the refusal of the platform.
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
        if (await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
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
        var failure = await SetPasswordAsync(api, instance, password, ct);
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
    /// <param name="awaitingPowerOn">Whether the instance already carries the mark of a power off.</param>
    /// <param name="plan">The id of the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The refusal of the first step that was refused, or <see langword="null"/> when the move is done.
    /// </returns>
    private async Task<PanelActionResult?> MoveAsync(
        ILinodeApi api,
        LinodeInstance instance,
        bool awaitingPowerOn,
        string plan,
        CancellationToken ct)
    {
        if (instance.IsRunning && !awaitingPowerOn)
        {
            await LinodeRunningMark.SetAsync(_marks, instance.Id, ct);
            awaitingPowerOn = true;
        }

        var moved = await api.ResizeAsync(instance.Id, plan, awaitingPowerOn, ct);
        if (moved.Failure is { } notMoved)
        {
            _ = await LinodeRunningMark.RestoreAsync(api, _marks, instance.Id, ct);
            return LinodeInstanceAccess.ActionFor(notMoved);
        }

        return await LinodeRunningMark.RestoreAsync(api, _marks, instance.Id, ct) is { } notRestored
            ? LinodeInstanceAccess.ActionFor(notRestored)
            : null;
    }

    /// <summary>
    /// Sets the root password of the instance with the instance off, and brings the instance back to the running state
    /// when it ran before. An answer that leaves the outcome unknown is thrown after a try to bring the instance back,
    /// because the host's retry may come late and a client's server should not wait for it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The instance as it was read.</param>
    /// <param name="password">The password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, a failure of the restore taking the place of a refusal of the
    /// reset, or <see langword="null"/> when all is done.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// A step answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    private async Task<LinodeFailure?> SetPasswordAsync(
        ILinodeApi api,
        LinodeInstance instance,
        LinodeRootPassword password,
        CancellationToken ct)
    {
        LinodeFailure? refusal;
        try
        {
            if (instance.IsRunning && await PowerOffAsync(api, instance, ct) is { } notOff)
            {
                return notOff;
            }

            refusal = (await api.ResetRootPasswordAsync(instance.Id, password, ct)).Failure;
        }
        catch (LinodeApiException)
        {
            await TryRestoreAsync(api, instance.Id, ct);
            throw;
        }

        // The restore is outside the try, so one that throws is not tried a second time. Its failure comes before a
        // refusal of the reset: the refusal is final and the host does not retry, so a failed boot would otherwise
        // leave the instance off and marked for good.
        return await LinodeRunningMark.RestoreAsync(api, _marks, instance.Id, ct) ?? refusal;
    }

    /// <summary>
    /// Tries to bring an instance back to the running state while another failure is on its way to the host. The
    /// failure the host needs to hear is that other one, so a failure of this try is not reported in its place; the
    /// mark stays on the instance and the host's retry restores it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the try is over.</returns>
    private async Task TryRestoreAsync(ILinodeApi api, long id, CancellationToken ct)
    {
        try
        {
            _ = await LinodeRunningMark.RestoreAsync(api, _marks, id, ct);
        }
        catch (LinodeApiException)
        {
            // Best effort by design: the mark is still on the instance, so the retry finishes the restore.
        }
    }

    /// <summary>
    /// Marks a running instance and shuts it down. A refusal of the shutdown leaves the instance running, so the mark
    /// is cleared again before the refusal is answered.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The running instance as it was read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, or <see langword="null"/> when the instance is off.
    /// </returns>
    private async Task<LinodeFailure?> PowerOffAsync(
        ILinodeApi api,
        LinodeInstance instance,
        CancellationToken ct)
    {
        await LinodeRunningMark.SetAsync(_marks, instance.Id, ct);
        var stopped = await api.ShutdownAsync(instance.Id, ct);
        if (stopped.Failure is { } notStopped)
        {
            _ = await LinodeRunningMark.RestoreAsync(api, _marks, instance.Id, ct);
            return notStopped;
        }

        return null;
    }
}
