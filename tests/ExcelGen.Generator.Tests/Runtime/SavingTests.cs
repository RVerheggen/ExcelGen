using System.IO.Compression;
using ExcelGen.Abstractions;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public sealed class SavingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("excelgen-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Items_are_read_each_time_the_workbook_is_saved()
    {
        var items = new List<string> { "first" };
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", items);

        items.Add("second");
        using var one = ExcelFile.Open(workbook);
        items.Add("third");
        using var two = ExcelFile.Open(workbook);

        Assert.Equal(2, one.Worksheet(1).LastRowUsed()!.RowNumber());
        Assert.Equal(3, two.Worksheet(1).LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void Several_lists_become_sheets_in_the_order_they_were_added()
    {
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "People", ["Alice", "Bob"], autoSize: true);
        AddSheet(workbook, "Books", ["Dune"]);

        using var file = ExcelFile.Open(workbook);
        Assert.Equal(["People", "Books"], file.Worksheets.Select(static sheet => sheet.Name));
        Assert.Equal("Bob", file.Worksheet("People").Cell(2, 1).GetString());
        Assert.Equal("Dune", file.Worksheet("Books").Cell(1, 1).GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Queries_are_read_only_once(bool autoSize)
    {
        var reads = 0;
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", Query(), autoSize);

        Assert.Equal(0, reads);
        workbook.ToByteArray();
        Assert.Equal(1, reads);

        IEnumerable<string> Query()
        {
            reads++;
            yield return "x";
        }
    }

    [Fact]
    public void Auto_size_gives_lists_and_queries_the_same_result()
    {
        var items = Enumerable.Range(0, 5000).Select(static index => new string('x', index % 50)).ToList();
        var list = WorkbookFactory.Create();
        AddSheet(list, "Data", items, autoSize: true);
        var query = WorkbookFactory.Create();
        AddSheet(query, "Data", items.Where(static _ => true), autoSize: true);

        Assert.Equal(ReadSheet(query), ReadSheet(list));
        Assert.Contains("customWidth", ReadSheet(list), StringComparison.Ordinal);
    }

    [Fact]
    public void Optimal_compression_makes_files_smaller_with_the_same_content()
    {
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", Enumerable.Range(0, 5000).Select(static index => $"Item {index}").ToList());

        var fast = workbook.ToByteArray();
        var small = workbook.ToByteArray(CompressionLevel.Optimal);
        Assert.True(small.Length < fast.Length, $"{small.Length} is not smaller than {fast.Length}");
        Assert.Equal(ReadSheet(fast), ReadSheet(small));
    }

    [Fact]
    public void Saving_replaces_an_existing_file()
    {
        var path = Path.Combine(_folder, "export.xlsx");
        File.WriteAllText(path, new string('x', 100_000));
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", ["new"]);

        workbook.SaveAs(path);

        Assert.Contains("new", ReadSheet(File.ReadAllBytes(path)), StringComparison.Ordinal);
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void A_failed_export_keeps_the_existing_file()
    {
        var path = Path.Combine(_folder, "export.xlsx");
        File.WriteAllText(path, "old");
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", FailingQuery());

        Assert.Throws<TimeoutException>(() => workbook.SaveAs(path));

        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(_folder));

        static IEnumerable<string> FailingQuery()
        {
            yield return "x";
            throw new TimeoutException();
        }
    }

    [Fact]
    public void Rejects_missing_items_immediately()
    {
        Assert.Throws<ArgumentNullException>(() => AddSheet(WorkbookFactory.Create(), "Data", null!));
    }

    private static void AddSheet(ExcelWorkbook workbook, string name, IEnumerable<string> items, bool autoSize = false) =>
        ExcelGenRuntime.AddSheet(workbook, name, items, (worksheet, values) =>
        {
            if (autoSize)
                ExcelGenRuntime.EnableColumnAutoSize(worksheet);

            var row = 1;
            foreach (var value in values)
                ExcelGenRuntime.SetCellValue(worksheet, row++, 1, value);
        });

    private static string ReadSheet(ExcelWorkbook workbook) => ReadSheet(workbook.ToByteArray());

    private static string ReadSheet(byte[] file)
    {
        using var archive = new ZipArchive(new MemoryStream(file));
        using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        return reader.ReadToEnd();
    }

    [Fact]
    public void Saving_repeatedly_leaves_only_the_file_itself()
    {
        var path = Path.Combine(_folder, "repeated.xlsx");
        var workbook = WorkbookFactory.Create();
        AddSheet(workbook, "Data", ["x"]);

        workbook.SaveAs(path);
        workbook.SaveAs(path);

        Assert.Equal([path], Directory.GetFiles(_folder));
    }
}
