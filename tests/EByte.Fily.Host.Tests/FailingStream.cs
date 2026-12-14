namespace EByte.Fily.Host.Tests;

/// <summary>A request body that breaks off after some bytes, like a connection that drops.</summary>
internal sealed class FailingStream : Stream
{
    private readonly MemoryStream _memoryStream;

    /// <summary>Creates the stream.</summary>
    /// <param name="bytes">The bytes it delivers before it fails.</param>
    public FailingStream(byte[] bytes)
    {
        _memoryStream = new MemoryStream(bytes);
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _memoryStream.Read(buffer, offset, count);
        return read > 0 ? read : throw new IOException("The connection dropped.");
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
