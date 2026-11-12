using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// A logger that keeps every formatted line with its level, so a test can prove what was logged and that a secret never
/// reached a log.
/// </summary>
/// <typeparam name="T">The category type.</typeparam>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    /// <summary>
    /// Gets every line that was logged, in order.
    /// </summary>
    public List<RecordedLog> Entries { get; } = [];

    /// <summary>
    /// Gets the text of every line, with the text of any exception appended.
    /// </summary>
    public IEnumerable<string> Lines => Entries.Select(entry => entry.Text);

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add(new RecordedLog(logLevel, formatter(state, exception) + exception));
    }
}
