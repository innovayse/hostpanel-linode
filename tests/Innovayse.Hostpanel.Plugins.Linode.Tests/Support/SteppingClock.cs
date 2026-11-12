using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// A fake clock that only moves when time is moved. The one exception is the pause the plugin makes between two reads
/// of an instance that is changing: a timer of exactly <see cref="LinodePolling.Interval"/> moves the clock on by that
/// interval and fires at once, so a wait takes no real time and the clock shows how long the plugin waited. Every other
/// timer, such as the deadline of one call, fires only when a test calls <see cref="FakeTimeProvider.Advance"/>.
/// </summary>
internal sealed class SteppingClock : FakeTimeProvider
{
    /// <summary>
    /// The moment the clock started at.
    /// </summary>
    private readonly DateTimeOffset _started;

    /// <summary>
    /// How many pauses the plugin has made.
    /// </summary>
    private int _pauses;

    /// <summary>
    /// Initializes the clock.
    /// </summary>
    /// <param name="started">The moment the clock shows at first.</param>
    public SteppingClock(DateTimeOffset started)
        : base(started)
    {
        _started = started;
    }

    /// <summary>
    /// Gets how many pauses between two reads the plugin has made.
    /// </summary>
    public int Pauses => Volatile.Read(ref _pauses);

    /// <summary>
    /// Gets how much time has passed on the clock since it started.
    /// </summary>
    public TimeSpan Elapsed => GetUtcNow() - _started;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime == LinodePolling.Interval)
        {
            Interlocked.Increment(ref _pauses);

            // Moved on another thread: the timer has not been handed to its owner yet, and the owner must hold it
            // before its callback runs.
            Task.Run(() => Advance(dueTime));
        }

        return timer;
    }
}
