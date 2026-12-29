using System;
using System.Collections.Generic;
using System.Linq;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Finds the name that someone probably meant.
/// </summary>
internal static class ClosestName
{
    /// <summary>Returns the only name that looks most like the text, or null when that is not clear.</summary>
    public static string? Find(string text, IReadOnlyCollection<string> names)
    {
        var allowed = Math.Min(2, text.Length / 3);
        var closest = names
            .Distinct(StringComparer.Ordinal)
            .Select(name => (Name: name, Distance: GetDistance(name, text)))
            .Where(match => match.Distance <= allowed)
            .GroupBy(static match => match.Distance, static match => match.Name)
            .OrderBy(static group => group.Key)
            .FirstOrDefault()?
            .ToArray();
        return closest is { Length: 1 } ? closest[0] : null;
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
}
