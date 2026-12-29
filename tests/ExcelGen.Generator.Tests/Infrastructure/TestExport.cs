using System.IO.Compression;
using System.Runtime.Loader;
using System.Runtime.Versioning;

namespace ExcelGen.Generator.Tests;

/// <summary>Compiles classes and an expression that exports them.</summary>
internal static class TestExport
{
    public static bool SupportsAsync { get; } = typeof(ExcelWorkbook).Assembly
        .GetCustomAttributes(false)
        .OfType<TargetFrameworkAttribute>()
        .Single()
        .FrameworkName
        .StartsWith(".NETCoreApp", StringComparison.Ordinal);

    /// <summary>
    /// The expression can use Create&lt;T&gt;() for a list with two items, Create(workbook => ...) for several sheets and
    /// ReadAsync(items).
    /// </summary>
    public static Func<ExcelWorkbook> Compile(string models, string workbook)
    {
        var usesAsync = workbook.Contains("ReadAsync", StringComparison.Ordinal);
        var result = GeneratorTestHarness.Run($$"""
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            using ExcelGen;
            namespace Demo;
            {{models}}
            public static class Program
            {
                public static ExcelWorkbook Run() => {{workbook}};

                private static List<T> Create<T>() where T : new() => new List<T> { new T(), new T() };

                private static ExcelWorkbook Create(Action<ExcelWorkbook> addSheets)
                {
                    var workbook = new ExcelWorkbook();
                    addSheets(workbook);
                    return workbook;
                }

                {{(usesAsync ? "private static async IAsyncEnumerable<T> ReadAsync<T>(IEnumerable<T> items) { await Task.CompletedTask; foreach (var item in items) yield return item; }" : string.Empty)}}
            }
            """);
        result.Compiles();

        using var assembly = new MemoryStream();
        Assert.True(result.UpdatedCompilation.Emit(assembly).Success);
        assembly.Position = 0;
        return new AssemblyLoadContext("Export", isCollectible: true)
            .LoadFromStream(assembly)
            .GetType("Demo.Program")!
            .GetMethod("Run")!
            .CreateDelegate<Func<ExcelWorkbook>>();
    }

    /// <summary>Returns the text of every file in the workbook.</summary>
    public static SortedDictionary<string, string> ReadParts(ExcelWorkbook workbook) =>
        // Rows that come in asynchronously cannot be saved synchronously. Everything here completes immediately.
        ReadParts(workbook.ToByteArrayAsync(cancellationToken: CancellationToken.None).GetAwaiter().GetResult());

    /// <summary>Returns the text of every file in the workbook. The bytes also contain the time of saving.</summary>
    public static SortedDictionary<string, string> ReadParts(byte[] workbook)
    {
        using var stream = new MemoryStream(workbook);
        using var archive = new ZipArchive(stream);
        var parts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            using var reader = new StreamReader(entry.Open());
            parts.Add(entry.FullName, reader.ReadToEnd());
        }

        return parts;
    }
}
