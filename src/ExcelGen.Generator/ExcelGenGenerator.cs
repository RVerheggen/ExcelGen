using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.Generator;

[Generator]
public sealed class ExcelGenGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .CreateSyntaxProvider(IsCandidate, GetCandidate)
            .Where(static symbol => symbol is not null);

        context.RegisterSourceOutput(candidates.Collect(), Execute);
    }

    private static bool IsCandidate(SyntaxNode node, System.Threading.CancellationToken cancellationToken) =>
        node is TypeDeclarationSyntax { AttributeLists.Count: > 0 } &&
        (node.IsKind(SyntaxKind.ClassDeclaration) || node.IsKind(SyntaxKind.RecordDeclaration));

    private static INamedTypeSymbol? GetCandidate(
        GeneratorSyntaxContext context,
        System.Threading.CancellationToken cancellationToken)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken) is not INamedTypeSymbol symbol)
            return null;

        return symbol.GetAttributes().Any(ExcelTypeMetadata.IsExcelClassAttribute) ? symbol : null;
    }

    private static void Execute(
        SourceProductionContext context,
        System.Collections.Immutable.ImmutableArray<INamedTypeSymbol?> symbols)
    {
        var types = Enumerable
            .Distinct<INamedTypeSymbol>(symbols.OfType<INamedTypeSymbol>(), SymbolEqualityComparer.Default)
            .ToArray();
        if (types.Length == 0)
            return;

        var duplicateNames = types
            .GroupBy(ExcelTypeMetadata.GetHintName, System.StringComparer.Ordinal)
            .Where(static group => group.Skip(1).Any())
            .Select(static group => group.Key)
            .ToHashSet(System.StringComparer.Ordinal);
        var validTypes = new System.Collections.Generic.List<INamedTypeSymbol>();

        foreach (var type in types)
        {
            var isValid = ExcelGenValidator.Validate(
                type,
                context,
                !duplicateNames.Contains(ExcelTypeMetadata.GetHintName(type)));
            if (!isValid)
                continue;

            context.AddSource(
                $"{ExcelTypeMetadata.GetHintName(type)}_ExcelMapper.g.cs",
                ExcelMapperEmitter.Emit(type));
            validTypes.Add(type);
        }

        if (validTypes.Count > 0)
            context.AddSource("ExcelGen_Dispatcher.g.cs", ExcelDispatcherEmitter.Emit(validTypes.ToArray()));
    }
}
