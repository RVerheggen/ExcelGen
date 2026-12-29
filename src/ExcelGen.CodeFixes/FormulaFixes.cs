using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Corrects misspelled names and separators in formulas, when the result is a formula that Excel can read.
/// </summary>
internal static class FormulaFixes
{
    public static IEnumerable<ExcelQuickFix> Create(IPropertySymbol property, CancellationToken cancellationToken)
    {
        if (AttributeEdits.GetColumn(property, cancellationToken) is not { } attribute ||
            AttributeEdits.GetArgument(attribute, "Formula") is not { } argument ||
            AttributeEdits.GetText(argument) is not { } formula)
        {
            yield break;
        }

        var properties = ExcelTypeMetadata.GetVisibleProperties(property.ContainingType);
        var corrected = Correct(formula, property, properties);
        if (corrected == null || string.Equals(corrected, formula, StringComparison.Ordinal) || !IsValid(corrected, properties))
            yield break;
        if (AttributeEdits.ReplaceText(argument, corrected) is { } edit)
            yield return new ExcelQuickFix($"Change the formula to '{corrected}'", edit);
    }

    private static bool IsValid(string formula, IReadOnlyCollection<IPropertySymbol> properties) =>
        ExcelFormulaParser.TryParse(formula, out var parsed, out _) &&
        parsed.Names.All(name => properties.Any(property => IsNamed(property, name) && IsColumn(property)));

    /// <summary>Returns null when the right name is not clear.</summary>
    private static string? Correct(string formula, IPropertySymbol owner, IReadOnlyCollection<IPropertySymbol> properties)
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
                if (CorrectBraces(formula.Substring(index + 1, end - index - 1), owner, properties) is not { } braces)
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

    private static string? CorrectBraces(string content, IPropertySymbol owner, IReadOnlyCollection<IPropertySymbol> properties)
    {
        // Fixed values such as {1,2;3,4} use both separators.
        var name = content.Trim();
        if (name.Length == 0 || !char.IsLetter(name[0]) && name[0] is not ('_' or '@') || name.IndexOfAny([',', ';']) >= 0)
            return content;
        if (properties.Any(property => IsNamed(property, name.TrimStart('@'))))
            return content;

        return FindName(name, properties
            .Where(property => IsColumn(property) && !SymbolEqualityComparer.Default.Equals(property, owner))
            .ToArray());
    }

    private static string? FindName(string name, IReadOnlyCollection<IPropertySymbol> columns)
    {
        // First the same name with other capitals or the text of the header, then a typing mistake.
        var matches = columns
            .Where(column => IsEqual(column.Name, name) || IsEqual(ExcelTypeMetadata.GetColumnName(column), name))
            .Select(static column => column.Name)
            .ToArray();
        if (matches.Length == 0)
        {
            var allowed = Math.Min(2, name.Length / 3);
            matches = columns
                .Select(column => (column.Name, Distance: GetDistance(column.Name, name)))
                .Where(match => match.Distance <= allowed)
                .GroupBy(static match => match.Distance, static match => match.Name)
                .OrderBy(static group => group.Key)
                .FirstOrDefault()?
                .ToArray() ?? [];
        }

        return matches.Length == 1 ? matches[0] : null;
    }

    /// <summary>Counts the letters to add, remove, replace or swap with the next one.</summary>
    private static int GetDistance(string left, string right)
    {
        var distances = new int[left.Length + 1, right.Length + 1];
        for (var row = 0; row <= left.Length; row++)
        {
            for (var column = 0; column <= right.Length; column++)
            {
                if (row == 0 || column == 0)
                {
                    distances[row, column] = row + column;
                    continue;
                }

                var isSame = AreEqual(left[row - 1], right[column - 1]);
                var distance = Math.Min(distances[row - 1, column], distances[row, column - 1]) + 1;
                distance = Math.Min(distance, distances[row - 1, column - 1] + (isSame ? 0 : 1));
                if (row > 1 && column > 1 && AreEqual(left[row - 1], right[column - 2]) && AreEqual(left[row - 2], right[column - 1]))
                    distance = Math.Min(distance, distances[row - 2, column - 2] + 1);
                distances[row, column] = distance;
            }
        }

        return distances[left.Length, right.Length];
    }

    private static bool AreEqual(char left, char right) => char.ToUpperInvariant(left) == char.ToUpperInvariant(right);

    private static bool IsEqual(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool IsNamed(IPropertySymbol property, string name) => string.Equals(property.Name, name, StringComparison.Ordinal);

    private static bool IsColumn(IPropertySymbol property) =>
        ExcelTypeMetadata.IsColumn(property) && ExcelTypeMetadata.IsMappableProperty(property);
}
