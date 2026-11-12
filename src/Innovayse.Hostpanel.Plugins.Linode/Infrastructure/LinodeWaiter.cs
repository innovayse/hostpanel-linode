using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Linode.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Linode.Infrastructure;

/// <summary>
/// Waits for an instance to reach a state. It reads the instance, then every
/// <see cref="LinodePolling.IntervalSeconds"/> seconds again, until the state is reached or the given time has passed
/// on the clock. An instance that has not reached the state by then, or that cannot be read, is thrown, because what
/// the change left behind is not known and the host retries the operation, which is safe because every operation is
/// idempotent.
/// </summary>
internal sealed class LinodeWaiter
{
    /// <summary>
    /// Reads one instance.
    /// </summary>
    private readonly Func<long, CancellationToken, Task<LinodeResult<LinodeInstance>>> _read;

    /// <summary>
    /// The clock the pauses between two reads and the time of the whole wait are measured on, so a test does not wait.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the waiter.
    /// </summary>
    /// <param name="read">Reads one instance by its id.</param>
    /// <param name="time">The clock the pauses and the time of the wait are measured on.</param>
    public LinodeWaiter(Func<long, CancellationToken, Task<LinodeResult<LinodeInstance>>> read, TimeProvider time)
    {
        _read = read;
        _time = time;
    }

    /// <summary>
    /// Waits until an instance is in the wanted state.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <param name="reached">Tells whether an instance is in the wanted state.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it reached the state.</returns>
    /// <exception cref="LinodeApiException">
    /// The instance could not be read, or did not reach the state in time.
    /// </exception>
    public Task<LinodeInstance> WaitForAsync(
        long id,
        string operation,
        Func<LinodeInstance, bool> reached,
        TimeSpan patience,
        CancellationToken ct)
    {
        return WaitForAsync(id, operation, _ => true, reached, patience, ct);
    }

    /// <summary>
    /// Waits until an instance is in the wanted state, but accepts that state only after the change has been seen to
    /// begin. A platform can show the state from before a change for a moment after it accepted the call, and that
    /// state can already be the wanted one (a reinstalled instance is up before and after), so the wait is not over
    /// until the instance has shown it is changing.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <param name="began">Tells whether an instance shows the change has begun.</param>
    /// <param name="reached">Tells whether an instance is in the wanted state.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance as it was when it reached the state after the change began.</returns>
    /// <exception cref="LinodeApiException">
    /// The instance could not be read, never showed the change, or did not reach the state in time.
    /// </exception>
    public async Task<LinodeInstance> WaitForAsync(
        long id,
        string operation,
        Func<LinodeInstance, bool> began,
        Func<LinodeInstance, bool> reached,
        TimeSpan patience,
        CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        var changing = false;
        while (true)
        {
            var read = await _read(id, ct);
            if (read.Failure is not null)
            {
                throw new LinodeApiException(
                    LinodeApiFailureKind.Unexpected,
                    operation,
                    "the instance could not be read while waiting");
            }

            changing = changing || began(read.Value);
            if (changing && reached(read.Value))
            {
                return read.Value;
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new LinodeApiException(
                    LinodeApiFailureKind.Unsettled,
                    operation,
                    changing
                        ? "the instance did not reach the wanted state in time"
                        : "the instance did not show the change in time");
            }

            await Task.Delay(LinodePolling.Interval, _time, ct);
        }
    }

    /// <summary>
    /// Waits until the platform itself answers that an instance does not exist.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="operation">The label of the call that started the deletion, for the exception.</param>
    /// <param name="patience">The longest the wait lasts on the clock.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the instance is gone.</returns>
    /// <exception cref="LinodeApiException">
    /// The instance could not be read, or still exists after the time has passed.
    /// </exception>
    public async Task WaitUntilGoneAsync(long id, string operation, TimeSpan patience, CancellationToken ct)
    {
        var start = _time.GetTimestamp();
        while (true)
        {
            var read = await _read(id, ct);
            if (read.Failure == LinodeFailure.NotFound)
            {
                return;
            }

            if (read.Failure is not null)
            {
                throw new LinodeApiException(
                    LinodeApiFailureKind.Unexpected,
                    operation,
                    "the instance could not be read while waiting");
            }

            if (_time.GetElapsedTime(start) >= patience)
            {
                throw new LinodeApiException(LinodeApiFailureKind.Unsettled, operation, "the instance still exists");
            }

            await Task.Delay(LinodePolling.Interval, _time, ct);
        }
    }
}
