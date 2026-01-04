using System;

namespace ExcelGen.Abstractions;

/// <summary>
/// Specifies Excel formatting and behavior for a class property.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ExcelColumnAttribute : Attribute
{
    /// <summary>
    /// The header name of the column. If null, the property name is used.
    /// </summary>
    public string? ColumnName { get; set; }

    /// <summary>
    /// Excel number format (e.g. "yyyy-MM-dd", "#,##0.00").
    /// </summary>
    public string? Format { get; set; }

    /// <summary>
    /// Whether the column is hidden in the generated worksheet.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Column width in Excel units (approx. number of characters).
    /// Overrides autosizing if set.
    /// </summary>
    public double Width { get; set; }

    /// <summary>
    /// Column order (lower = earlier). Use -1 to mean "unspecified".
    /// </summary>
    public int Order { get; set; } = -1;
    
    /// <summary>
    /// Horizontal alignment of the cell contents.
    /// </summary>
    public ExcelHorizontalAlignment HorizontalAlignment { get; set; }
        = ExcelHorizontalAlignment.General;

    /// <summary>
    /// Vertical alignment of the cell contents.
    /// </summary>
    public ExcelVerticalAlignment VerticalAlignment { get; set; }
        = ExcelVerticalAlignment.Bottom;

    /// <summary>
    /// Overrides class-level wrap text behavior for this column.
    /// </summary>
    public WrapText? WrapText { get; set; }
}