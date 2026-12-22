using System;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace ExcelGen.Generator;

/// <summary>
/// A diagnostic that compares by content. The location refers to a syntax tree, which stays the same object
/// until its file is edited, and keeps <c>#pragma warning disable</c> working.
/// </summary>
internal sealed record DiagnosticInfo(
    DiagnosticDescriptor Descriptor,
    Location? Location,
    EquatableArray<string> Arguments)
{
    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, Location? location, params object?[] arguments) =>
        new(
            descriptor,
            location,
            new EquatableArray<string>(arguments.Select(static argument =>
                Convert.ToString(argument, CultureInfo.InvariantCulture) ?? string.Empty)));

    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(Descriptor, Location, Arguments.Cast<object>().ToArray());
}
