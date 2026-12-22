using System;
using System.Collections.Generic;
using System.IO;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Append-only buffer that grows in fixed-size chunks, so large sheets are never copied while growing.
/// </summary>
internal sealed class ChunkedBuffer : Stream
{
    private const int ChunkSize = 32 * 1024;
    private readonly List<byte[]> _chunks = new();
    private int _usedInLastChunk = ChunkSize;

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => (long)_chunks.Count * ChunkSize - (ChunkSize - _usedInLastChunk);

    public override long Position
    {
        get => Length;
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        while (count > 0)
        {
            if (_usedInLastChunk == ChunkSize)
            {
                _chunks.Add(new byte[ChunkSize]);
                _usedInLastChunk = 0;
            }

            var length = Math.Min(count, ChunkSize - _usedInLastChunk);
            Buffer.BlockCopy(buffer, offset, _chunks[_chunks.Count - 1], _usedInLastChunk, length);
            _usedInLastChunk += length;
            offset += length;
            count -= length;
        }
    }

    public void WriteTo(Stream destination)
    {
        for (var index = 0; index < _chunks.Count; index++)
            destination.Write(_chunks[index], 0, index == _chunks.Count - 1 ? _usedInLastChunk : ChunkSize);
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
