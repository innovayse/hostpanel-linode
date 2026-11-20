using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Every operation reads the instance first and acts only when its state is
/// not already the wanted one, so a repeat is a success. Linode has no suspension the host can set: a suspended
/// instance is shut down and carries the <see cref="LinodeMark.Suspended"/> mark in the plugin store, and a start, a
/// reboot, a plan change, a rebuild and a password reset are refused for it until the mark is cleared. The mark is
/// set before the shutdown, so a client cannot start an instance between the two steps.
/// </summary>
internal sealed class LinodePowerOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances, which say whether one is suspended.
    /// </summary>
    private readonly ILinodeMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public LinodePowerOperations(ILogger logger, ILinodeMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Powers an instance on.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a running instance, <c>AccessDenied</c> for a suspended one, otherwise the outcome of
    /// the boot.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> StartAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
        {
            return LinodeInstanceAccess.Suspended();
        }

        if (instance.IsRunning)
        {
            return PanelActionResult.AlreadyDone();
        }

        LinodeInstanceAccess.RequireSettled(instance);
        var booted = await api.BootAsync(instance.Id, ct);
        if (booted.Failure is null)
        {
            _logger.LogInformation("Linode instance of service {ServiceId} powered on.", service.ServiceId);
        }

        return LinodeInstanceAccess.ActionFor(booted, PanelActionResult.Done());
    }

    /// <summary>
    /// Powers an instance off.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> for an instance that is off, otherwise the outcome of the shutdown.</returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> StopAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (instance.IsPoweredOff)
        {
            return PanelActionResult.AlreadyDone();
        }

        LinodeInstanceAccess.RequireSettled(instance);
        var stopped = await api.ShutdownAsync(instance.Id, ct);
        if (stopped.Failure is null)
        {
            _logger.LogInformation("Linode instance of service {ServiceId} shut down.", service.ServiceId);
        }

        return LinodeInstanceAccess.ActionFor(stopped, PanelActionResult.Done());
    }

    /// <summary>
    /// Restarts an instance.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AccessDenied</c> for a suspended instance, <c>Other</c> for an instance that is off (it is started, not
    /// restarted), otherwise the outcome of the reboot.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> RebootAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
        {
            return LinodeInstanceAccess.Suspended();
        }

        LinodeInstanceAccess.RequireSettled(instance);
        if (instance.IsPoweredOff)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var rebooted = await api.RebootAsync(instance.Id, ct);
        if (rebooted.Failure is null)
        {
            _logger.LogInformation("Linode instance of service {ServiceId} rebooted.", service.ServiceId);
        }

        return LinodeInstanceAccess.ActionFor(rebooted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends an instance: marks it, then shuts it down.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance that is marked and off, otherwise <c>Succeeded</c> once both steps are in
    /// place.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> SuspendAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        LinodeInstanceAccess.RequireSettled(instance);
        var changed = false;
        if (!await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
        {
            await _marks.SetAsync(instance.Id, LinodeMark.Suspended, true, ct);
            changed = true;
        }

        if (instance.IsRunning)
        {
            var stopped = await api.ShutdownAsync(instance.Id, ct);
            if (stopped.Failure is { } notStopped)
            {
                return LinodeInstanceAccess.ActionFor(notStopped);
            }

            changed = true;
        }

        if (changed)
        {
            _logger.LogInformation("Linode instance of service {ServiceId} suspended.", service.ServiceId);
        }

        return changed ? PanelActionResult.Done() : PanelActionResult.AlreadyDone();
    }

    /// <summary>
    /// Lifts a suspension by clearing the mark. The instance stays off until the host starts it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance that is not marked, otherwise <c>Succeeded</c> once the mark is cleared.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> UnsuspendAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await LinodeInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return LinodeInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (!await _marks.IsSetAsync(instance.Id, LinodeMark.Suspended, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        await _marks.SetAsync(instance.Id, LinodeMark.Suspended, false, ct);
        _logger.LogInformation("Linode instance of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }
}
