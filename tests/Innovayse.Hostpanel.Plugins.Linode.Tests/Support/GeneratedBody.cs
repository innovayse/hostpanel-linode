namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// How the body of a generated answer behaves after its first chunk.
/// </summary>
internal enum GeneratedBody
{
    /// <summary>
    /// The body goes on forever.
    /// </summary>
    Endless = 1,

    /// <summary>
    /// The body stops answering until the reader gives up.
    /// </summary>
    Stalls = 2,

    /// <summary>
    /// The connection breaks while the body is read.
    /// </summary>
    Breaks = 3,
}
