using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Turns the properties of a class into columns.
/// </summary>
internal static class ColumnFixes
{
    private const string AttributeName = "ExcelColumn";

    public static IEnumerable<ExcelQuickFix> AddColumns(INamedTypeSymbol type, Compilation compilation, CancellationToken cancellationToken)
    {
        var edits = type.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(static property => ExcelTypeMetadata.IsMappableProperty(property) && ExcelTypeMetadata.IsSupportedType(property.Type))
            .Select(property => AddColumn(property, compilation, cancellationToken))
            .OfType<SourceEdit>()
            .ToArray();
        if (edits.Length > 0)
            yield return new ExcelQuickFix("Add [ExcelColumn] to all public properties", edits);
    }

    private static SourceEdit? AddColumn(IPropertySymbol property, Compilation compilation, CancellationToken cancellationToken)
    {
        var node = property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken);
        if (node is not (PropertyDeclarationSyntax or ParameterSyntax))
            return null;

        var name = GetAttributeName(compilation.GetSemanticModel(node.SyntaxTree), node.SpanStart);
        var text = node is ParameterSyntax
            ? $"[property: {name}] "
            : $"[{name}]{GetSeparator(node.SyntaxTree.GetText(cancellationToken), node.SpanStart)}";
        return new SourceEdit(node.SyntaxTree, new TextSpan(node.SpanStart, 0), text);
    }

    // A part of the class in another file may not have the using.
    private static string GetAttributeName(SemanticModel model, int position) =>
        model.LookupNamespacesAndTypes(position, name: AttributeName + "Attribute")
            .Any(static symbol => string.Equals(symbol.ToDisplayString(), GeneratorNames.ExcelColumnAttribute, StringComparison.Ordinal))
            ? AttributeName
            : "global::ExcelGen." + AttributeName;

    /// <summary>Returns a line break and the same indentation, or a space when other code is on the same line.</summary>
    private static string GetSeparator(SourceText text, int position)
    {
        var line = text.Lines.GetLineFromPosition(position);
        var indentation = text.ToString(TextSpan.FromBounds(line.Start, position));
        var lineBreak = text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));
        return string.IsNullOrWhiteSpace(indentation) && lineBreak.Length > 0 ? lineBreak + indentation : " ";
    }
}
