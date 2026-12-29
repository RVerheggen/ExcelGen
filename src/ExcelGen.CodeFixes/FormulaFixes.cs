using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Corrects misspelled names and separators in formulas, when the result is a formula that Excel can read.
/// </summary>
internal static class FormulaFixes
{
    public static IEnumerable<ExcelQuickFix> Create(INamedTypeSymbol type, ExcelColumnSource owner, CancellationToken cancellationToken)
    {
        if (owner.Attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) is not AttributeSyntax attribute ||
            AttributeEdits.GetArgument(attribute, "Formula") is not { } argument ||
            AttributeEdits.GetText(argument) is not { } formula)
        {
            yield break;
        }

        var columns = ExcelColumnSource.GetAll(type);
        var corrected = Correct(formula, owner, type, columns);
        if (corrected == null || string.Equals(corrected, formula, StringComparison.Ordinal) || !IsValid(corrected, columns))
            yield break;
        if (AttributeEdits.ReplaceText(argument, corrected) is { } edit)
            yield return new ExcelQuickFix($"Change the formula to '{corrected}'", edit);
    }

    private static bool IsValid(string formula, IReadOnlyCollection<ExcelColumnSource> columns) =>
        ExcelFormulaParser.TryParse(formula, out var parsed, out _) &&
        parsed.Names.All(name => columns.Any(column => string.Equals(column.Name, name, StringComparison.Ordinal)));

    /// <summary>Returns null when the right name is not clear.</summary>
    private static string? Correct(string formula, ExcelColumnSource owner, INamedTypeSymbol type, IReadOnlyCollection<ExcelColumnSource> columns)
    {
        var result = new StringBuilder(formula.Length);
        for (var index = 0; index < formula.Length; index++)
        {
            var end = formula[index] switch
            {
                '"' or '\'' => formula.IndexOf(formula[index], index + 1),
                '{' => formula.IndexOf('}', index + 1),
                _ => index
            };
            if (end < 0)
                return null;

            if (formula[index] == '{')
            {
                if (CorrectBraces(formula.Substring(index + 1, end - index - 1), owner, type, columns) is not { } braces)
                    return null;
                result.Append('{').Append(braces).Append('}');
            }
            else if (formula[index] == ';')
            {
                result.Append(',');
            }
            else
            {
                result.Append(formula, index, end - index + 1);
            }

            index = end;
        }

        return result.ToString();
    }

    private static string? CorrectBraces(string content, ExcelColumnSource owner, INamedTypeSymbol type, IReadOnlyCollection<ExcelColumnSource> columns)
    {
        // Fixed values such as {1,2;3,4} use both separators.
        var name = content.Trim();
        if (name.Length == 0 || !char.IsLetter(name[0]) && name[0] is not ('_' or '@') || name.IndexOfAny([',', ';']) >= 0)
            return content;

        // Correct already, or a property that is not a column.
        var identifier = name.TrimStart('@');
        if (columns.Any(column => string.Equals(column.Name, identifier, StringComparison.Ordinal)) ||
            ExcelTypeMetadata.GetVisibleProperties(type).Exists(property => string.Equals(property.Name, identifier, StringComparison.Ordinal)))
        {
            return content;
        }

        return FindName(name, columns.Where(column => !string.Equals(column.Name, owner.Name, StringComparison.Ordinal)).ToArray());
    }

    private static string? FindName(string name, IReadOnlyCollection<ExcelColumnSource> columns)
    {
        // First the same name with other capitals, the path or the text of the header, then a typing mistake.
        var matches = columns
            .Where(column => IsEqual(column.Name, name) || IsEqual(column.DisplayName, name) || IsEqual(ExcelTypeMetadata.GetColumnName(column), name))
            .Select(static column => column.Name)
            .ToArray();
        return matches.Length switch
        {
            0 => ClosestName.Find(name, columns.Select(static column => column.Name).ToArray()),
            1 => matches[0],
            _ => null
        };
    }

    private static bool IsEqual(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
