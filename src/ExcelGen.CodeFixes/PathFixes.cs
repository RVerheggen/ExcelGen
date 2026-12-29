using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Corrects misspelled names in paths.
/// </summary>
internal static class PathFixes
{
    public static IEnumerable<ExcelQuickFix> Create(IReadOnlyList<ExcelColumnSource> columns, CancellationToken cancellationToken)
    {
        foreach (var column in columns)
        {
            if (column is { Path: { } path, Problem: not null } &&
                column.Attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) is AttributeSyntax attribute &&
                AttributeEdits.GetArgument(attribute, "Path") is { } argument &&
                AttributeEdits.GetText(argument) != null &&
                Correct(column.Property, path) is { } corrected &&
                AttributeEdits.ReplaceText(argument, corrected) is { } edit)
            {
                yield return new ExcelQuickFix($"Change the path to '{corrected}'", edit);
            }
        }
    }

    // The path starts inside the property, but it is easy to write the name of the property too.
    private static string? Correct(IPropertySymbol property, string path)
    {
        var names = path.Split('.');
        return CorrectNames(property.Type, names) ??
               (names.Length > 1 && string.Equals(names[0].Trim(), property.Name, StringComparison.OrdinalIgnoreCase)
                   ? CorrectNames(property.Type, names.Skip(1))
                   : null);
    }

    private static string? CorrectNames(ITypeSymbol type, IEnumerable<string> names)
    {
        var corrected = new List<string>();
        foreach (var text in names)
        {
            if (ExcelColumnSource.GetObjectType(type) is not INamedTypeSymbol current)
                return null;

            var properties = GetProperties(current);
            var name = text.Trim().TrimEnd('?');
            var closest = properties.Exists(property => string.Equals(property.Name, name, StringComparison.Ordinal))
                ? name
                : ClosestName.Find(name, properties.ConvertAll(static property => property.Name));
            if (closest == null)
                return null;

            corrected.Add(closest);
            type = properties.Find(property => string.Equals(property.Name, closest, StringComparison.Ordinal))!.Type;
        }

        return string.Join(".", corrected);
    }

    private static List<IPropertySymbol> GetProperties(INamedTypeSymbol type) =>
        ExcelTypeMetadata.GetVisibleProperties(type)
            .Concat(type.TypeKind == TypeKind.Interface ? type.AllInterfaces.SelectMany(static parent => parent.GetMembers().OfType<IPropertySymbol>()) : [])
            .Where(ExcelTypeMetadata.IsMappableProperty)
            .ToList();
}
