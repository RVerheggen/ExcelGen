using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Makes a class or property public, unless the compiler would refuse that.
/// </summary>
internal static class VisibilityFixes
{
    public static IEnumerable<ExcelQuickFix> Create(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        if (type is not { IsStatic: false, Arity: 0, ContainingType: null, DeclaredAccessibility: Accessibility.Internal } ||
            type.BaseType is { } baseType && !IsPublic(baseType, type) ||
            type.GetMembers().Any(member => IsVisible(member) && !GetTypes(member).All(used => IsPublic(used, type))))
        {
            yield break;
        }

        var parts = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .ToArray();
        if (parts.Any(static part => part.Modifiers.Any(static modifier => modifier.ValueText is "file")))
            yield break;

        // Parts without a modifier follow the others.
        var written = parts.Where(static part => part.Modifiers.Any(IsAccessModifier)).DefaultIfEmpty(parts[0]);
        yield return new ExcelQuickFix("Make the class public", written.Select(static part => MakePublic(part.Modifiers, part.Keyword)).ToArray());
    }

    public static IEnumerable<ExcelQuickFix> Create(IPropertySymbol property, CancellationToken cancellationToken)
    {
        if (property is not { IsStatic: false, IsIndexer: false, IsOverride: false, GetMethod: { } getter } ||
            property.ExplicitInterfaceImplementations.Length > 0 ||
            !IsPublic(property.Type) ||
            property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is not PropertyDeclarationSyntax declaration)
        {
            yield break;
        }

        // A modifier on the getter always hides more than the property itself.
        if (getter.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is AccessorDeclarationSyntax { Modifiers.Count: > 0 } accessor &&
            accessor.Modifiers.Any(IsAccessModifier))
        {
            if (property.DeclaredAccessibility == Accessibility.Public && accessor.Modifiers.Count(IsAccessModifier) == accessor.Modifiers.Count)
            {
                var span = TextSpan.FromBounds(accessor.Modifiers[0].SpanStart, accessor.Keyword.SpanStart);
                yield return new ExcelQuickFix("Make the getter public", new SourceEdit(accessor.SyntaxTree, span, string.Empty));
            }

            yield break;
        }

        if (property.DeclaredAccessibility != Accessibility.Public)
            yield return new ExcelQuickFix("Make the property public", MakePublic(declaration.Modifiers, declaration.Type.GetFirstToken()));
    }

    /// <summary>Replaces modifiers such as "protected internal", or adds one in front of the others.</summary>
    private static SourceEdit MakePublic(SyntaxTokenList modifiers, SyntaxToken next)
    {
        var current = modifiers.Where(IsAccessModifier).ToArray();
        if (current.Length > 0)
            return new SourceEdit(next.SyntaxTree!, TextSpan.FromBounds(current[0].SpanStart, current[current.Length - 1].Span.End), "public");

        var first = modifiers.Count > 0 ? modifiers[0] : next;
        return new SourceEdit(next.SyntaxTree!, new TextSpan(first.SpanStart, 0), "public ");
    }

    private static bool IsAccessModifier(SyntaxToken token) =>
        token.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.PrivateKeyword or SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword;

    private static bool IsVisible(ISymbol member) =>
        member.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;

    private static IEnumerable<ITypeSymbol> GetTypes(ISymbol member) => member switch
    {
        IPropertySymbol property => property.Parameters.Select(static parameter => parameter.Type).Append(property.Type),
        IMethodSymbol method => method.Parameters.Select(static parameter => parameter.Type)
            .Concat(method.TypeParameters.SelectMany(static parameter => parameter.ConstraintTypes))
            .Append(method.ReturnType),
        IFieldSymbol field => [field.Type],
        IEventSymbol @event => [@event.Type],
        _ => []
    };

    /// <summary>Whether everyone can use the type. The class that becomes public counts as public already.</summary>
    private static bool IsPublic(ITypeSymbol type, INamedTypeSymbol? self = null) => type switch
    {
        IArrayTypeSymbol array => IsPublic(array.ElementType, self),
        IPointerTypeSymbol pointer => IsPublic(pointer.PointedAtType, self),
        INamedTypeSymbol named => (named.DeclaredAccessibility is Accessibility.Public or Accessibility.NotApplicable ||
                                   SymbolEqualityComparer.Default.Equals(named, self)) &&
                                  (named.ContainingType == null || IsPublic(named.ContainingType, self)) &&
                                  named.TypeArguments.All(argument => IsPublic(argument, self)),
        _ => true
    };
}
