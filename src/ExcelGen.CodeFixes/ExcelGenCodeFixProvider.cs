using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Offers fixes for messages of the generator that have one clear solution.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ExcelGenCodeFixProvider))]
[Shared]
public sealed class ExcelGenCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        "EXCELGEN001", "EXCELGEN002", "EXCELGEN005", "EXCELGEN006", "EXCELGEN007", "EXCELGEN008", "EXCELGEN009", "EXCELGEN010",
        "EXCELGEN011", "EXCELGEN012", "EXCELGEN013", "EXCELGEN014", "EXCELGEN020", "EXCELGEN021", "EXCELGEN022", "EXCELGEN023", "EXCELGEN024");

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root == null || model == null || !root.FullSpan.Contains(context.Span))
            return;

        // Two messages of one kind at the same place lead to the same fixes, so these are only offered once.
        foreach (var diagnostics in context.Diagnostics.GroupBy(static diagnostic => diagnostic.Id, StringComparer.Ordinal))
        {
            foreach (var fix in GetFixes(diagnostics.ToArray(), root.FindToken(context.Span.Start), model, context.CancellationToken))
            {
                context.RegisterCodeFix(
                    CodeAction.Create(fix.Title, cancellationToken => ApplyAsync(context.Document.Project.Solution, fix, cancellationToken), diagnostics.Key),
                    diagnostics);
            }
        }
    }

    private static IEnumerable<ExcelQuickFix> GetFixes(IReadOnlyList<Diagnostic> diagnostics, SyntaxToken token, SemanticModel model, CancellationToken cancellationToken)
    {
        var id = diagnostics[0].Id;

        // Defaults of the project are reported on the attribute, everything else on the name of a class or property.
        var node = token.Parent?.AncestorsAndSelf().FirstOrDefault(static node =>
            node is AttributeSyntax or BasePropertyDeclarationSyntax or ParameterSyntax or TypeDeclarationSyntax);
        if (node is AttributeSyntax defaults)
            return SettingFixes.Create(id, [defaults], cancellationToken);

        return GetSymbol(node, model, cancellationToken) switch
        {
            INamedTypeSymbol type => id switch
            {
                "EXCELGEN001" => ColumnFixes.AddColumns(type, model.Compilation, cancellationToken),
                "EXCELGEN005" or "EXCELGEN008" => OrderFixes.Create(type, cancellationToken),
                "EXCELGEN014" => VisibilityFixes.Create(type, cancellationToken),
                _ => SettingFixes.Create(id, AttributeEdits.GetAttributes(type, cancellationToken), cancellationToken)
            },
            IPropertySymbol property => id switch
            {
                "EXCELGEN002" => SettingFixes.Create(
                    id,
                    [
                        .. AttributeEdits.GetAttributes(property, cancellationToken),
                        .. AttributeEdits.GetSyntax(ExcelTypeMetadata.GetColumnAttributes(property), cancellationToken)
                    ],
                    cancellationToken),
                "EXCELGEN006" => OrderFixes.Create(property.ContainingType, cancellationToken),
                "EXCELGEN013" => VisibilityFixes.Create(property, cancellationToken),
                _ => GetColumnFixes(id, property, FindColumns(property, diagnostics), cancellationToken)
            },
            _ => []
        };
    }

    private static IEnumerable<ExcelQuickFix> GetColumnFixes(
        string id,
        IPropertySymbol property,
        IReadOnlyList<ExcelColumnSource> columns,
        CancellationToken cancellationToken) => id switch
    {
        "EXCELGEN023" => columns.SelectMany(column => FormulaFixes.Create(property.ContainingType, column, cancellationToken)),
        "EXCELGEN024" => PathFixes.Create(columns, cancellationToken),
        _ => SettingFixes.Create(
            id,
            AttributeEdits.GetSyntax(columns.Select(static column => column.Attribute), cancellationToken),
            cancellationToken)
    };

    /// <summary>Returns the columns that the messages are about, because a property can have several.</summary>
    private static ExcelColumnSource[] FindColumns(IPropertySymbol property, IReadOnlyList<Diagnostic> diagnostics)
    {
        var columns = ExcelColumnSource.CreateAll(property).ToArray();
        return columns.Length == 1
            ? columns
            : columns.Where(column => diagnostics.Any(diagnostic =>
                diagnostic.GetMessage(CultureInfo.InvariantCulture).Contains($"'{column.DisplayName}'"))).ToArray();
    }

    private static ISymbol? GetSymbol(SyntaxNode? node, SemanticModel model, CancellationToken cancellationToken)
    {
        if (node == null)
            return null;

        // The property of a record such as Person(string Name) is written as a parameter.
        var symbol = model.GetDeclaredSymbol(node, cancellationToken);
        return symbol is IParameterSymbol parameter
            ? parameter.ContainingType.GetMembers(parameter.Name).OfType<IPropertySymbol>().FirstOrDefault()
            : symbol;
    }

    private static async Task<Solution> ApplyAsync(Solution solution, ExcelQuickFix fix, CancellationToken cancellationToken)
    {
        var result = solution;
        foreach (var edits in fix.Edits.GroupBy(static edit => edit.Tree))
        {
            if (solution.GetDocument(edits.Key) is not { } document)
                continue;

            var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            result = result.WithDocumentText(
                document.Id,
                text.WithChanges(edits.OrderBy(static edit => edit.Span.Start).Select(static edit => new TextChange(edit.Span, edit.Text))));
        }

        return result;
    }
}
