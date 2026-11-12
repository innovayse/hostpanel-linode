using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Linode.Application;

/// <summary>
/// The mark an operation writes before it powers a running instance off, and the restore that follows it. The platform
/// cannot say that an instance used to run, so the plugin writes the tag <see cref="LinodeTags.WasRunning"/> first. A
/// retry, or a refusal that left the instance untouched, finds the tag and brings the instance back to the running
/// state, and only then takes the tag off, so an interrupted operation never leaves a client's server off for good.
/// </summary>
internal static class LinodeRunningMark
{
    /// <summary>
    /// Writes the mark on a running instance. The tags the instance carries are kept; the platform replaces all tags in
    /// one write, so a tag someone else writes between the read and this write can be lost.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The instance as it was read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The failure of the write, or <see langword="null"/> when the mark is on the instance.</returns>
    public static async Task<LinodeFailure?> SetAsync(ILinodeApi api, LinodeInstance instance, CancellationToken ct)
    {
        var marked = await api.SetTagsAsync(
            instance.Id,
            LinodeTags.With(instance.Tags, LinodeTags.WasRunning, true),
            ct);
        return marked.Failure;
    }

    /// <summary>
    /// Brings an instance that carries the mark back to the running state and takes the mark off. The instance is read
    /// again, because the operation that powered it off may have changed it, and an instance without the mark is left
    /// alone.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, or <see langword="null"/> when the instance runs and carries no
    /// mark.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The instance is changing state, so it cannot be started yet; the host retries and the retry restores it.
    /// </exception>
    public static async Task<LinodeFailure?> RestoreAsync(ILinodeApi api, long id, CancellationToken ct)
    {
        var read = await api.GetInstanceAsync(id, ct);
        if (read.Failure is { } missing)
        {
            return missing;
        }

        var instance = read.Value;
        if (!instance.IsAwaitingPowerOn)
        {
            return null;
        }

        LinodeInstanceAccess.RequireSettled(instance);
        if (!instance.IsRunning)
        {
            var booted = await api.BootAsync(id, ct);
            if (booted.Failure is { } notBooted)
            {
                return notBooted;
            }
        }

        var cleared = await api.SetTagsAsync(
            id,
            LinodeTags.With(instance.Tags, LinodeTags.WasRunning, false),
            ct);
        return cleared.Failure;
    }
}
