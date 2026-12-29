using System.Collections.Immutable;
using ExcelGen.CodeFixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace ExcelGen.Generator.Tests;

/// <summary>
/// Applies quick fixes to messages of the generator, like an editor does.
/// </summary>
internal static class QuickFix
{
    public static async Task<string[]> GetTitlesAsync(string id, params string[] sources)
    {
        using var workspace = new AdhocWorkspace();
        var project = CreateProject(workspace, sources);
        return [.. (await GetActionsAsync(project, id)).Select(static action => action.Title)];
    }

    /// <summary>Applies the first fix, and checks that the message is gone and that the code compiles.</summary>
    public static async Task<string[]> ApplyAsync(string id, params string[] sources)
    {
        using var workspace = new AdhocWorkspace();
        var project = CreateProject(workspace, sources);
        var action = (await GetActionsAsync(project, id))[0];
        var operation = Assert.Single(await action.GetOperationsAsync(TestContext.Current.CancellationToken));
        return await CheckAsync(Assert.IsType<ApplyChangesOperation>(operation).ChangedSolution.GetProject(project.Id)!, id);
    }

    /// <summary>Applies the fix to all messages of this kind at once.</summary>
    public static async Task<string[]> ApplyToAllAsync(string id, params string[] sources)
    {
        using var workspace = new AdhocWorkspace();
        var project = CreateProject(workspace, sources);
        var provider = new ExcelGenCodeFixProvider();
        var context = new FixAllContext(
            project.Documents.First(),
            provider,
            FixAllScope.Project,
            id,
            [id],
            new GeneratorDiagnostics(),
            TestContext.Current.CancellationToken);
        var action = await provider.GetFixAllProvider().GetFixAsync(context);
        var operation = Assert.Single(await action!.GetOperationsAsync(TestContext.Current.CancellationToken));
        return await CheckAsync(Assert.IsType<ApplyChangesOperation>(operation).ChangedSolution.GetProject(project.Id)!, id);
    }

    private static Project CreateProject(AdhocWorkspace workspace, string[] sources)
    {
        var project = workspace.AddProject("Input", LanguageNames.CSharp)
            .WithMetadataReferences(GeneratorTestHarness.References)
            .WithParseOptions(CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        for (var index = 0; index < sources.Length; index++)
            project = project.AddDocument($"Source{index}.cs", sources[index]).Project;
        return project;
    }

    private static async Task<IReadOnlyList<CodeAction>> GetActionsAsync(Project project, string id)
    {
        var provider = new ExcelGenCodeFixProvider();
        var actions = new List<CodeAction>();
        foreach (var diagnostics in (await GetDiagnosticsAsync(project)).Item1.Where(diagnostic => diagnostic.Id == id).GroupBy(static diagnostic => diagnostic.Location))
        {
            var context = new CodeFixContext(
                project.GetDocument(diagnostics.Key.SourceTree)!,
                diagnostics.Key.SourceSpan,
                [.. diagnostics],
                (action, _) => actions.Add(action),
                TestContext.Current.CancellationToken);
            await provider.RegisterCodeFixesAsync(context);
        }

        return actions;
    }

    private static async Task<(ImmutableArray<Diagnostic>, Compilation)> GetDiagnosticsAsync(Project project)
    {
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        var driver = CSharpGeneratorDriver.Create(
            [new ExcelGenGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)project.ParseOptions!);
        driver.RunGeneratorsAndUpdateCompilation(compilation!, out var updated, out var diagnostics, TestContext.Current.CancellationToken);
        return (diagnostics, updated);
    }

    private static async Task<string[]> CheckAsync(Project project, string id)
    {
        var (diagnostics, compilation) = await GetDiagnosticsAsync(project);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == id);
        Assert.Empty(compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var texts = new List<string>();
        foreach (var document in project.Documents)
            texts.Add((await document.GetTextAsync(TestContext.Current.CancellationToken)).ToString());
        return [.. texts];
    }

    private sealed class GeneratorDiagnostics : FixAllContext.DiagnosticProvider
    {
        public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            (await GetDiagnosticsAsync(project)).Item1;

        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var tree = await document.GetSyntaxTreeAsync(cancellationToken);
            return (await GetDiagnosticsAsync(document.Project)).Item1.Where(diagnostic => diagnostic.Location.SourceTree == tree);
        }

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>([]);
    }
}
