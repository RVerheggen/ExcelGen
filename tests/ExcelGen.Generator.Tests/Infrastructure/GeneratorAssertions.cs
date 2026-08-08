using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator.Tests;

internal static class GeneratorAssertions
{
    public static Diagnostic SingleDiagnostic(this GeneratorTestContext context, string id)
    {
        var diagnostics = context.GeneratorDiagnostics
            .Where(diagnostic => diagnostic.Id == id)
            .ToArray();

        Assert.True(
            diagnostics.Length == 1,
            $"Expected exactly one {id} diagnostic. Generator diagnostics: " +
            $"{string.Join(", ", context.GeneratorDiagnostics.Select(diagnostic => diagnostic.Id))}. " +
            $"Driver diagnostics: {string.Join(", ", context.DriverDiagnostics.Select(diagnostic => diagnostic.Id))}. " +
            $"Generator exception: {context.RunResult.Results.Single().Exception?.Message ?? "none"}");

        return diagnostics[0];
    }

    public static Diagnostic ErrorDiagnostic(this GeneratorTestContext context, string id)
    {
        var diagnostic = context.SingleDiagnostic(id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.True(diagnostic.Location.IsInSource);
        return diagnostic;
    }

    public static void HasNoGeneratorDiagnostics(this GeneratorTestContext context) =>
        Assert.Empty(context.GeneratorDiagnostics);

    public static void Compiles(this GeneratorTestContext context) =>
        Assert.True(
            context.CompilationErrors.IsEmpty,
            $"Generated compilation errors:{Environment.NewLine}{string.Join(Environment.NewLine, context.CompilationErrors)}");

    public static void EmitsSource(this GeneratorTestContext context, string hintName) =>
        Assert.Contains(
            context.RunResult.Results.Single().GeneratedSources,
            source => source.HintName == hintName);

    public static void DoesNotEmitSource(this GeneratorTestContext context, string hintName) =>
        Assert.DoesNotContain(
            context.RunResult.Results.Single().GeneratedSources,
            source => source.HintName == hintName);
}
