using System;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Estimates rendered text widths in pixels for automatic column sizing, without loading any fonts.
/// </summary>
/// <remarks>
/// Excel rounds glyphs to whole pixels depending on font, size and display scaling, so the exact width differs
/// between computers. The values here are fitted to Excel's own AutoFit and lean towards slightly too wide,
/// because Excel replaces numbers that do not fit with ####.
/// </remarks>
internal sealed class FontMetrics
{
    // Advance widths in thousandths of an em for U+0020..U+007E and U+00A0..U+00FF.
    private static readonly short[] Ascii =
    [
        226, 326, 401, 498, 507, 715, 682, 221, 303, 303, 498, 498, 250, 306, 252, 386,
        507, 507, 507, 507, 507, 507, 507, 507, 507, 507, 268, 268, 498, 498, 498, 463,
        894, 579, 544, 533, 615, 488, 459, 631, 623, 252, 319, 520, 420, 855, 646, 662,
        517, 673, 543, 459, 487, 642, 567, 890, 519, 487, 468, 307, 386, 307, 498, 498,
        291, 479, 525, 423, 525, 498, 305, 471, 525, 229, 239, 455, 229, 799, 525, 527,
        525, 525, 349, 391, 335, 525, 452, 715, 433, 453, 395, 314, 460, 314, 498
    ];

    private static readonly short[] Latin1 =
    [
        226, 326, 498, 507, 498, 507, 498, 498, 393, 834, 402, 512, 498, 306, 507, 394,
        339, 498, 336, 334, 292, 550, 586, 252, 307, 246, 422, 512, 636, 671, 675, 463,
        579, 579, 579, 579, 579, 579, 763, 533, 488, 488, 488, 488, 252, 252, 252, 252,
        625, 646, 662, 662, 662, 662, 662, 498, 664, 642, 642, 642, 642, 487, 517, 527,
        479, 479, 479, 479, 479, 479, 773, 423, 498, 498, 498, 498, 229, 229, 229, 229,
        525, 525, 527, 527, 527, 527, 527, 498, 529, 525, 525, 525, 525, 453, 525, 453
    ];

    private readonly double _digitPixels;
    private readonly double _textPixelsPerUnit;
    private readonly bool _isMonospaced;

    public FontMetrics(FontStyle font)
    {
        var (digit, regular, bold, isMonospaced) = GetFontFactors(font.Name);
        var fontPixels = font.Size * 96 / 72;
        _isMonospaced = isMonospaced;
        _textPixelsPerUnit = fontPixels * (font.Bold ? bold : regular) / 1000;
        // Column widths are defined in digits of the default font, so for that font the width is exact.
        _digitPixels = font.Name.Equals(FontStyle.Default.Name, StringComparison.OrdinalIgnoreCase) &&
                       font.Size.Equals(FontStyle.Default.Size)
            ? 7.45
            : fontPixels * digit * 1.04 + 0.75;
    }

    /// <summary>
    /// Measures the widest line of a text in pixels.
    /// </summary>
    public double Measure(string text)
    {
        var widest = 0d;
        var current = 0d;
        foreach (var character in text)
        {
            if (character == '\n')
            {
                widest = Math.Max(widest, current);
                current = 0;
            }
            else if (character is >= '0' and <= '9' || _isMonospaced && character is >= ' ' and < '\u1100')
            {
                current += _digitPixels;
            }
            else
            {
                current += GetWidth(character) * _textPixelsPerUnit;
            }
        }

        return Math.Max(widest, current);
    }

    /// <summary>
    /// Measures a number in pixels.
    /// </summary>
    public double Measure(byte[] number, int start, int count)
    {
        var width = 0d;
        for (var index = start; index < start + count; index++)
        {
            var character = (char)number[index];
            width += character is >= '0' and <= '9' || _isMonospaced
                ? _digitPixels
                : GetWidth(character) * _textPixelsPerUnit;
        }

        return width;
    }

    private static int GetWidth(char character) => character switch
    {
        < ' ' => 0,
        <= '~' => Ascii[character - ' '],
        >= '\u00A0' and <= '\u00FF' => Latin1[character - '\u00A0'],
        // Surrogates come in pairs that together form one full-width character.
        >= '\uD800' and <= '\uDFFF' => 500,
        // Hangul, CJK and other full-width scripts.
        >= '\u1100' and <= '\u11FF' or >= '\u2E80' and <= '\uD7FF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFF60' => 1000,
        _ => 600
    };

    // Digit width in em, followed by the regular and bold text width relative to unscaled Calibri.
    private static (double Digit, double Regular, double Bold, bool IsMonospaced) GetFontFactors(string name) =>
        name.ToUpperInvariant() switch
        {
            "CALIBRI" or "CARLITO" => (0.507, 1.08, 1.1, false),
            "APTOS NARROW" => (0.507, 1.04, 1.07, false),
            "APTOS" => (0.561, 1.1, 1.16, false),
            "ARIAL" or "HELVETICA" => (0.556, 1.15, 1.25, false),
            "CAMBRIA" => (0.554, 1.11, 1.2, false),
            "TIMES NEW ROMAN" => (0.5, 1.07, 1.13, false),
            "SEGOE UI" => (0.539, 1.16, 1.23, false),
            "TAHOMA" => (0.546, 1.17, 1.32, false),
            "TREBUCHET MS" => (0.524, 1.19, 1.25, false),
            "GEORGIA" => (0.65, 1.2, 1.37, false),
            "VERDANA" => (0.636, 1.34, 1.46, false),
            "CONSOLAS" => (0.55, 1, 1, true),
            "COURIER NEW" => (0.6, 1, 1, true),
            _ => (0.6, 1.2, 1.3, false)
        };
}
