using System.Runtime.InteropServices;

namespace ExcelGen.Abstractions;

/// <summary>
/// Represents an RGB color used for Excel styling.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct ExcelColor(byte r, byte g, byte b)
{
    public byte R { get; } = r;
    public byte G { get; } = g;
    public byte B { get; } = b;

    /// <summary>White color (255,255,255)</summary>
    public static ExcelColor White => new(255, 255, 255);

    /// <summary>Black color (0,0,0)</summary>
    public static ExcelColor Black => new(0, 0, 0);

    /// <summary>Creates a color from a hex RGB value (e.g. 0xFF00FF).</summary>
    public static ExcelColor FromHex(int rgb)
        => new(
            (byte)((rgb >> 16) & 0xFF),
            (byte)((rgb >> 8) & 0xFF),
            (byte)(rgb & 0xFF)
        );
}