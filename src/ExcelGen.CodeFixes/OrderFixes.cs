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
        foreach (var (column, order) in GetNewOrders(ExcelColumnSource.GetAll(type)))
        {
            if (ExcelTypeMetadata.GetColumnOrder(column) == order)
                continue;

            // Other classes can use an inherited property or attribute too, and a constant can be used elsewhere.
            if (!SymbolEqualityComparer.Default.Equals(column.Property.ContainingType, type) ||
                !column.Property.GetAttributes().Contains(column.Attribute) ||
                column.Attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) is not AttributeSyntax attribute ||
                AttributeEdits.GetArgument(attribute, "Order") is not { } argument ||
                !IsNumber(argument.Expression))
            {
                yield break;
            }

            edits.Add(new SourceEdit(argument.SyntaxTree, argument.Expression.Span, order.ToString(CultureInfo.InvariantCulture)));
        }

        if (edits.Count > 0)
            yield return new ExcelQuickFix("Renumber the columns", edits);
    }

    /// <summary>Follows the rules of the generator: columns without an order fill the first free places.</summary>
    private static IEnumerable<(ExcelColumnSource Column, int Order)> GetNewOrders(IReadOnlyList<ExcelColumnSource> columns)
    {
        var numbered = new Queue<ExcelColumnSource>(columns
            .Where(static column => ExcelTypeMetadata.GetColumnOrder(column) != null)
            .OrderBy(static column => ExcelTypeMetadata.GetColumnOrder(column)));
        var others = columns.Count - numbered.Count;
        for (var order = 1; numbered.Count > 0; order++)
        {
            if (others > 0 && ExcelTypeMetadata.GetColumnOrder(numbered.Peek()) > order)
                others--;
            else
                yield return (numbered.Dequeue(), order);
        }
    }

    private static bool IsNumber(ExpressionSyntax expression) =>
        (expression is PrefixUnaryExpressionSyntax negative ? negative.Operand : expression).IsKind(SyntaxKind.NumericLiteralExpression);
}
