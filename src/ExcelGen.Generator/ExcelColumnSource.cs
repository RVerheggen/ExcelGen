using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// Where a column gets its value: a property, or with a path such as Address.City, a value of the object in it.
/// </summary>
internal sealed class ExcelColumnSource
{
    private ExcelColumnSource(IPropertySymbol property, AttributeData attribute)
    {
        Property = property;
        Attribute = attribute;
        Path = ExcelTypeMetadata.GetNamedArgument(attribute, "Path");
        (Steps, Problem) = Path == null ? ([], null) : FindSteps(property.Type, Path);
    }

    /// <summary>The property of the exported class, which has the attribute.</summary>
    public IPropertySymbol Property { get; }

    public AttributeData Attribute { get; }

    public string? Path { get; }

    /// <summary>The properties that the path goes through. The last one has the value.</summary>
    public IReadOnlyList<IPropertySymbol> Steps { get; }

    /// <summary>Why the path cannot be used, or null when it can.</summary>
    public string? Problem { get; }

    /// <summary>The name in formulas and column choices, and the default header.</summary>
    public string Name => Property.Name + string.Concat(Steps.Select(static step => step.Name));

    /// <summary>The name in messages.</summary>
    public string DisplayName => Path == null ? Property.Name : $"{Property.Name}.{Path}";

    /// <summary>The type of the value.</summary>
    public ITypeSymbol Type => Steps.Count == 0 ? Property.Type : Steps[Steps.Count - 1].Type;

    public static IEnumerable<ExcelColumnSource> CreateAll(IPropertySymbol property) =>
        ExcelTypeMetadata.GetColumnAttributes(property).Select(attribute => new ExcelColumnSource(property, attribute));

    /// <summary>Returns the columns of a class, except those with a problem.</summary>
    public static ExcelColumnSource[] GetAll(INamedTypeSymbol type) =>
        ExcelTypeMetadata.GetMappableProperties(type)
            .SelectMany(CreateAll)
            .Where(static column => column.Problem == null)
            .ToArray();

    /// <summary>Returns the type that has the properties of a value, so that of the value itself when it can be null.</summary>
    public static ITypeSymbol GetObjectType(ITypeSymbol type) =>
        ExcelTypeMetadata.TryGetNullableUnderlyingType(type, out var underlyingType) ? underlyingType! : type;

    private static (IReadOnlyList<IPropertySymbol> Steps, string? Problem) FindSteps(ITypeSymbol type, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return ([], "the path is empty");

        var steps = new List<IPropertySymbol>();
        foreach (var name in path.Split('.'))
        {
            var current = GetObjectType(type);
            var typeName = current.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            if (FindProperty(current, name) is not { } property)
                return ([], $"'{typeName}' has no property '{name}'");
            if (!ExcelTypeMetadata.IsMappableProperty(property))
                return ([], $"'{name}' of '{typeName}' is not a public property that can be read");

            steps.Add(property);
            type = property.Type;
        }

        return (steps, null);
    }

    private static IPropertySymbol? FindProperty(ITypeSymbol type, string name)
    {
        IPropertySymbol? hidden = null;
        for (var current = type; current != null; current = current.BaseType)
        {
            // Others cannot see a private member, so they get the property that it hides.
            foreach (var member in current.GetMembers(name))
            {
                if (member.DeclaredAccessibility == Accessibility.Public)
                    return member as IPropertySymbol;
                hidden ??= member as IPropertySymbol;
            }
        }

        // Interfaces do not have a base type. A name that several of them use is not clear.
        var inherited = type.TypeKind == TypeKind.Interface
            ? type.AllInterfaces.SelectMany(parent => parent.GetMembers(name)).ToArray()
            : [];
        return inherited.Length == 1 ? inherited[0] as IPropertySymbol : hidden;
    }
}
