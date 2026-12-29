using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// How generated code reads a value from the object in a property.
/// </summary>
/// <param name="Property">The property of the exported class.</param>
/// <param name="TypeName">The type of that property.</param>
/// <param name="Access">The code after the property, such as <c>?.Address?.City</c>.</param>
/// <param name="CanStop">Whether an object on the way can be null, which gives an empty cell.</param>
internal sealed record ExcelPathModel(string Property, string TypeName, string Access, bool CanStop)
{
    public static ExcelPathModel? Create(ExcelColumnSource column)
    {
        if (column.Steps.Count == 0)
            return null;

        var access = new StringBuilder();
        var canStop = false;
        foreach (var (type, step) in column.Steps.Select((step, index) => (index == 0 ? column.Property.Type : column.Steps[index - 1].Type, step)))
        {
            // Also for types that should not be null, because objects from a database often are when they are not loaded.
            var canBeNull = !type.IsValueType || ExcelTypeMetadata.TryGetNullableUnderlyingType(type, out _);
            canStop |= canBeNull;
            access.Append(canBeNull ? "?." : ".").Append(GeneratorHelpers.EscapeKeyword(step.Name));
        }

        return new ExcelPathModel(
            column.Property.Name,
            column.Property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            access.ToString(),
            canStop);
    }
}
