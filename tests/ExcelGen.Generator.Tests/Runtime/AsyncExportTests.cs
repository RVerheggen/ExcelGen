using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public sealed class AsyncExportTests : IDisposable
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using ExcelGen;
        namespace Demo;

        [ExcelClass(AutoSizeColumns = true, AutoFilter = true)]
        [ExcelStyleWhen(nameof(IsOld), TextColor = "#808080")]
        public class Row
        {
            [ExcelColumn] public string Name { get; set; } = "";
            [ExcelColumn(Total = ExcelTotal.Sum)] public int Amount { get; set; }
            [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool IsOld { get; set; }
        }

        [ExcelClass] public class Simple { [ExcelColumn] public int Id { get; set; } }
        public class Derived : Simple { }

        public static class Program
        {
            public static ExcelWorkbook Run(bool isAsync, Action<int, CancellationToken> onRow)
            {
                var workbook = new ExcelWorkbook();
                if (isAsync)
                {
                    workbook.AddSheet("Rows", ReadAsync(Rows(onRow, default)));
                    workbook.AddSheet("List", new List<Simple> { new Simple { Id = 1 } });
                    AddGeneric(workbook, ReadAsync(new[] { new Derived { Id = 2 } }));
                }
                else
                {
                    workbook.AddSheet("Rows", Rows(onRow, default));
                    workbook.AddSheet("List", new List<Simple> { new Simple { Id = 1 } });
                    workbook.AddSheet("Generic", new[] { new Derived { Id = 2 } });
                }

                return workbook;
            }

            public static ExcelWorkbook RunSimple(bool isEmpty, Action<int, CancellationToken> onRow) => Simples(isEmpty, onRow).ToExcel();

            private static void AddGeneric<T>(ExcelWorkbook workbook, IAsyncEnumerable<T> items) => workbook.AddSheet("Generic", items);

            private static IEnumerable<Row> Rows(Action<int, CancellationToken> onRow, CancellationToken token)
            {
                for (var index = 1; index <= 100; index++)
                {
                    onRow(index, token);
                    yield return new Row { Name = "Name " + index, Amount = index, IsOld = index % 3 == 0 };
                }
            }

            private static async IAsyncEnumerable<T> ReadAsync<T>(IEnumerable<T> items)
            {
                foreach (var item in items)
                {
                    await Task.Yield();
                    yield return item;
                }
            }

            private static async IAsyncEnumerable<Simple> Simples(
                bool isEmpty,
                Action<int, CancellationToken> onRow,
                [EnumeratorCancellation] CancellationToken token = default)
            {
                for (var index = 1; index <= 100 && !isEmpty; index++)
                {
                    await Task.Yield();
                    onRow(index, token);
                    yield return index == 50 ? null! : new Simple { Id = index };
                }
            }
        }
        """;

    private static readonly bool IsSupported = !typeof(ExcelGenRuntime).Assembly
        .GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName
        .StartsWith(".NETStandard", StringComparison.Ordinal);

    private readonly string _folder = Directory.CreateTempSubdirectory("ExcelGen").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Async_rows_give_the_same_file_as_a_normal_query()
    {
        var expected = Run("Run", false, static (_, _) => { }).ToByteArray();
        var workbook = Run("Run", true, static (_, _) => { });

        var actual = await workbook.ToByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        using var stream = new MemoryStream();
        await workbook.SaveToAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        var path = Path.Combine(_folder, "rows.xlsx");
        await workbook.SaveAsAsync(path, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ReadEntries(expected), ReadEntries(actual));
        Assert.Equal(ReadEntries(expected), ReadEntries(stream.ToArray()));
        Assert.Equal(ReadEntries(expected), ReadEntries(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)));
        Assert.Contains("SUBTOTAL(109,B2:B101)", ReadEntries(actual)["xl/worksheets/sheet1.xml"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Async_rows_can_be_empty()
    {
        var bytes = await Run("RunSimple", true, static (_, _) => { }).ToByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);

        using var file = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
        Assert.Equal(1, file.Worksheet(1).LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void Async_rows_need_an_async_method_to_save()
    {
        var workbook = Run("Run", true, static (_, _) => { });
        using var stream = new MemoryStream();
        var path = Path.Combine(_folder, "rows.xlsx");
        File.WriteAllText(path, "old");

        var exception = Assert.Throws<InvalidOperationException>(() => workbook.SaveTo(stream));
        Assert.Throws<InvalidOperationException>(() => workbook.SaveAs(path));
        Assert.Throws<InvalidOperationException>(() => workbook.ToByteArray());

        Assert.Contains("'Rows' come in asynchronously. Save with SaveAsAsync", exception.Message, StringComparison.Ordinal);
        Assert.Equal(0, stream.Length);
        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task A_query_that_fails_halfway_changes_nothing()
    {
        var workbook = Run("Run", true, static (row, _) =>
        {
            if (row == 60)
                throw new TimeoutException("Database gone");
        });
        using var stream = new MemoryStream();
        var path = Path.Combine(_folder, "rows.xlsx");
        await File.WriteAllTextAsync(path, "old", TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<TimeoutException>(() => workbook.SaveToAsync(stream, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<TimeoutException>(() => workbook.SaveAsAsync(path, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(0, stream.Length);
        Assert.Equal("old", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("RunSimple", false)] // This source gets the token.
    [InlineData("Run", true)] // This one ignores it.
    public async Task Cancelling_stops_reading_rows(string method, bool argument)
    {
        using var cancellation = new CancellationTokenSource();
        var lastRow = 0;
        var receivedToken = CancellationToken.None;
        var workbook = Run(method, argument, (row, token) =>
        {
            (lastRow, receivedToken) = (row, token);
            if (row == 10)
                cancellation.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => workbook.SaveAsAsync(Path.Combine(_folder, "rows.xlsx"), cancellationToken: cancellation.Token));

        Assert.Equal(10, lastRow);
        Assert.Equal(!argument, receivedToken.CanBeCanceled);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task A_missing_async_row_is_reported_with_its_position()
    {
        var workbook = Run("RunSimple", false, static (_, _) => { });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => workbook.ToByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));

        Assert.StartsWith("Item 50 of the list is null", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Normal_lists_can_be_saved_with_the_async_methods()
    {
        var workbook = ExcelFile.Create("Data", static worksheet => ExcelGenRuntime.SetCellValue(worksheet, 1, 1, "x"));
        var path = Path.Combine(_folder, "list.xlsx");

        await workbook.SaveAsAsync(path, cancellationToken: TestContext.Current.CancellationToken);
        await workbook.SaveAsAsync(path, cancellationToken: TestContext.Current.CancellationToken);
        var bytes = await workbook.ToByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ReadEntries(workbook.ToByteArray()), ReadEntries(bytes));
        Assert.Equal(ReadEntries(bytes), ReadEntries(await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void Async_methods_are_only_generated_when_the_runtime_supports_them()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass] public class Row { [ExcelColumn] public int Id { get; set; } }
            """);

        result.Compiles();
        Assert.Equal(IsSupported, result.UpdatedCompilation.SyntaxTrees.Any(static tree =>
            tree.ToString().Contains("IAsyncEnumerable", StringComparison.Ordinal)));
    }

    private static ExcelWorkbook Run(string method, bool argument, Action<int, CancellationToken> onRow)
    {
        Assert.SkipUnless(IsSupported, "The build for older frameworks does not read rows asynchronously.");
        var result = GeneratorTestHarness.Run(Source);
        result.Compiles();
        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly).Success);
        assembly.Position = 0;
        return new AssemblyLoadContext("Async export", isCollectible: true)
            .LoadFromStream(assembly)
            .GetType("Demo.Program")!
            .GetMethod(method)!
            .CreateDelegate<Func<bool, Action<int, CancellationToken>, ExcelWorkbook>>()(argument, onRow);
    }

    private static Dictionary<string, string> ReadEntries(byte[] file)
    {
        using var archive = new ZipArchive(new MemoryStream(file));
        return archive.Entries.ToDictionary(static entry => entry.FullName, static entry =>
        {
            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        });
    }
}
