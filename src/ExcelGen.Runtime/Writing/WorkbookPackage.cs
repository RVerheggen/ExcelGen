using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The workbook behind <see cref="ExcelGen.Abstractions.ExcelWorkbook"/>. Sheets are kept as finished XML and
/// combined into an .xlsx package when saving.
/// </summary>
internal sealed class WorkbookPackage
{
    public const string MainNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageNamespace = "http://schemas.openxmlformats.org/package/2006";
    private const string ContentTypePrefix = "application/vnd.openxmlformats-officedocument.spreadsheetml";
    private const int MaximumSheetNameLength = 31;

    private static readonly char[] InvalidSheetNameCharacters = [':', '\\', '/', '?', '*', '[', ']'];
    private readonly List<SheetWriter> _sheets = new();

    public StyleTable Styles { get; } = new();

    public SheetWriter AddSheet(string name)
    {
        ValidateSheetName(name);
        var sheet = new SheetWriter(name, Styles);
        _sheets.Add(sheet);
        return sheet;
    }

    public void Save(Stream stream)
    {
        if (_sheets.Count == 0)
            throw new InvalidOperationException("A workbook needs at least one worksheet.");

        foreach (var sheet in _sheets)
            sheet.Complete();

        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        WriteEntry(archive, "[Content_Types].xml", WriteContentTypes);
        WriteEntry(archive, "_rels/.rels", static writer => writer.Write(
            $"<Relationships xmlns=\"{PackageNamespace}/relationships\"><Relationship Id=\"rId1\" " +
            $"Type=\"{RelationshipNamespace}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"));
        WriteEntry(archive, "xl/workbook.xml", WriteWorkbook);
        WriteEntry(archive, "xl/_rels/workbook.xml.rels", WriteWorkbookRelationships);
        WriteEntry(archive, "xl/styles.xml", Styles.Write);
        for (var index = 0; index < _sheets.Count; index++)
            WriteEntry(archive, FormattableString.Invariant($"xl/worksheets/sheet{index + 1}.xml"), _sheets[index].Write);
    }

    private static void WriteEntry(ZipArchive archive, string name, Action<StreamWriter> write)
    {
        using var writer = new StreamWriter(
            // Optimal takes about three times as long for files that are roughly half the size.
            archive.CreateEntry(name, CompressionLevel.Fastest).Open(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n");
        write(writer);
    }

    private void WriteContentTypes(StreamWriter writer)
    {
        writer.Write($"<Types xmlns=\"{PackageNamespace}/content-types\">");
        writer.Write($"<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
        writer.Write("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        writer.Write($"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{ContentTypePrefix}.sheet.main+xml\"/>");
        writer.Write($"<Override PartName=\"/xl/styles.xml\" ContentType=\"{ContentTypePrefix}.styles+xml\"/>");
        for (var index = 1; index <= _sheets.Count; index++)
        {
            writer.Write(FormattableString.Invariant(
                $"<Override PartName=\"/xl/worksheets/sheet{index}.xml\" ContentType=\"{ContentTypePrefix}.worksheet+xml\"/>"));
        }

        writer.Write("</Types>");
    }

    private void WriteWorkbook(StreamWriter writer)
    {
        writer.Write($"<workbook xmlns=\"{MainNamespace}\" xmlns:r=\"{RelationshipNamespace}\"><sheets>");
        for (var index = 0; index < _sheets.Count; index++)
        {
            writer.Write(FormattableString.Invariant(
                $"<sheet name=\"{XmlText.Escape(_sheets[index].Name)}\" sheetId=\"{index + 1}\" r:id=\"rId{index + 1}\"/>"));
        }

        writer.Write("</sheets></workbook>");
    }

    private void WriteWorkbookRelationships(StreamWriter writer)
    {
        writer.Write($"<Relationships xmlns=\"{PackageNamespace}/relationships\">");
        for (var index = 1; index <= _sheets.Count; index++)
        {
            writer.Write(FormattableString.Invariant(
                $"<Relationship Id=\"rId{index}\" Type=\"{RelationshipNamespace}/worksheet\" Target=\"worksheets/sheet{index}.xml\"/>"));
        }

        writer.Write(FormattableString.Invariant(
            $"<Relationship Id=\"rId{_sheets.Count + 1}\" Type=\"{RelationshipNamespace}/styles\" Target=\"styles.xml\"/></Relationships>"));
    }

    private void ValidateSheetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Sheet name required", nameof(name));
        if (name.Length > MaximumSheetNameLength)
            throw new ArgumentException($"Sheet name '{name}' is longer than 31 characters", nameof(name));
        if (name.IndexOfAny(InvalidSheetNameCharacters) >= 0)
            throw new ArgumentException($"Sheet name '{name}' contains one of the invalid characters : \\ / ? * [ ]", nameof(name));
        if (name[0] == '\'' || name[name.Length - 1] == '\'')
            throw new ArgumentException($"Sheet name '{name}' cannot begin or end with an apostrophe", nameof(name));

        foreach (var character in name)
        {
            if (char.IsControl(character))
                throw new ArgumentException("Sheet name cannot contain control characters", nameof(name));
        }

        if (_sheets.Exists(sheet => string.Equals(sheet.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"A sheet named '{name}' already exists", nameof(name));
    }
}
