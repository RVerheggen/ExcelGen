using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// Finds formulas that Excel cannot read or calculate.
/// </summary>
internal static class ExcelFormulaValidator
{
    public static IEnumerable<(IPropertySymbol Property, string Problem)> GetProblems(INamedTypeSymbol type)
    {
        var columns = ExcelColumnOrdering.GetColumns(type);
        var formulas = new Dictionary<string, ExcelFormula>(StringComparer.Ordinal);
        foreach (var property in columns.Select(static column => column.Property))
        {
            if (ExcelFormula.GetText(property) is not { } text)
                continue;

            if (GetValueProblem(property) is { } valueProblem)
                yield return (property, valueProblem);
            else if (!ExcelFormulaParser.TryParse(text, out var formula, out var problem))
                yield return (property, problem);
            else if (formula.Names.FirstOrDefault(name => !columns.Any(column => string.Equals(column.Property.Name, name, StringComparison.Ordinal))) is { } unknown)
                yield return (property, $"'{unknown}' is not a property with [ExcelColumn]");
            else
                formulas.Add(property.Name, formula);
        }

        foreach (var property in columns.Select(static column => column.Property).Where(property => formulas.ContainsKey(property.Name)))
        {
            if (FindCircle(property.Name, formulas, columns) is { } circle)
                yield return (property, circle);
        }
    }

    // The result of a formula is shown as it is, so it cannot become a link, checkbox or another text.
    private static string? GetValueProblem(IPropertySymbol property)
    {
        if (ExcelTypeMetadata.IsUri(property.Type) &&
            ExcelTypeMetadata.GetBooleanArgument(ExcelTypeMetadata.GetColumnArgument(property, "IsLink")) != false)
        {
            return "links cannot have a formula; use IsLink = false or a string";
        }

        return ExcelBooleanModel.Create(property) is { } boolean &&
               (boolean.Style != ExcelBooleanStyle.TrueFalse || boolean.TrueText != null || boolean.FalseText != null)
            ? "it cannot be combined with BooleanStyle, TrueText or FalseText"
            : null;
    }

    private static string? FindCircle(string start, Dictionary<string, ExcelFormula> formulas, IReadOnlyList<ExcelColumnInfo> columns)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var next = new Queue<string>([start]);
        while (next.Count > 0)
        {
            var name = next.Dequeue();
            if (!formulas.TryGetValue(name, out var formula))
                continue;

            foreach (var used in formula.GetUsedColumns(columns))
            {
                if (string.Equals(used, start, StringComparison.Ordinal))
                {
                    return string.Equals(name, start, StringComparison.Ordinal)
                        ? "it uses its own column"
                        : $"it uses its own column through '{name}'";
                }

                if (seen.Add(used))
                    next.Enqueue(used);
            }
        }

        return null;
    }
}
