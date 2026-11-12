namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Support;

/// <summary>
/// A read-only stream that makes up its content: it answers one chunk of the letter x at once, then goes on forever,
/// waits until the reader gives up, or breaks the connection.
/// </summary>
internal sealed class GeneratedStream : Stream
{
    /// <summary>
    /// How the stream behaves after the first chunk.
    /// </summary>
    private readonly GeneratedBody _behaviour;

    /// <summary>
    /// Whether the first chunk has been given.
    /// </summary>
    private bool _firstChunkGiven;

    /// <summary>
    /// Initializes the stream.
    /// </summary>
    /// <param name="behaviour">How the stream behaves after the first chunk.</param>
    public GeneratedStream(GeneratedBody behaviour)
    {
        _behaviour = behaviour;
    }

    /// <inheritdoc/>
    public override bool CanRead => true;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_behaviour == GeneratedBody.Stalls && _firstChunkGiven)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (_behaviour == GeneratedBody.Breaks && _firstChunkGiven)
        {
            throw new IOException("connection reset by api.linode.com:443");
        }

        _firstChunkGiven = true;
        buffer.Span.Fill((byte)'x');
        return buffer.Length;
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
