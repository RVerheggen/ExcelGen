using System;
using System.Collections.Generic;
using System.IO;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// Collects the distinct styles of a workbook and writes them as <c>styles.xml</c>.
/// </summary>
internal sealed class StyleTable
{
    // Excel reserves the number format IDs below this one for built-in formats.
    private const int FirstCustomFormatId = 164;

    private readonly IndexedSet<CellStyle> _styles = new();
    private readonly IndexedSet<FontStyle> _fonts = new();
    private readonly IndexedSet<string> _fills = new();
    private readonly IndexedSet<string> _formats = new();

    public StyleTable()
    {
        // Index 0 is the workbook default.
        GetIndex(CellStyle.Default);
    }

    public int GetIndex(CellStyle style)
    {
        _fonts.Add(style.Font);
        if (style.Fill != null)
            _fills.Add(style.Fill);
        if (style.Format != null)
            _formats.Add(style.Format);
        return _styles.Add(style);
    }

    public void Write(TextWriter writer)
    {
        writer.Write($"<styleSheet xmlns=\"{WorkbookPackage.MainNamespace}\">");
        WriteNumberFormats(writer);
        WriteFonts(writer);
        WriteFills(writer);
        writer.Write("<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>");
        writer.Write("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
        writer.Write(FormattableString.Invariant($"<cellXfs count=\"{_styles.Items.Count}\">"));
        foreach (var style in _styles.Items)
            WriteStyle(writer, style);
        writer.Write("</cellXfs>");
        writer.Write("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
        writer.Write("</styleSheet>");
    }

    private void WriteNumberFormats(TextWriter writer)
    {
        if (_formats.Items.Count == 0)
            return;

        writer.Write(FormattableString.Invariant($"<numFmts count=\"{_formats.Items.Count}\">"));
        for (var index = 0; index < _formats.Items.Count; index++)
        {
            writer.Write(FormattableString.Invariant(
                $"<numFmt numFmtId=\"{FirstCustomFormatId + index}\" formatCode=\"{XmlText.Escape(_formats.Items[index])}\"/>"));
        }

        writer.Write("</numFmts>");
    }

    private void WriteFonts(TextWriter writer)
    {
        writer.Write(FormattableString.Invariant($"<fonts count=\"{_fonts.Items.Count}\">"));
        foreach (var font in _fonts.Items)
        {
            writer.Write(font.Bold ? "<font><b/>" : "<font>");
            writer.Write(FormattableString.Invariant(
                $"<sz val=\"{font.Size}\"/><name val=\"{XmlText.Escape(font.Name)}\"/></font>"));
        }

        writer.Write("</fonts>");
    }

    private void WriteFills(TextWriter writer)
    {
        // Excel always treats the first two fills as "none" and "gray125".
        writer.Write(FormattableString.Invariant($"<fills count=\"{_fills.Items.Count + 2}\">"));
        writer.Write("<fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>");
        foreach (var fill in _fills.Items)
        {
            writer.Write(
                $"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"{fill}\"/><bgColor indexed=\"64\"/></patternFill></fill>");
        }

        writer.Write("</fills>");
    }

    private void WriteStyle(TextWriter writer, CellStyle style)
    {
        var format = style.Format == null
            ? style.BuiltInFormat
            : FirstCustomFormatId + _formats.IndexOf(style.Format);
        var fill = style.Fill == null ? 0 : _fills.IndexOf(style.Fill) + 2;
        writer.Write(FormattableString.Invariant(
            $"<xf numFmtId=\"{format}\" fontId=\"{_fonts.IndexOf(style.Font)}\" fillId=\"{fill}\" borderId=\"0\" xfId=\"0\""));
        writer.Write(" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment");
        writer.Write($" horizontal=\"{GetName(style.Horizontal)}\" vertical=\"{GetName(style.Vertical)}\"");
        writer.Write(style.Wrap ? " wrapText=\"1\"/></xf>" : "/></xf>");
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

    private sealed class IndexedSet<T>
        where T : notnull
    {
        private readonly Dictionary<T, int> _indexes = new();
        private readonly List<T> _items = new();

        public IReadOnlyList<T> Items => _items;

        public int IndexOf(T item) => _indexes[item];

        public int Add(T item)
        {
            if (_indexes.TryGetValue(item, out var index))
                return index;

            index = _items.Count;
            _indexes.Add(item, index);
            _items.Add(item);
            return index;
        }
    }
}
