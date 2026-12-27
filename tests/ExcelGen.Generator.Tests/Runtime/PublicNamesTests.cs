using System.ComponentModel;
using System.Reflection;
using ExcelGen.Runtime;

namespace ExcelGen.Generator.Tests;

public class PublicNamesTests
{
    [Fact]
    public void Users_only_see_the_types_they_need()
    {
        var types = typeof(ExcelWorkbook).Assembly.GetExportedTypes()
            .Where(static type => type.GetCustomAttribute<EditorBrowsableAttribute>()?.State != EditorBrowsableState.Never);

        Assert.All(types, static type => Assert.Equal("ExcelGen", type.Namespace));
        Assert.Equal(
            [
                "ExcelBooleanStyle",
                "ExcelClassAttribute",
                "ExcelColors",
                "ExcelColumnAttribute",
                "ExcelHorizontalAlignment",
                "ExcelStyleWhenAttribute",
                "ExcelTotal",
                "ExcelVerticalAlignment",
                "ExcelWorkbook",
                "ExcelWrapText"
            ],
            types.Select(static type => type.Name).Order(StringComparer.Ordinal));
        Assert.Equal("ExcelGen.Runtime", typeof(ExcelGenRuntime).Namespace);
    }

    [Fact]
    public void One_using_is_enough_and_types_of_the_user_can_have_similar_names()
    {
        var result = GeneratorTestHarness.Run("""
            using ExcelGen;
            namespace Demo;
            public enum WrapText { Yes }
            public enum BooleanStyle { Bold }
            [ExcelClass(WrapText = ExcelWrapText.Wrap, HeaderBackgroundColor = ExcelColors.Yellow)] public class Row
            {
                [ExcelColumn(Name = "Wrap")] public WrapText WrapText { get; set; }
                [ExcelColumn(BooleanStyle = ExcelBooleanStyle.Checkbox)] public bool Paid { get; set; }
            }
            public static class Program
            {
                public static void Run(System.IO.Stream stream)
                {
                    var workbook = new ExcelWorkbook();
                    workbook.AddSheet("Rows", new[] { new Row() });
                    workbook.SaveTo(stream);
                    new[] { new Row() }.ToExcel().SaveAs("rows.xlsx");
                }
            }
            """);

        result.HasNoGeneratorDiagnostics();
        result.Compiles();
    }
}
