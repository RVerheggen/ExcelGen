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

    [Fact]
    public async Task Saving_asynchronously_never_writes_synchronously()
    {
        var workbook = WorkbookFactory.Create();
        // Random text hardly compresses, so the file needs several buffers.
        var random = new Random(1);
        AddSheet(workbook, "Data", Enumerable.Range(0, 20_000).Select(_ => random.NextInt64().ToString("X")).ToList());
        await using var stream = new AsyncOnlyStream();

        await workbook.SaveToAsync(stream, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(stream.CanWrite);
        Assert.True(stream.Content.Length > 100_000);
        using var file = new ClosedXML.Excel.XLWorkbook(new MemoryStream(stream.Content.ToArray()));
        Assert.Equal(20_000, file.Worksheet(1).LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task A_failed_or_cancelled_asynchronous_export_writes_nothing()
    {
        await using var stream = new AsyncOnlyStream();
        var failing = ExcelFile.Create("Data", static _ => throw new InvalidOperationException("Database gone"));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => failing.SaveToAsync(stream, cancellationToken: TestContext.Current.CancellationToken));

        var workbook = ExcelFile.Create("Data", static _ => { });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => workbook.SaveToAsync(stream, cancellationToken: new CancellationToken(canceled: true)));

        Assert.Equal(0, stream.Content.Length);
    }

    [Fact]
    public void The_existing_file_is_kept_when_the_new_one_cannot_be_moved()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Other systems can move files that are in use.");
        var path = Path.Combine(_folder, "report.xlsx");
        File.WriteAllText(path, "old");

        // Like a virus scanner that is still reading the new file.
        FileStream? scanner = null;
        var workbook = ExcelFile.Create("Data", _ => scanner = new FileStream(
            Directory.GetFiles(_folder, "*.tmp").Single(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        try
        {
            Assert.ThrowsAny<Exception>(() => workbook.SaveAs(path));
            Assert.NotNull(scanner);
        }
        finally
        {
            scanner?.Dispose();
        }

        Assert.Equal("old", File.ReadAllText(path));
    }

    /// <summary>Refuses synchronous writing, like the response body in ASP.NET Core.</summary>
    private sealed class AsyncOnlyStream : Stream
    {
        public MemoryStream Content { get; } = new();
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Content.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            Content.WriteAsync(buffer, cancellationToken);

        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Synchronous operations are disallowed.");
        public override void Flush() => throw new InvalidOperationException("Synchronous operations are disallowed.");
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
