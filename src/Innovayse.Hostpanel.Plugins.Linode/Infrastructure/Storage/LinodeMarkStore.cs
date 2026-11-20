using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Linode.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Storage;

/// <summary>
/// Keeps the marks of the instances in the host's plugin store. A mark is a key that is present or absent, named by
/// <see cref="LinodeMarkKeys"/>.
/// </summary>
internal sealed class LinodeMarkStore : ILinodeMarks
{
    /// <summary>
    /// The plugin-wide store the host provides, scoped to this plugin alone.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// Initializes the store of marks.
    /// </summary>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public LinodeMarkStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSetAsync(long id, LinodeMark mark, CancellationToken ct)
    {
        return await _store.GetAsync(LinodeMarkKeys.For(id, mark), ct) is not null;
    }

    /// <inheritdoc/>
    public async Task SetAsync(long id, LinodeMark mark, bool present, CancellationToken ct)
    {
        var key = LinodeMarkKeys.For(id, mark);
        if (present)
        {
            await _store.SetAsync(key, LinodeMarkKeys.SetValue, ct);
        }
        else
        {
            _ = await _store.RemoveAsync(key, ct);
        }
    }

    /// <inheritdoc/>
    public async Task ClearAsync(long id, CancellationToken ct)
    {
        foreach (var mark in Enum.GetValues<LinodeMark>())
        {
            _ = await _store.RemoveAsync(LinodeMarkKeys.For(id, mark), ct);
        }
    }
}
