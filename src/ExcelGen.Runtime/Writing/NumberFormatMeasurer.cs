using System;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Estimates how wide numbers and dates are once Excel has applied a number format.
/// </summary>
internal sealed class NumberFormatMeasurer
{
    // Excel shows at most this many characters for unformatted numbers.
    private const int MaximumGeneralLength = 11;
    private readonly FontMetrics _font;
    private readonly double _digitWidth;
    private readonly double _literalWidth;
    private readonly bool _isDate;
    private readonly bool _isGeneral;
    private readonly bool _hasThousandsSeparator;
    private readonly bool _isPercentage;
    private readonly int _integerDigits;
    private readonly int _decimals;

    public NumberFormatMeasurer(string? format, FontMetrics font)
    {
        _font = font;
        _digitWidth = font.Measure("0");
        if (format == null || format.StartsWith("General", StringComparison.OrdinalIgnoreCase))
        {
            _isGeneral = true;
            return;
        }

        var literals = new StringBuilder(); // Everything except digits; for dates, a complete sample.
        var isAfterDecimalPoint = false;
        for (var index = 0; index < format.Length && format[index] != ';'; index++)
        {
            var character = format[index];
            switch (character)
            {
                case '"':
                    literals.Append(ReadUntil(format, '"', ref index));
                    break;
                case '\\' or '_' when index + 1 < format.Length:
                    literals.Append(format[++index]);
                    break;
                case '*':
                    index++;
                    break;
                case '[':
                    _isDate |= AppendBracket(literals, ReadUntil(format, ']', ref index));
                    break;
                case '0' or '#' or '?':
                    if (isAfterDecimalPoint)
                        _decimals++;
                    else if (character == '0')
                        _integerDigits++;
                    break;
                case '.':
                    isAfterDecimalPoint = true;
                    literals.Append(character);
                    break;
                case ',':
                    _hasThousandsSeparator = true;
                    break;
                case '%':
                    _isPercentage = true;
                    literals.Append(character);
                    break;
                case 'A' or 'a' when string.Compare(format, index, "AM/PM", 0, 5, StringComparison.OrdinalIgnoreCase) == 0:
                    literals.Append("PM");
                    index += 4;
                    break;
                case 'y' or 'Y' or 'm' or 'M' or 'd' or 'D' or 'h' or 'H' or 's' or 'S':
                    literals.Append(ReadDatePart(format, ref index));
                    _isDate = true;
                    break;
                default:
                    literals.Append(character);
                    break;
            }
        }

        _literalWidth = _font.Measure(literals.ToString()) + (_isDate ? _decimals * _digitWidth : 0);
    }

    public double Measure(double value, string text)
    {
        if (_isGeneral)
            return _font.Measure(text.Length > MaximumGeneralLength ? text.Substring(0, MaximumGeneralLength) : text);
        if (_isDate)
            return _literalWidth;

        var magnitude = Math.Abs(_isPercentage ? value * 100 : value);
        var digits = Math.Max(Math.Max(_integerDigits, 1), magnitude >= 1 ? (int)Math.Floor(Math.Log10(magnitude)) + 1 : 1);
        var width = _literalWidth + (digits + _decimals) * _digitWidth;
        if (_hasThousandsSeparator)
            width += (digits - 1) / 3 * _font.Measure(".");
        return value < 0 ? width + _font.Measure("-") : width;
    }

    private static string ReadUntil(string format, char end, ref int index)
    {
        var start = index + 1;
        index = IndexOfOrEnd(format, end, start);
        return format.Substring(start, index - start);
    }

    private static string ReadDatePart(string format, ref int index)
    {
        var part = char.ToLowerInvariant(format[index]);
        var length = 1;
        while (index + 1 < format.Length && char.ToLowerInvariant(format[index + 1]) == part)
        {
            length++;
            index++;
        }

        return GetDateSample(part, length);
    }

    private static int IndexOfOrEnd(string format, char character, int start)
    {
        var index = format.IndexOf(character, start);
        return index < 0 ? format.Length : index;
    }

    // Brackets hold currency symbols ([$€-413]), elapsed time ([h]), or colors and conditions without width.
    private static bool AppendBracket(StringBuilder literals, string content)
    {
        if (content.Length > 0 && content[0] == '$')
        {
            literals.Append(content, 1, IndexOfOrEnd(content, '-', 1) - 1);
            return false;
        }

        if (content.Length == 0 || content.Trim('h', 'H', 'm', 'M', 's', 'S').Length > 0)
            return false;

        literals.Append("000");
        return true;
    }

    private static string GetDateSample(char part, int length) => (part, length) switch
    {
        ('y', > 2) => "0000",
        ('m', 3) => "Mmm",
        ('m', > 3) => "September",
        ('d', 3) => "Wed",
        ('d', > 3) => "Wednesday",
        _ => "00"
    };
}
