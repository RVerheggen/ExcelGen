using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Finds and changes the settings in attributes.
/// </summary>
internal static class AttributeEdits
{
    /// <summary>Returns the attributes of ExcelGen on a class or property, except those in other projects.</summary>
    public static IReadOnlyList<AttributeSyntax> GetAttributes(ISymbol symbol, CancellationToken cancellationToken)
    {
        var attributes = symbol.GetAttributes().Where(static attribute =>
            ExcelTypeMetadata.IsExcelClassAttribute(attribute) || ExcelTypeMetadata.IsExcelStyleWhenAttribute(attribute));
        if (symbol is IPropertySymbol property && ExcelTypeMetadata.GetColumnAttribute(property) is { } column)
            attributes = attributes.Append(column);

        return attributes
            .Select(attribute => attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken))
            .OfType<AttributeSyntax>()
            .ToArray();
    }

    public static AttributeSyntax? GetColumn(IPropertySymbol property, CancellationToken cancellationToken) =>
        ExcelTypeMetadata.GetColumnAttribute(property)?.ApplicationSyntaxReference?.GetSyntax(cancellationToken) as AttributeSyntax;

    public static AttributeArgumentSyntax? GetArgument(AttributeSyntax attribute, string name) =>
        attribute.ArgumentList?.Arguments.FirstOrDefault(argument =>
            string.Equals(argument.NameEquals?.Name.Identifier.ValueText, name, StringComparison.Ordinal));

    /// <summary>Returns the text of a setting, or null when it comes from somewhere else, such as a constant.</summary>
    public static string? GetText(AttributeArgumentSyntax argument) =>
        argument.Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? literal.Token.ValueText
            : null;

    /// <summary>Replaces a text and keeps the way it is written, such as with @ or """.</summary>
    public static SourceEdit? ReplaceText(AttributeArgumentSyntax argument, string value)
    {
        var token = ((LiteralExpressionSyntax)argument.Expression).Token;
        var index = token.Text.IndexOf(token.ValueText, StringComparison.Ordinal);
        string text;
        if (token.ValueText.Length > 0 && index >= 0)
            text = token.Text.Remove(index, token.ValueText.Length).Insert(index, value);
        else if (token.Text.StartsWith("\"\"\"", StringComparison.Ordinal))
            return null;
        else if (token.Text[0] == '@')
            text = "@\"" + value.Replace("\"", "\"\"") + "\"";
        else
            text = SymbolDisplay.FormatLiteral(value, quote: true);

        return new SourceEdit(argument.SyntaxTree, token.Span, text);
    }

    /// <summary>Removes a setting, or returns null when that would also remove a comment.</summary>
    public static SourceEdit? Remove(AttributeArgumentSyntax argument)
    {
        var list = (AttributeArgumentListSyntax)argument.Parent!;
        var index = list.Arguments.IndexOf(argument);
        TextSpan span;
        if (list.Arguments.Count == 1)
            span = list.Span;
        else if (index == 0)
            span = TextSpan.FromBounds(argument.SpanStart, list.Arguments[1].SpanStart);
        else
            span = TextSpan.FromBounds(list.Arguments[index - 1].Span.End, argument.Span.End);

        return list.DescendantTrivia().Any(trivia => span.Contains(trivia.Span) &&
            !trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            ? null
            : new SourceEdit(argument.SyntaxTree, span, string.Empty);
    }
}
