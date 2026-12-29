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
    public static IEnumerable<(ExcelColumnSource Column, string Problem)> GetProblems(INamedTypeSymbol type)
    {
        var columns = ExcelColumnOrdering.GetColumns(type);
        var formulas = new Dictionary<string, ExcelFormula>(StringComparer.Ordinal);
        foreach (var source in columns.Select(static column => column.Source))
        {
            if (ExcelFormula.GetText(source) is not { } text)
                continue;

            if (GetValueProblem(source) is { } valueProblem)
                yield return (source, valueProblem);
            else if (!ExcelFormulaParser.TryParse(text, out var formula, out var problem))
                yield return (source, problem);
            else if (formula.Names.FirstOrDefault(name => !columns.Any(column => string.Equals(column.Source.Name, name, StringComparison.Ordinal))) is { } unknown)
                yield return (source, $"'{unknown}' is not a property with [ExcelColumn]");
            else
                formulas.Add(source.Name, formula);
        }

        foreach (var source in columns.Select(static column => column.Source).Where(source => formulas.ContainsKey(source.Name)))
        {
            if (FindCircle(source.Name, formulas, columns) is { } circle)
                yield return (source, circle);
        }
    }

    // The result of a formula is shown as it is, so it cannot become a link, checkbox or another text.
    private static string? GetValueProblem(ExcelColumnSource source)
    {
        if (ExcelTypeMetadata.IsUri(source.Type) &&
            ExcelTypeMetadata.GetBooleanArgument(ExcelTypeMetadata.GetColumnArgument(source, "IsLink")) != false)
        {
            return "links cannot have a formula; use IsLink = false or a string";
        }

        return ExcelBooleanModel.Create(source) is { } boolean &&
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
