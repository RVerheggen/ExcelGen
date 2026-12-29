using System;
using System.Collections.Generic;

namespace ExcelGen.Generator;

/// <summary>
/// The arguments of common functions. Excel refuses to open files where these are wrong. Other functions are not
/// checked.
/// </summary>
internal static class ExcelFunctions
{
    private static readonly Dictionary<string, (int Minimum, int Maximum)> ArgumentCounts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ABS"] = (1, 1),
        ["AND"] = (1, 255),
        ["AVERAGE"] = (1, 255),
        ["AVERAGEIF"] = (2, 3),
        ["CEILING"] = (2, 2),
        ["COLUMN"] = (0, 1),
        ["COUNTBLANK"] = (1, 1),
        ["COUNTIF"] = (2, 2),
        ["DATE"] = (3, 3),
        ["DATEDIF"] = (3, 3),
        ["DAY"] = (1, 1),
        ["EDATE"] = (2, 2),
        ["FLOOR"] = (2, 2),
        ["HOUR"] = (1, 1),
        ["IF"] = (2, 3),
        ["IFERROR"] = (2, 2),
        ["INT"] = (1, 1),
        ["ISBLANK"] = (1, 1),
        ["LEFT"] = (1, 2),
        ["LEN"] = (1, 1),
        ["LOWER"] = (1, 1),
        ["MAX"] = (1, 255),
        ["MID"] = (3, 3),
        ["MIN"] = (1, 255),
        ["MINUTE"] = (1, 1),
        ["MOD"] = (2, 2),
        ["MONTH"] = (1, 1),
        ["N"] = (1, 1),
        ["NOT"] = (1, 1),
        ["NOW"] = (0, 0),
        ["OFFSET"] = (3, 5),
        ["OR"] = (1, 255),
        ["PI"] = (0, 0),
        ["POWER"] = (2, 2),
        ["RANK"] = (2, 3),
        ["RIGHT"] = (1, 2),
        ["ROUND"] = (2, 2),
        ["ROUNDDOWN"] = (2, 2),
        ["ROUNDUP"] = (2, 2),
        ["ROW"] = (0, 1),
        ["SQRT"] = (1, 1),
        ["SUBSTITUTE"] = (3, 4),
        ["SUBTOTAL"] = (2, 255),
        ["SUM"] = (1, 255),
        ["SUMIF"] = (2, 3),
        ["T"] = (1, 1),
        ["TEXT"] = (2, 2),
        ["TIME"] = (3, 3),
        ["TODAY"] = (0, 0),
        ["TRIM"] = (1, 1),
        ["TRUNC"] = (1, 2),
        ["UPPER"] = (1, 1),
        ["VALUE"] = (1, 1),
        ["VLOOKUP"] = (3, 4),
        ["WEEKDAY"] = (1, 2),
        ["YEAR"] = (1, 1)
    };

    /// <summary>The positions of arguments that must be cells, because these functions do not accept results.</summary>
    private static readonly Dictionary<string, int[]> ReferenceArguments = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AVERAGEIF"] = [0, 2],
        ["COLUMN"] = [0],
        ["COUNTBLANK"] = [0],
        ["COUNTIF"] = [0],
        ["OFFSET"] = [0],
        ["RANK"] = [1],
        ["ROW"] = [0],
        ["SUBTOTAL"] = [1],
        ["SUMIF"] = [0, 2]
    };

    /// <summary>Whether the result of the function can be used as cells.</summary>
    public static bool ReturnsReference(string name) =>
        name.ToUpperInvariant() is "INDEX" or "INDIRECT" or "OFFSET";

    /// <param name="name">The name of the function.</param>
    /// <param name="areReferences">Whether each argument stands for cells.</param>
    public static string? GetArgumentProblem(string name, IReadOnlyList<bool> areReferences)
    {
        if (!ArgumentCounts.TryGetValue(name, out var range))
            return null;

        if (areReferences.Count < range.Minimum || areReferences.Count > range.Maximum)
        {
            var expected = range.Minimum == range.Maximum ? $"{range.Minimum}" : $"{range.Minimum} to {range.Maximum}";
            return $"the number of arguments of {name} must be {expected}, but is {areReferences.Count}";
        }

        if (!ReferenceArguments.TryGetValue(name, out var positions))
            return null;

        var index = Array.FindIndex(positions, position => position < areReferences.Count && !areReferences[position]);
        return index < 0 ? null : $"argument {positions[index] + 1} of {name} must be a cell or range";
    }
}
