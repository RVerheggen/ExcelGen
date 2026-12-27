#if !NET8_0_OR_GREATER
using System;
using System.IO;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Keeps track of the position of a stream that cannot do so itself. Does not close that stream.
/// </summary>
internal sealed class PositionTrackingStream(Stream target) : Stream
{
    private long _position;

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => _position;

    public override long Position
    {
        get => _position;
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        target.Write(buffer, offset, count);
        _position += count;
    }

    public override void Flush() => target.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
#endif
