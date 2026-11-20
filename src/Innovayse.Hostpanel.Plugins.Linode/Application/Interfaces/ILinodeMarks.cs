using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;

/// <summary>
/// The marks the plugin keeps about an instance, outside Linode: that the host suspended it, and that an operation
/// powered it off and has yet to power it on again. They live in the host's plugin store, which only this plugin
/// writes, so nothing else can replace them. A store that cannot be reached throws, so the host retries.
/// </summary>
public interface ILinodeMarks
{
    /// <summary>
    /// Tells whether a mark is set on an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="mark">The mark.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the mark is set.</returns>
    Task<bool> IsSetAsync(long id, LinodeMark mark, CancellationToken ct);

    /// <summary>
    /// Sets or clears a mark. Setting a mark that is set, and clearing one that is not, change nothing.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="mark">The mark.</param>
    /// <param name="present"><see langword="true"/> to set the mark, <see langword="false"/> to clear it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds the new state.</returns>
    Task SetAsync(long id, LinodeMark mark, bool present, CancellationToken ct);

    /// <summary>
    /// Clears every mark of an instance, for an instance that has been deleted.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the store holds no mark of the instance.</returns>
    Task ClearAsync(long id, CancellationToken ct);
}
