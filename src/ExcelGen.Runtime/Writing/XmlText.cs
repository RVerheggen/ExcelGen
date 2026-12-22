using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Escapes text for SpreadsheetML. Characters XML cannot represent use Excel's <c>_xHHHH_</c> notation.
/// </summary>
internal static class XmlText
{
    public static void Write(TextWriter writer, string value)
    {
        if (!NeedsEscaping(value))
        {
            writer.Write(value);
            return;
        }

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            switch (character)
            {
                case '&': writer.Write("&amp;"); break;
                case '<': writer.Write("&lt;"); break;
                case '>': writer.Write("&gt;"); break;
                case '"': writer.Write("&quot;"); break;
                case '\t' or '\n': writer.Write(character); break;
                // Excel stores line breaks as a single line feed.
                case '\r' when index + 1 < value.Length && value[index + 1] == '\n': break;
                case '\r': writer.Write('\n'); break;
                case '_' when IsEscapeSequence(value, index): writer.Write("_x005F_"); break;
                case < ' ' or >= '\uFFFE':
                    writer.Write("_x");
                    writer.Write(((int)character).ToString("X4", CultureInfo.InvariantCulture));
                    writer.Write('_');
                    break;
                default: writer.Write(character); break;
            }
        }
    }

    public static string Escape(string value)
    {
        using var writer = new StringWriter(new StringBuilder(value.Length), CultureInfo.InvariantCulture);
        Write(writer, value);
        return writer.ToString();
    }

    private static bool NeedsEscaping(string value)
    {
        foreach (var character in value)
        {
            if (character is < ' ' or '&' or '<' or '>' or '"' or '_' or >= '\uFFFE')
                return true;
        }

        return false;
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
