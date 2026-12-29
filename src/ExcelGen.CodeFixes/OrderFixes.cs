using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Renumbers columns, so they have no duplicate, missing or impossible orders and keep their sequence.
/// </summary>
internal static class OrderFixes
{
    public static IEnumerable<ExcelQuickFix> Create(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var edits = new List<SourceEdit>();
        foreach (var (property, order) in GetNewOrders(ExcelTypeMetadata.GetMappableProperties(type)))
        {
            if (ExcelTypeMetadata.GetColumnOrder(property) == order)
                continue;

            // Other classes can use an inherited property too, and a constant can be used elsewhere.
            if (!SymbolEqualityComparer.Default.Equals(property.ContainingType, type) ||
                AttributeEdits.GetColumn(property, cancellationToken) is not { } attribute ||
                AttributeEdits.GetArgument(attribute, "Order") is not { } argument ||
                !IsNumber(argument.Expression) ||
                !SymbolEqualityComparer.Default.Equals(property, FindOwner(property)))
            {
                yield break;
            }

            edits.Add(new SourceEdit(argument.SyntaxTree, argument.Expression.Span, order.ToString(CultureInfo.InvariantCulture)));
        }

        if (edits.Count > 0)
            yield return new ExcelQuickFix("Renumber the columns", edits);
    }

    /// <summary>Follows the rules of the generator: columns without an order fill the first free places.</summary>
    private static IEnumerable<(IPropertySymbol Property, int Order)> GetNewOrders(IReadOnlyList<IPropertySymbol> properties)
    {
        var numbered = new Queue<IPropertySymbol>(properties
            .Where(static property => ExcelTypeMetadata.GetColumnOrder(property) != null)
            .OrderBy(static property => ExcelTypeMetadata.GetColumnOrder(property)));
        var others = properties.Count - numbered.Count;
        for (var order = 1; numbered.Count > 0; order++)
        {
            if (others > 0 && ExcelTypeMetadata.GetColumnOrder(numbered.Peek()) > order)
                others--;
            else
                yield return (numbered.Dequeue(), order);
        }
    }

    // An override can get its order from the property that it overrides.
    private static IPropertySymbol? FindOwner(IPropertySymbol property)
    {
        var current = property;
        while (current != null && !current.GetAttributes().Any(ExcelTypeMetadata.IsExcelColumnAttribute))
            current = current.OverriddenProperty;
        return current;
    }

    private static bool IsNumber(ExpressionSyntax expression) =>
        (expression is PrefixUnaryExpressionSyntax negative ? negative.Operand : expression).IsKind(SyntaxKind.NumericLiteralExpression);
}
