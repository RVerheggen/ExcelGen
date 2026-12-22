namespace ExcelGen.Generator.Tests;

public class FormattingGenerationTests
{
    [Fact]
    public void Generates_worksheet_and_column_formatting_in_layout_order()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass(WrapText = WrapText.Wrap, AutoSizeColumns = true)]
            public class Person
            {
                [ExcelColumn(
                    Width = 24,
                    IsHidden = true,
                    HorizontalAlignment = ExcelHorizontalAlignment.Center,
                    VerticalAlignment = ExcelVerticalAlignment.Top,
                    WrapText = WrapText.None)]
                public string Name { get; set; } = "";

                [ExcelColumn(IsHidden = false, WrapText = WrapText.Inherit)]
                public string Notes { get; set; } = "";
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();

        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        Assert.Contains("SetWorksheetWrapText(ws, WrapText.Wrap)", source, StringComparison.Ordinal);
        Assert.Contains(
            "SetColumnHorizontalAlignment(ws, 1, ExcelHorizontalAlignment.Center)",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "SetColumnVerticalAlignment(ws, 1, ExcelVerticalAlignment.Top)",
            source,
            StringComparison.Ordinal);
        Assert.Contains("SetColumnWrapText(ws, 1, WrapText.None)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetColumnWrapText(ws, 2", source, StringComparison.Ordinal);
        Assert.Contains("SetColumnHidden(ws, 1, true)", source, StringComparison.Ordinal);
        Assert.Contains("SetColumnHidden(ws, 2, false)", source, StringComparison.Ordinal);

        AssertExecutionOrder(
            source,
            "SetWorksheetWrapText(ws, WrapText.Wrap)",
            "ApplyColumnStyles(ws)",
            "WriteHeader(ws)",
            "WriteRow(ws, row++, it)",
            "AdjustColumnsToContents(ws)",
            "ApplyExplicitColumnWidths(ws)",
            "ApplyColumnVisibility(ws)");
    }

    [Theory]
    [InlineData("General")]
    [InlineData("Left")]
    [InlineData("Center")]
    [InlineData("Right")]
    [InlineData("Fill")]
    [InlineData("Justify")]
    [InlineData("CenterContinuous")]
    [InlineData("Distributed")]
    public void Generates_every_horizontal_alignment(string alignment)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(HorizontalAlignment = ExcelHorizontalAlignment.{{alignment}})]
                public string Name { get; set; } = "";
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Contains(
            $"SetColumnHorizontalAlignment(ws, 1, ExcelHorizontalAlignment.{alignment})",
            result.GeneratedSource("Person_ExcelMapper.g.cs"),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Top")]
    [InlineData("Center")]
    [InlineData("Bottom")]
    [InlineData("Justify")]
    [InlineData("Distributed")]
    public void Generates_every_vertical_alignment(string alignment)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn(VerticalAlignment = ExcelVerticalAlignment.{{alignment}})]
                public string Name { get; set; } = "";
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
        Assert.Contains(
            $"SetColumnVerticalAlignment(ws, 1, ExcelVerticalAlignment.{alignment})",
            result.GeneratedSource("Person_ExcelMapper.g.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Does_not_emit_omitted_formatting_properties()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                [ExcelColumn] public string Name { get; set; } = "";
            }
            """);

        var source = result.GeneratedSource("Person_ExcelMapper.g.cs");
        Assert.DoesNotContain("SetWorksheetWrapText", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetColumnHorizontalAlignment", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetColumnVerticalAlignment", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetColumnWrapText", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SetColumnHidden", source, StringComparison.Ordinal);
    }

    private static void AssertExecutionOrder(string source, params string[] statements)
    {
        var previousIndex = -1;
        foreach (var statement in statements)
        {
            var index = source.IndexOf(statement, StringComparison.Ordinal);
            Assert.True(index > previousIndex, $"Expected '{statement}' after the previous call.{Environment.NewLine}{source}");
            previousIndex = index;
        }
    }
}
