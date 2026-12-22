using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

internal sealed record GeneratorTestContext(
    Compilation OriginalCompilation,
    Compilation UpdatedCompilation,
    GeneratorDriverRunResult RunResult,
    ImmutableArray<Diagnostic> DriverDiagnostics)
{
    public ImmutableArray<Diagnostic> GeneratorDiagnostics => RunResult.Diagnostics;

    public ImmutableArray<Diagnostic> CompilationErrors => UpdatedCompilation
        .GetDiagnostics()
        .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
        .ToImmutableArray();

    public MetadataReference ToReference()
    {
        using var stream = new MemoryStream();
        var result = UpdatedCompilation.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    public string GeneratedSource(string hintName) => RunResult.Results
        .SelectMany(static result => result.GeneratedSources)
        .Single(source => source.HintName == hintName)
        .SourceText
        .ToString();
}
