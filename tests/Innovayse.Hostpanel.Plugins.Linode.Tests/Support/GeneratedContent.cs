namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// The body of an answer that is read as a stream, as the body of a real answer is, and whose length is not announced.
/// </summary>
internal sealed class GeneratedContent : HttpContent
{
    /// <summary>
    /// How the body behaves after its first chunk.
    /// </summary>
    private readonly GeneratedBody _behaviour;

    /// <summary>
    /// Initializes the body.
    /// </summary>
    /// <param name="behaviour">How the body behaves after its first chunk.</param>
    public GeneratedContent(GeneratedBody behaviour)
    {
        _behaviour = behaviour;
    }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync()
    {
        return Task.FromResult<Stream>(new GeneratedStream(_behaviour));
    }

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
