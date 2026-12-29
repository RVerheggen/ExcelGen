using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using ExcelGen.Generator;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ExcelGen.CodeFixes;

/// <summary>
/// Changes or removes a single setting that cannot work.
/// </summary>
internal static class SettingFixes
{
    private static readonly string[] Formats = ["Format", "DateFormat", "DateTimeFormat", "DecimalFormat"];
    private static readonly string[] Colors = ["HeaderBackgroundColor", "HeaderTextColor", "BackgroundColor", "TextColor"];

    /// <summary>Starts of names that depend on the settings of the computer, such as WindowText.</summary>
    private static readonly string[] SystemColors =
    [
        "Active", "App", "Button", "Control", "Desktop", "Gradient", "GrayText", "Highlight", "HotTrack", "Inactive", "Info", "Menu", "ScrollBar", "Window"
    ];

    public static IEnumerable<ExcelQuickFix> Create(string id, IReadOnlyList<AttributeSyntax> attributes, CancellationToken cancellationToken) =>
        attributes.SelectMany(attribute =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return id switch
            {
                "EXCELGEN002" => CorrectColors(attribute),
                "EXCELGEN007" => Remove(attribute, "Format"),
                "EXCELGEN009" => Remove(attribute, "Width"),
                "EXCELGEN010" => Remove(attribute, "FontSize"),
                "EXCELGEN011" => Remove(attribute, "Name"),
                "EXCELGEN012" => Formats.Where(name => IsEmpty(attribute, name)).SelectMany(name => Remove(attribute, name)),
                "EXCELGEN020" => Remove(attribute, "Total"),
                "EXCELGEN021" => Remove(attribute, "IsLink"),
                "EXCELGEN022" => UseDateTimeFormat(attribute),
                _ => []
            };
        });

    private static IEnumerable<ExcelQuickFix> Remove(AttributeSyntax attribute, string name)
    {
        if (AttributeEdits.GetArgument(attribute, name) is { } argument && AttributeEdits.Remove(argument) is { } edit)
            yield return new ExcelQuickFix($"Remove {name}", edit);
    }

    private static bool IsEmpty(AttributeSyntax attribute, string name) =>
        AttributeEdits.GetArgument(attribute, name) is { } argument &&
        AttributeEdits.GetText(argument) is { } text && string.IsNullOrWhiteSpace(text);

    private static IEnumerable<ExcelQuickFix> UseDateTimeFormat(AttributeSyntax attribute)
    {
        if (AttributeEdits.GetArgument(attribute, "DateFormat") is { NameEquals: { } name } &&
            AttributeEdits.GetArgument(attribute, "DateTimeFormat") == null)
        {
            yield return new ExcelQuickFix(
                "Use DateTimeFormat, for dates with a time",
                new SourceEdit(attribute.SyntaxTree, name.Name.Span, "DateTimeFormat"));
        }
    }

    private static IEnumerable<ExcelQuickFix> CorrectColors(AttributeSyntax attribute)
    {
        foreach (var name in Colors)
        {
            if (AttributeEdits.GetArgument(attribute, name) is { } argument &&
                AttributeEdits.GetText(argument) is { } color &&
                CorrectColor(color) is { } corrected &&
                AttributeEdits.ReplaceText(argument, corrected) is { } edit)
            {
                yield return new ExcelQuickFix($"Change '{color}' to '{corrected}'", edit);
            }
        }
    }

    /// <summary>Understands DDEBF7, #FFF and names such as Red. Returns null when the color is correct or unclear.</summary>
    internal static string? CorrectColor(string color)
    {
        if (ExcelTypeMetadata.ParseColor(color) != null)
            return null;

        var text = color.Trim();
        var digits = text.TrimStart('#');
        if (digits.Length == 3)
            digits = string.Concat(digits.Select(static digit => new string(digit, 2)));
        if (digits.Length == 6 && digits.All(Uri.IsHexDigit))
            return "#" + digits;

        var known = System.Drawing.Color.FromName(text);
        return known.A == byte.MaxValue && !SystemColors.Any(prefix => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            ? string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", known.R, known.G, known.B)
            : null;
    }
}
