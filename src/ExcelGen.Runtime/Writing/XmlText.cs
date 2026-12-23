using System;
using System.Globalization;
#if NET8_0_OR_GREATER
using System.Buffers;
#endif

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Escapes text for SpreadsheetML. Characters XML cannot represent use Excel's <c>_xHHHH_</c> notation.
/// </summary>
internal static class XmlText
{
#if NET8_0_OR_GREATER
    private static readonly SearchValues<char> SpecialCharacters = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000A\u000B\u000C\u000D\u000E\u000F" +
        "\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F" +
        "&<>\"_\uFFFE\uFFFF");
#endif

    public static void Write(Utf8Writer writer, string value)
    {
        var start = 0;
        while (true)
        {
            var index = IndexOfSpecialCharacter(value, start);
            if (index < 0)
            {
                writer.Write(value, start, value.Length - start);
                return;
            }

            writer.Write(value, start, index - start);
            WriteSpecialCharacter(writer, value, index);
            start = index + 1;
        }
    }

    private static void WriteSpecialCharacter(Utf8Writer writer, string value, int index)
    {
        var character = value[index];
        switch (character)
        {
            case '&': writer.Write("&amp;"); break;
            case '<': writer.Write("&lt;"); break;
            case '>': writer.Write("&gt;"); break;
            case '"': writer.Write("&quot;"); break;
            // Excel stores line breaks as a single line feed.
            case '\r' when index + 1 < value.Length && value[index + 1] == '\n': break;
            case '\r': writer.Write("\n"); break;
            case '_' when IsEscapeSequence(value, index): writer.Write("_x005F_"); break;
            case '\t' or '\n' or '_': writer.Write(value, index, 1); break;
            default:
                writer.Write("_x");
                writer.Write(((int)character).ToString("X4", CultureInfo.InvariantCulture));
                writer.Write("_");
                break;
        }
    }

    private static int IndexOfSpecialCharacter(string value, int start)
    {
#if NET8_0_OR_GREATER
        var index = value.AsSpan(start).IndexOfAny(SpecialCharacters);
        return index < 0 ? -1 : start + index;
#else
        for (var index = start; index < value.Length; index++)
        {
            if (value[index] is < ' ' or '&' or '<' or '>' or '"' or '_' or >= '\uFFFE')
                return index;
        }

        return -1;
#endif
    }

    // Literal text that looks like _xHHHH_ would otherwise be decoded by Excel.
    private static bool IsEscapeSequence(string value, int index)
    {
        if (index + 6 >= value.Length || value[index + 1] != 'x' || value[index + 6] != '_')
            return false;

        for (var offset = 2; offset < 6; offset++)
        {
            if (!Uri.IsHexDigit(value[index + offset]))
                return false;
        }

        return true;
    }
}
