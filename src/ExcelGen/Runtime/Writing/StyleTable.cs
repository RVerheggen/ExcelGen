using System;
using System.Collections.Generic;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Collects the distinct styles of a workbook and writes them as <c>styles.xml</c>.
/// </summary>
internal sealed class StyleTable
{
    // Excel reserves the number format IDs below this one for built-in formats.
    private const int FirstCustomFormatId = 164;
    private const int InitialCapacity = 8;

    private const string LinkColor = "FF0563C1";

    private readonly bool _allowsCheckboxes;
    private readonly Dictionary<CellStyle, int> _indexes = new(InitialCapacity);
    private readonly List<CellStyle> _styles = new(InitialCapacity);
    private readonly List<FontStyle> _fonts = new();
    private readonly List<string> _fills = new();
    private readonly List<string> _formats = new();

    public StyleTable(bool allowsCheckboxes)
    {
        _allowsCheckboxes = allowsCheckboxes;
        // Index 0 is the workbook default.
        GetIndex(CellStyle.Default);
    }

    public int GetIndex(CellStyle style)
    {
        if (_indexes.TryGetValue(style, out var index))
            return index;

        // Excel considers a file damaged when the part that describes the checkbox is missing.
        if (style.IsCheckbox && !_allowsCheckboxes)
            throw new InvalidOperationException("Call EnableCheckboxes for the workbook before writing checkboxes.");

        AddIfMissing(_fonts, style.Font);
        if (style.Fill != null)
            AddIfMissing(_fills, style.Fill);
        if (style.Format != null)
            AddIfMissing(_formats, style.Format);

        index = _styles.Count;
        _indexes.Add(style, index);
        _styles.Add(style);
        return index;
    }

    public void Write(Utf8Writer writer)
    {
        writer.Write($"<styleSheet xmlns=\"{WorkbookPackage.MainNamespace}\">");
        WriteNumberFormats(writer);
        WriteFonts(writer);
        WriteFills(writer);
        writer.Write("<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>");
        writer.Write("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
        writer.Write("<cellXfs count=\"");
        writer.Write(_styles.Count);
        writer.Write("\">");
        foreach (var style in _styles)
            WriteStyle(writer, style);
        writer.Write("</cellXfs>");
        writer.Write("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
        writer.Write("</styleSheet>");
    }

    private void WriteNumberFormats(Utf8Writer writer)
    {
        if (_formats.Count == 0)
            return;

        writer.Write("<numFmts count=\"");
        writer.Write(_formats.Count);
        writer.Write("\">");
        for (var index = 0; index < _formats.Count; index++)
        {
            writer.Write("<numFmt numFmtId=\"");
            writer.Write(FirstCustomFormatId + index);
            writer.Write("\" formatCode=\"");
            XmlText.Write(writer, _formats[index]);
            writer.Write("\"/>");
        }

        writer.Write("</numFmts>");
    }

    private void WriteFonts(Utf8Writer writer)
    {
        writer.Write("<fonts count=\"");
        writer.Write(_fonts.Count);
        writer.Write("\">");
        foreach (var font in _fonts)
        {
            writer.Write(font.Bold ? "<font><b/>" : "<font>");
            if (font.IsLink)
                writer.Write("<u/>");
            writer.Write("<sz val=\"");
            writer.Write(font.Size);
            if ((font.Color ?? (font.IsLink ? LinkColor : null)) is { } color)
            {
                writer.Write("\"/><color rgb=\"");
                writer.Write(color);
            }

            writer.Write("\"/><name val=\"");
            XmlText.Write(writer, font.Name);
            writer.Write("\"/></font>");
        }

        writer.Write("</fonts>");
    }

    private void WriteFills(Utf8Writer writer)
    {
        // Excel always treats the first two fills as "none" and "gray125".
        writer.Write("<fills count=\"");
        writer.Write(_fills.Count + 2);
        writer.Write("\">");
        writer.Write("<fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>");
        foreach (var fill in _fills)
        {
            writer.Write(
                $"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"{fill}\"/><bgColor indexed=\"64\"/></patternFill></fill>");
        }

        writer.Write("</fills>");
    }

    private void WriteStyle(Utf8Writer writer, CellStyle style)
    {
        var format = style.Format == null
            ? style.BuiltInFormat
            : FirstCustomFormatId + _formats.IndexOf(style.Format);
        var fill = style.Fill == null ? 0 : _fills.IndexOf(style.Fill) + 2;
        writer.Write("<xf numFmtId=\"");
        writer.Write(format);
        writer.Write("\" fontId=\"");
        writer.Write(_fonts.IndexOf(style.Font));
        writer.Write("\" fillId=\"");
        writer.Write(fill);
        writer.Write("\" borderId=\"0\" xfId=\"0\"");
        writer.Write(" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment");
        writer.Write(" horizontal=\"");
        writer.Write(GetName(style.Horizontal));
        writer.Write("\" vertical=\"");
        writer.Write(GetName(style.Vertical));
        writer.Write("\"");
        writer.Write(style.Wrap ? " wrapText=\"1\"/>" : "/>");
        if (style.IsCheckbox)
            writer.Write(CheckboxPart.StyleExtension);
        writer.Write("</xf>");
    }

    private static string GetName(ExcelHorizontalAlignment alignment) => alignment switch
    {
        ExcelHorizontalAlignment.General => "general",
        ExcelHorizontalAlignment.Left => "left",
        ExcelHorizontalAlignment.Center => "center",
        ExcelHorizontalAlignment.Right => "right",
        ExcelHorizontalAlignment.Fill => "fill",
        ExcelHorizontalAlignment.Justify => "justify",
        ExcelHorizontalAlignment.CenterContinuous => "centerContinuous",
        ExcelHorizontalAlignment.Distributed => "distributed",
        _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported horizontal alignment")
    };

    private static string GetName(ExcelVerticalAlignment alignment) => alignment switch
    {
        ExcelVerticalAlignment.Top => "top",
        ExcelVerticalAlignment.Center => "center",
        ExcelVerticalAlignment.Bottom => "bottom",
        ExcelVerticalAlignment.Justify => "justify",
        ExcelVerticalAlignment.Distributed => "distributed",
        _ => throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Unsupported vertical alignment")
    };

    private static void AddIfMissing<T>(List<T> items, T item)
    {
        if (!items.Contains(item))
            items.Add(item);
    }
}
