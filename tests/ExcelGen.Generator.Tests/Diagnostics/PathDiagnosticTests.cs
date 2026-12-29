namespace ExcelGen.Generator.Tests;

public sealed class PathDiagnosticTests
{
    [Theory]
    [InlineData("[ExcelColumn(Path = \"\")]", "Value.", "the path is empty")]
    [InlineData("[ExcelColumn(Path = \"Nam\")]", "Value.Nam", "'Data' has no property 'Nam'")]
    [InlineData("[ExcelColumn(Path = \"name\")]", "Value.name", "'Data' has no property 'name'")]
    [InlineData("[ExcelColumn(Path = \"Name.\")]", "Value.Name.", "'string' has no property ''")]
    [InlineData("[ExcelColumn(Path = \"Next.Other\")]", "Value.Next.Other", "'Data' has no property 'Other'")]
    [InlineData("[ExcelColumn(Path = \"Field\")]", "Value.Field", "'Data' has no property 'Field'")]
    [InlineData("[ExcelColumn(Path = \"Items.Count.Item\")]", "Value.Items.Count.Item", "'int' has no property 'Item'")]
    [InlineData("[ExcelColumn(Path = \"Hidden\")]", "Value.Hidden", "'Hidden' of 'Data' is not a public property that can be read")]
    [InlineData("[ExcelColumn(Path = \"Static\")]", "Value.Static", "'Static' of 'Data' is not a public property that can be read")]
    [InlineData("[ExcelColumn(Path = \"WriteOnly\")]", "Value.WriteOnly", "'WriteOnly' of 'Data' is not a public property that can be read")]
    [InlineData("[ExcelColumn(Path = \"Name\")] [ExcelColumn(Path = \"Name\", Name = \"B\")]", "Value.Name", "there is already a column called 'ValueName'")]
    [InlineData("[ExcelColumn(Path = \"Taken\")]", "Value.Taken", "there is already a column called 'ValueTaken'")]
    [InlineData("[ExcelColumn(Formula = \"1\")] [ExcelColumn(Name = \"B\", Formula = \"{Value}\")]", "Value", "several columns of one property each need their own Path")]
    public void Wrong_paths_are_compiler_errors(string attributes, string column, string problem)
    {
        var result = GeneratorTestHarness.Run(Create(attributes));

        Assert.Equal($"Column '{column}' on type 'Row' cannot be used: {problem}", result.ErrorDiagnostic("EXCELGEN024").GetMessage());
    }

    [Theory]
    [InlineData("EXCELGEN003", "Path = \"Next\"", "Property 'Value.Next' on 'Row' has unsupported type 'Demo.Data?'")]
    [InlineData("EXCELGEN009", "Path = \"Name\", Width = 0", "Property 'Value.Name' on type 'Row' has width '0'. Explicit width must be greater than 0.")]
    [InlineData("EXCELGEN020", "Path = \"Name\", Total = ExcelTotal.Sum", "Property 'Value.Name' on type 'Row' cannot have total 'Sum': it only works on numbers and TimeSpan")]
    [InlineData("EXCELGEN021", "Path = \"Name\", IsLink = true", "Property 'Value.Name' on type 'Row' sets IsLink, which only works on Uri properties")]
    [InlineData("EXCELGEN023", "Path = \"Name\", Formula = \"{ValueName}\"", "Property 'Value.Name' on type 'Row' has a formula that cannot be used: it uses its own column")]
    public void Other_messages_mention_the_path(string id, string settings, string message)
    {
        var result = GeneratorTestHarness.Run(Create($"[ExcelColumn({settings})] [ExcelColumn(Path = \"Next.Name\")]"));

        Assert.Equal(message, Assert.Single(result.RunResult.Diagnostics, diagnostic => diagnostic.Id == id).GetMessage());
    }

    [Fact]
    public void Headers_must_still_differ()
    {
        var result = GeneratorTestHarness.Run(Create("[ExcelColumn(Path = \"Name\", Name = \"valuetaken\")]"));

        Assert.Contains("'valuetaken'", result.ErrorDiagnostic("EXCELGEN004").GetMessage(), StringComparison.OrdinalIgnoreCase);
    }

    private static string Create(string attributes) => $$"""
        using System.Collections.Generic;
        using ExcelGen;
        namespace Demo;
        public class Data
        {
            public string Name { get; set; } = "";
            public int Taken { get; set; }
            public Data? Next { get; set; }
            public List<int> Items { get; } = new List<int>();
            public int Field = 1;
            internal int Hidden { get; set; }
            public static int Static { get; set; }
            public int WriteOnly { set { } }
        }
        [ExcelClass] public class Row
        {
            [ExcelColumn] public int ValueTaken { get; set; }
            {{attributes}} public Data? Value { get; set; }
        }
        """;
}
