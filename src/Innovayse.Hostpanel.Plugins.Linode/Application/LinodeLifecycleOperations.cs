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
/// Create, terminate and rebuild. A create is keyed on the label and on the <c>hostpanel-service-&lt;id&gt;</c> tag:
/// the plugin does not rely on the platform keeping labels unique, so an instance that holds the label and carries the
/// tag of the same service is the earlier attempt and is answered <c>AlreadyApplied</c>; an instance that holds the
/// label without that tag makes the name unusable and the create is refused. A terminate really deletes the instance,
/// because Linode bills it until it is gone, and an instance is only treated as gone when the platform itself answers
/// that it does not exist.
/// </summary>
internal sealed class LinodeLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances; a rebuild is refused for a suspended one and a deleted one loses its marks.
    /// </summary>
    private readonly ILinodeMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public LinodeLifecycleOperations(ILogger logger, ILinodeMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Creates an instance, or finds the one an earlier attempt created.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The create.</param>
    /// <param name="region">
    /// The region id from the plugin settings, or <see langword="null"/> when there is none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance, or a refusal. Linode applies the root password the host sent, so a created instance answers no
    /// generated password. An earlier attempt is answered <c>AlreadyApplied</c> with its reference and no password
    /// either: the call does not touch the instance, so it cannot say which password the first attempt set, and the
    /// SDK has no value for that. If the host sent another password the second time, the instance keeps the first one.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, the new instance did not come up in time, or
    /// the instance of an earlier attempt is still being created.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        ILinodeApi api,
        VirtualServerCreateContext context,
        string? region,
        CancellationToken ct)
    {
        var password = new LinodeRootPassword(context.RootPassword);
        if (!LinodeNames.IsValid(context.Name))
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        if (string.IsNullOrWhiteSpace(context.Plan.Name))
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (string.IsNullOrWhiteSpace(context.ImageId))
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        if (context.SshPublicKey is { } key && !LinodeSshKeys.IsValid(key))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (region is null || !LinodeRegions.IsValid(region))
        {
            return Refused(PanelRefusalReason.Other);
        }

        var options = LinodeProductOptions.Parse(context.ProductOptions);
        if (options is null)
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (!password.IsWithinLimits)
        {
            return Refused(PanelRefusalReason.PasswordRejected);
        }

        var existing = await api.FindInstancesByLabelAsync(context.Name, ct);
        if (existing.Failure is { } lookup)
        {
            return Refused(LinodeErrors.ToRefusal(lookup));
        }

        if (existing.Value.Count > 0)
        {
            return EarlierAttempt(existing.Value, context.Service.ServiceId);
        }

        var plan = await api.FindPlanAsync(region, context.Plan.Name, ct);
        if (plan.Failure is { } planFailure)
        {
            return planFailure == LinodeFailure.NotFound
                ? Refused(PanelRefusalReason.PackageUnknown)
                : Refused(LinodeErrors.ToRefusal(planFailure));
        }

        var image = await api.FindImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == LinodeFailure.NotFound
                ? Refused(PanelRefusalReason.ImageUnknown)
                : Refused(LinodeErrors.ToRefusal(imageFailure));
        }

        var created = await api.CreateInstanceAsync(
            new LinodeNewInstance(
                context.Name,
                region,
                context.Plan.Name,
                context.ImageId,
                context.Service.ServiceId,
                context.SshPublicKey,
                password,
                options),
            ct);
        if (created.Failure is { } failure)
        {
            return Refused(LinodeErrors.ToRefusal(failure));
        }

        _logger.LogInformation("Linode instance created for service {ServiceId}.", context.Service.ServiceId);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(Described(created.Value));
    }

    /// <summary>
    /// Deletes an instance for good.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the instance was deleted now, <c>AlreadyApplied</c> when the platform holds no such
    /// instance (or the host never got a reference), <c>Refused</c> when the platform refused and the instance is still
    /// there.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, or still holds the instance after the wait.
    /// </exception>
    public async Task<PanelActionResult> TerminateAsync(ILinodeApi api, PanelService service, CancellationToken ct)
    {
        if (!LinodeReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteInstanceAsync(id, ct);
        if (deleted.Failure is { } failure)
        {
            if (failure != LinodeFailure.NotFound)
            {
                return PanelActionResult.Refused(LinodeErrors.ToRefusal(failure));
            }

            await _marks.ClearAsync(id, ct);
            return PanelActionResult.AlreadyDone();
        }

        await _marks.ClearAsync(id, ct);
        _logger.LogInformation("Linode instance of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Rebuilds an instance from an image, erasing its disks. The platform applies the root password the host sent
    /// and authorizes the SSH public key it sent, when there is one.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance, the image, the password and the optional SSH public key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// A password answer that holds no generated password, because the requested one was applied, or a refusal
    /// (<c>Other</c> for an SSH key that is not one OpenSSH public key on one line, before any call is made).
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The platform answered something that leaves the outcome unknown, the instance is changing state, or it did not
    /// show the rebuild in time.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
        ILinodeApi api,
        VirtualServerRebuildContext context,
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

        var password = new LinodeRootPassword(context.RootPassword);
        if (!password.IsWithinLimits)
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(
                PanelRefusalReason.PasswordRejected);
        }

        if (string.IsNullOrWhiteSpace(context.ImageId))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown);
        }

        if (context.SshPublicKey is { } key && !LinodeSshKeys.IsValid(key))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        LinodeInstanceAccess.RequireSettled(instance);
        var image = await api.FindImageAsync(context.ImageId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == LinodeFailure.NotFound
                ? ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown)
                : LinodeInstanceAccess.ValueFor<VirtualServerRootPassword>(imageFailure);
        }

        var rebuilt = await api.RebuildAsync(instance.Id, context.ImageId, password, context.SshPublicKey, ct);
        if (rebuilt.Failure is { } failure)
        {
            return LinodeInstanceAccess.ValueFor<VirtualServerRootPassword>(failure);
        }

        _logger.LogInformation("Linode instance of service {ServiceId} rebuilt.", context.Service.ServiceId);
        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null));
    }

    /// <summary>
    /// Builds a refused create.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Describes an instance the way the host stores a virtual server.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <returns>The reference and the addresses the platform knows; no generated password.</returns>
    private static VirtualServerInstance Described(LinodeInstance instance)
    {
        return new VirtualServerInstance(instance.Reference, instance.Ipv4Address, instance.Ipv6Address, null);
    }

    /// <summary>
    /// Answers a create that found instances under its label: the earlier attempt of the same service, or a stranger's
    /// instance.
    /// </summary>
    /// <param name="holders">The instances that hold the label; at least one.</param>
    /// <param name="serviceId">The host's id of the service that asks.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the reference of the instance that carries the tag of the same service, otherwise
    /// <c>NameInvalid</c>. The answer holds no password, as the README explains.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The earlier instance is still being created or changed, so its address and state are not final and the host has
    /// to ask again.
    /// </exception>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> EarlierAttempt(
        IReadOnlyList<LinodeInstance> holders,
        int serviceId)
    {
        var earlier = holders.FirstOrDefault(holder => LinodeTags.IsOwnedBy(holder.Tags, serviceId));
        if (earlier is null)
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        LinodeInstanceAccess.RequireSettled(earlier);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(Described(earlier));
    }
}
