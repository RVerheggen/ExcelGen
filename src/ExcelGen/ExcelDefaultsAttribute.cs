using System;

namespace ExcelGen;

/// <summary>
/// Sets defaults for every <see cref="ExcelClassAttribute"/> in the project. What a class sets itself goes first.
/// </summary>
/// <example><c>[assembly: ExcelDefaults(FontName = "Arial", AutoSizeColumns = true)]</c></example>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ExcelDefaultsAttribute : Attribute
{
    /// <inheritdoc cref="ExcelClassAttribute.AutoSizeColumns" />
    public bool AutoSizeColumns { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.FreezeHeader" />
    public bool FreezeHeader { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.AutoFilter" />
    public bool AutoFilter { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.FontSize" />
    public double FontSize { get; set; } = 11;

    /// <inheritdoc cref="ExcelClassAttribute.FontName" />
    public string FontName { get; set; } = "Calibri";

    /// <inheritdoc cref="ExcelClassAttribute.WrapText" />
    public bool WrapText { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.HeaderBackgroundColor" />
    public string? HeaderBackgroundColor { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.HeaderTextColor" />
    public string? HeaderTextColor { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.DateFormat" />
    public string? DateFormat { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.DateTimeFormat" />
    public string? DateTimeFormat { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.DecimalFormat" />
    public string? DecimalFormat { get; set; }

    /// <inheritdoc cref="ExcelClassAttribute.TotalLabel" />
    public string TotalLabel { get; set; } = "Total";

    /// <inheritdoc cref="ExcelClassAttribute.AllowOrderGaps" />
    public bool AllowOrderGaps { get; set; }
}
