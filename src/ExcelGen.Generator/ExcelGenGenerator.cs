using System.Linq;
using Microsoft.CodeAnalysis;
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
        node is ClassDeclarationSyntax { AttributeLists.Count: > 0 };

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
        var types = symbols.OfType<INamedTypeSymbol>().ToArray();
        if (types.Length == 0)
            return;

        foreach (var type in types)
        {
            ExcelGenValidator.Validate(type, context);
            context.AddSource(
                $"{ExcelTypeMetadata.GetHintName(type)}_ExcelMapper.g.cs",
                ExcelMapperEmitter.Emit(type));
        }

        context.AddSource("ExcelGen_Dispatcher.g.cs", ExcelDispatcherEmitter.Emit(types));
    }
}
