namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

/// <summary>
/// How long the plugin waits for a change of state. A wait reads the instance, then again every
/// <see cref="IntervalSeconds"/> seconds, until the change shows or the time is up: <see cref="ChangeSeconds"/> seconds
/// for a power change, a plan change, a reinstall or a delete, and <see cref="CreateSeconds"/> seconds for a create.
/// The time is measured on the clock the plugin was given, reads included, so a slow platform cannot stretch a wait. A
/// change that has not happened by then is thrown, so the host retries instead of a worker waiting for ever.
/// </summary>
public static class LinodePolling
{
    /// <summary>
    /// The seconds between two reads of an instance that is changing.
    /// </summary>
    public const int IntervalSeconds = 3;

    /// <summary>
    /// The seconds the wait for a power change, a plan change, a reinstall or a delete lasts at most.
    /// </summary>
    public const int ChangeSeconds = 90;

    /// <summary>
    /// The seconds the wait for a new instance to come up lasts at most.
    /// </summary>
    public const int CreateSeconds = 180;

    /// <summary>
    /// Gets the pause between two reads of an instance that is changing.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(IntervalSeconds);

    /// <summary>
    /// Gets the longest the wait for a power change, a plan change, a reinstall or a delete lasts.
    /// </summary>
    public static readonly TimeSpan ChangeWait = TimeSpan.FromSeconds(ChangeSeconds);

    /// <summary>
    /// Gets the longest the wait for a new instance to come up lasts.
    /// </summary>
    public static readonly TimeSpan CreateWait = TimeSpan.FromSeconds(CreateSeconds);
}
