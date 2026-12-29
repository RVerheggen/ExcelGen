using System.Reflection;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

public class HelpLinkTests
{
    private const string HelpPage = "https://github.com/RVerheggen/ExcelGen/blob/master/docs/Diagnostics.md#";

    [Fact]
    public void Every_diagnostic_links_to_its_explanation()
    {
        var documentation = File.ReadAllText(Path.Combine(FindRepository(), "docs", "Diagnostics.md"));
        var descriptors = Assembly.Load("ExcelGen.Generator")
            .GetType("ExcelGen.Generator.Diagnostics.ExcelGenDiagnostics", throwOnError: true)!
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => field.GetValue(null))
            .OfType<DiagnosticDescriptor>()
            .ToList();

        Assert.NotEmpty(descriptors);
        Assert.All(descriptors, descriptor =>
        {
            var anchor = descriptor.Id.ToLowerInvariant();
            Assert.Equal(HelpPage + anchor, descriptor.HelpLinkUri);
            Assert.Contains($"<a id=\"{anchor}\"></a>{descriptor.Id} |", documentation, StringComparison.Ordinal);
        });
    }

    private static string FindRepository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ExcelGen.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("ExcelGen.slnx was not found.");
    }
}
