using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Linode.Application;

/// <summary>
/// The mark an operation writes before it powers a running instance off, and the restore that follows it. The platform
/// cannot say that an instance used to run, so the plugin sets <see cref="LinodeMark.WasRunning"/> in its store first.
/// A retry, or a refusal that left the instance untouched, finds the mark and brings the instance back to the running
/// state, and only then clears the mark, so an interrupted operation never leaves a client's server off for good.
/// </summary>
internal static class LinodeRunningMark
{
    /// <summary>
    /// Sets the mark of an instance that is about to be powered off.
    /// </summary>
    /// <param name="marks">The marks of the instances.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mark is stored.</returns>
    public static Task SetAsync(ILinodeMarks marks, long id, CancellationToken ct)
    {
        return marks.SetAsync(id, LinodeMark.WasRunning, true, ct);
    }

    /// <summary>
    /// Brings an instance that carries the mark back to the running state and clears the mark. The instance is read
    /// again, because the operation that powered it off may have changed it, and an instance without the mark is left
    /// alone.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="marks">The marks of the instances.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The failure of the first step that was refused, or <see langword="null"/> when the instance runs and carries no
    /// mark.
    /// </returns>
    /// <exception cref="LinodeApiException">
    /// The instance is changing state, so it cannot be started yet; the host retries and the retry restores it.
    /// </exception>
    public static async Task<LinodeFailure?> RestoreAsync(
        ILinodeApi api,
        ILinodeMarks marks,
        long id,
        CancellationToken ct)
    {
        if (!await marks.IsSetAsync(id, LinodeMark.WasRunning, ct))
        {
            return null;
        }

        var read = await api.GetInstanceAsync(id, ct);
        if (read.Failure is { } missing)
        {
            return missing;
        }

        var instance = read.Value;
        LinodeInstanceAccess.RequireSettled(instance);
        if (!instance.IsRunning)
        {
            var booted = await api.BootAsync(id, ct);
            if (booted.Failure is { } notBooted)
            {
                return notBooted;
            }
        }

        await marks.SetAsync(id, LinodeMark.WasRunning, false, ct);
        return null;
    }
}
