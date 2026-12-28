using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class IncrementalGenerationTests
{
    private const string Person = """
        using ExcelGen;
        namespace Demo;
        [ExcelClass] public class Person : Entity { [ExcelColumn] public string Name { get; set; } = ""; [ExcelColumn] public System.DayOfWeek Day { get; set; } }
        """;

    private const string Book = """
        using ExcelGen;
        namespace Demo;
        [ExcelClass] public class Book { [ExcelColumn] public string Title { get; set; } = ""; }
        """;

    private const string Entity = """
        using ExcelGen;
        namespace Demo;
        public class Entity { [ExcelColumn] public int Id { get; set; } }
        """;

    [Theory]
    [InlineData(2, Entity + " public class Unrelated { }")]
    [InlineData(0, "// moves every location\n\n" + Person + " public class AlsoUnrelated { }")]
    public void Unrelated_edits_do_not_regenerate_any_code(int editedSource, string newSource)
    {
        var result = GeneratorTestHarness.RunAfterEdit([Person, Book, Entity], editedSource, newSource);

        Assert.Equal(3, result.GeneratedSources.Length);
        Assert.Empty(ChangedSources(result));
    }

    [Fact]
    public void Changing_a_base_column_regenerates_only_the_affected_mapper()
    {
        var result = GeneratorTestHarness.RunAfterEdit(
            [Person, Book, Entity],
            2,
            Entity.Replace("int Id", "int Number", StringComparison.Ordinal));

        Assert.Equal(["Person_ExcelMapper.g.cs"], ChangedSources(result));
        Assert.Contains(
            "item.Number",
            result.GeneratedSources.Single(static source => source.HintName == "Person_ExcelMapper.g.cs").SourceText.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Changing_the_project_defaults_regenerates_the_mappers_that_follow_them()
    {
        var result = GeneratorTestHarness.RunAfterEdit(
            [Person, Book.Replace("[ExcelClass]", "[ExcelClass(FontName = \"Arial\")]", StringComparison.Ordinal), Entity, Defaults("Calibri")],
            3,
            Defaults("Verdana"));

        Assert.Equal(["Person_ExcelMapper.g.cs"], ChangedSources(result));

        static string Defaults(string font) => $"[assembly: ExcelGen.ExcelDefaults(FontName = \"{font}\")]";
    }

    [Fact]
    public void Removing_a_model_updates_only_the_dispatcher()
    {
        var result = GeneratorTestHarness.RunAfterEdit([Person, Book, Entity], 1, "namespace Demo;");

        Assert.Equal(2, result.GeneratedSources.Length);
        Assert.Equal(["ExcelGen_Dispatcher.g.cs"], ChangedSources(result));
    }

    [Fact]
    public void Diagnostics_follow_the_code_when_it_moves()
    {
        const string invalid = """
            using ExcelGen;
            [ExcelClass] public class Person { [ExcelColumn(Width = -1)] public string Name { get; set; } = ""; }
            """;

        var result = GeneratorTestHarness.RunAfterEdit([invalid], 0, "\n\n\n" + invalid);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("EXCELGEN009", diagnostic.Id);
        Assert.Equal(4, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public void Partial_classes_generate_one_mapper()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            [ExcelClass] public partial class Person { [ExcelColumn] public string Name { get; set; } = ""; }
            [System.Obsolete] public partial class Person { [ExcelColumn] public int Age { get; set; } }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Equal(2, result.RunResult.Results.Single().GeneratedSources.Length);
    }

    private static string[] ChangedSources(GeneratorRunResult result) =>
        result.TrackedOutputSteps
            .SelectMany(static step => step.Value)
            .SelectMany(static step => step.Outputs)
            .Where(static output => output.Reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged or IncrementalStepRunReason.Removed))
            .SelectMany(static output => GetHintNames(output.Value))
            .ToArray();

    // Output values are an internal (sources, diagnostics) tuple; its text contains the hint names.
    private static IEnumerable<string> GetHintNames(object value)
    {
        var sources = (System.Collections.IEnumerable)((System.Runtime.CompilerServices.ITuple)value)[0]!;
        foreach (var source in sources)
            yield return (string)source.GetType().GetProperty("HintName")!.GetValue(source)!;
    }
}
