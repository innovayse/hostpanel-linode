using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// One line the plugin logged, captured for assertions.
/// </summary>
/// <param name="Level">The level the line was written at.</param>
/// <param name="Text">The formatted line, with the text of any exception appended.</param>
internal sealed record RecordedLog(LogLevel Level, string Text);
