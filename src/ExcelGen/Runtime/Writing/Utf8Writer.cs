using System;
using System.Globalization;
using System.IO;
using System.Text;
#if NET8_0_OR_GREATER
using System.Buffers;
#endif

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Writes text and numbers as UTF-8 to a stream that can be switched, without allocating for each value.
/// </summary>
internal sealed class Utf8Writer : IDisposable
{
    private const int BufferSize = 32 * 1024;
    private const int MaximumNumberLength = 64;
    private const int MaximumBytesPerCharacter = 3;
    private const int MaximumCharactersPerWrite = BufferSize / MaximumBytesPerCharacter;

#if NET8_0_OR_GREATER
    private readonly byte[] _buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
#else
    private readonly byte[] _buffer = new byte[BufferSize];
#endif
    private Stream _target = Stream.Null;
    private int _position;

    /// <summary>Gives the buffer back for reuse. Nothing may be written afterwards.</summary>
    public void Dispose()
    {
        _target = Stream.Null;
        _position = 0;
#if NET8_0_OR_GREATER
        ArrayPool<byte>.Shared.Return(_buffer);
#endif
    }

    /// <summary>Sends everything written from now on to another stream.</summary>
    public void SetTarget(Stream target)
    {
        Flush();
        _target = target;
    }

    public void Flush()
    {
        if (_position > 0)
            _target.Write(_buffer, 0, _position);
        _position = 0;
    }

    public void Write(string text) => Write(text, 0, text.Length);

    public void Write(string text, int start, int count)
    {
        while (count > 0)
        {
            var length = Math.Min(count, MaximumCharactersPerWrite);
            if (length < count && char.IsHighSurrogate(text[start + length - 1]))
                length--;

            EnsureSpace(length * MaximumBytesPerCharacter);
            _position += Encoding.UTF8.GetBytes(text, start, length, _buffer, _position);
            start += length;
            count -= length;
        }
    }

    /// <summary>Writes a short piece of prepared XML.</summary>
    public void Write(byte[] bytes)
    {
        EnsureSpace(bytes.Length);
#if NET8_0_OR_GREATER
        bytes.CopyTo(_buffer.AsSpan(_position));
#else
        Buffer.BlockCopy(bytes, 0, _buffer, _position, bytes.Length);
#endif
        _position += bytes.Length;
    }

    /// <summary>Writes a part of a short piece of prepared XML.</summary>
    public void Write(byte[] bytes, int start, int count)
    {
        EnsureSpace(count);
        Buffer.BlockCopy(bytes, start, _buffer, _position, count);
        _position += count;
    }

    /// <summary>Writes a number or identifier and returns its length.</summary>
#if NET8_0_OR_GREATER
    public int Write<T>(T value)
        where T : struct, IUtf8SpanFormattable
    {
        EnsureSpace(MaximumNumberLength);
        value.TryFormat(_buffer.AsSpan(_position), out var length, default, CultureInfo.InvariantCulture);
        _position += length;
        return length;
    }
#else
    public int Write<T>(T value)
        where T : struct, IFormattable
    {
        // Without "R", .NET Framework rounds floating-point numbers. Other types do not support it.
        var text = value.ToString(value is double or float ? "R" : null, CultureInfo.InvariantCulture);
        Write(text);
        return text.Length;
    }
#endif

    /// <summary>Measures the last characters written, which must be ASCII.</summary>
    public double MeasureLast(int length, int maximumLength, FontMetrics font) =>
        font.Measure(_buffer, _position - length, Math.Min(length, maximumLength));

    private void EnsureSpace(int count)
    {
        if (_buffer.Length - _position < count)
            Flush();
    }
}
