using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The workbook behind <see cref="ExcelGen.Abstractions.ExcelWorkbook"/>. Remembers the added sheets and
/// writes them one after another when saving, so their size does not affect memory use.
/// </summary>
internal sealed class WorkbookPackage
{
    public const string MainNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageNamespace = "http://schemas.openxmlformats.org/package/2006";
    private const string ContentTypePrefix = "application/vnd.openxmlformats-officedocument.spreadsheetml";
    private const int MaximumSheetNameLength = 31;

    private static readonly char[] InvalidSheetNameCharacters = [':', '\\', '/', '?', '*', '[', ']'];
    private readonly List<SheetSource> _sheets = new();

    public bool HasCheckboxes { get; set; }

    public void AddSheet(SheetSource sheet)
    {
        ValidateSheetName(sheet.Name);
        _sheets.Add(sheet);
    }

    public void Save(Stream stream, CompressionLevel compression)
    {
        if (_sheets.Count == 0)
            throw new InvalidOperationException("A workbook needs at least one worksheet.");

        using var writer = new Utf8Writer();
        var styles = new StyleTable(HasCheckboxes);
#if !NET8_0_OR_GREATER
        // On .NET Framework, ZipArchive asks every stream for its position.
        if (!stream.CanSeek)
            stream = new PositionTrackingStream(stream);
#endif
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        WriteEntry("[Content_Types].xml", _ => WriteContentTypes(writer));
        WriteEntry("_rels/.rels", _ => writer.Write(
            $"<Relationships xmlns=\"{PackageNamespace}/relationships\"><Relationship Id=\"rId1\" " +
            $"Type=\"{RelationshipNamespace}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"));
        WriteEntry("xl/workbook.xml", _ => WriteWorkbook(writer));
        WriteEntry("xl/_rels/workbook.xml.rels", _ => WriteWorkbookRelationships(writer));
        for (var index = 0; index < _sheets.Count; index++)
        {
            var sheet = _sheets[index];
            WriteEntry(
                FormattableString.Invariant($"xl/worksheets/sheet{index + 1}.xml"),
                entry => sheet.Write(writer, entry, styles));
        }

        if (HasCheckboxes)
            WriteEntry(CheckboxPart.EntryName, _ => writer.Write(CheckboxPart.Content));

        // Last, because the sheets determine which styles exist.
        WriteEntry("xl/styles.xml", _ => styles.Write(writer));

        void WriteEntry(string name, Action<Stream> write)
        {
            using var entry = archive.CreateEntry(name, compression).Open();
            writer.SetTarget(entry);
            writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n");
            write(entry);
            writer.Flush();
        }
    }

    private void WriteContentTypes(Utf8Writer writer)
    {
        writer.Write($"<Types xmlns=\"{PackageNamespace}/content-types\">");
        writer.Write($"<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
        writer.Write("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
        writer.Write($"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{ContentTypePrefix}.sheet.main+xml\"/>");
        writer.Write($"<Override PartName=\"/xl/styles.xml\" ContentType=\"{ContentTypePrefix}.styles+xml\"/>");
        for (var index = 1; index <= _sheets.Count; index++)
        {
            writer.Write("<Override PartName=\"/xl/worksheets/sheet");
            writer.Write(index);
            writer.Write($".xml\" ContentType=\"{ContentTypePrefix}.worksheet+xml\"/>");
        }

        if (HasCheckboxes)
            writer.Write($"<Override PartName=\"/{CheckboxPart.EntryName}\" ContentType=\"{CheckboxPart.ContentType}\"/>");

        writer.Write("</Types>");
    }

    private void WriteWorkbook(Utf8Writer writer)
    {
        writer.Write($"<workbook xmlns=\"{MainNamespace}\" xmlns:r=\"{RelationshipNamespace}\">");
        writer.Write("<bookViews><workbookView/></bookViews><sheets>");
        for (var index = 0; index < _sheets.Count; index++)
        {
            writer.Write("<sheet name=\"");
            XmlText.Write(writer, _sheets[index].Name);
            writer.Write("\" sheetId=\"");
            writer.Write(index + 1);
            writer.Write("\" r:id=\"rId");
            writer.Write(index + 1);
            writer.Write("\"/>");
        }

        writer.Write("</sheets></workbook>");
    }

    private void WriteWorkbookRelationships(Utf8Writer writer)
    {
        writer.Write($"<Relationships xmlns=\"{PackageNamespace}/relationships\">");
        for (var index = 1; index <= _sheets.Count; index++)
        {
            writer.Write("<Relationship Id=\"rId");
            writer.Write(index);
            writer.Write($"\" Type=\"{RelationshipNamespace}/worksheet\" Target=\"worksheets/sheet");
            writer.Write(index);
            writer.Write(".xml\"/>");
        }

        writer.Write("<Relationship Id=\"rId");
        writer.Write(_sheets.Count + 1);
        writer.Write($"\" Type=\"{RelationshipNamespace}/styles\" Target=\"styles.xml\"/>");
        if (HasCheckboxes)
        {
            writer.Write("<Relationship Id=\"rId");
            writer.Write(_sheets.Count + 2);
            writer.Write($"\" Type=\"{CheckboxPart.RelationshipType}\" Target=\"{CheckboxPart.Target}\"/>");
        }

        writer.Write("</Relationships>");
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
