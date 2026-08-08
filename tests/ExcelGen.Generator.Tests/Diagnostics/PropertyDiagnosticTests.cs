namespace ExcelGen.Generator.Tests;

public class PropertyDiagnosticTests
{
    [Theory]
    [InlineData("[ExcelColumn] public static string Name { get; set; } = \"\";")]
    [InlineData("[ExcelColumn] public string this[int index] => index.ToString();")]
    [InlineData("[ExcelColumn] private string Name { get; set; } = \"\";")]
    [InlineData("[ExcelColumn] public string Name { private get; set; } = \"\";")]
    public void Reports_invalid_annotated_property_shapes(string property)
    {
        var result = GeneratorTestHarness.Run($$"""
            using ExcelGen.Abstractions;
            [ExcelClass] public class Person
            {
                {{property}}
            }
            """);

        result.ErrorDiagnostic("EXCELGEN013");
        result.DoesNotEmitSource("Person_ExcelMapper.g.cs");
        result.DoesNotEmitSource("ExcelGen_Dispatcher.g.cs");
        Assert.Null(result.RunResult.Results.Single().Exception);
        result.Compiles();
    }
}
