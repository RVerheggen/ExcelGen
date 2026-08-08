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
    /// Reserved for future column visibility support.
    /// The current generator does not apply this value.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Column width in Excel units (approx. number of characters).
    /// Overrides autosizing if set.
    /// </summary>
    public double Width { get; set; }

    /// <summary>
    /// One-based explicit column position. Leave this property unset for implicit ordering.
    /// Do not explicitly assign the default value of -1; explicit negative values are invalid.
    /// </summary>
    public int Order { get; set; } = -1;
    
    /// <summary>
    /// Reserved for future horizontal alignment support.
    /// The current generator does not apply this value.
    /// </summary>
    public ExcelHorizontalAlignment HorizontalAlignment { get; set; }
        = ExcelHorizontalAlignment.General;

    /// <summary>
    /// Reserved for future vertical alignment support.
    /// The current generator does not apply this value.
    /// </summary>
    public ExcelVerticalAlignment VerticalAlignment { get; set; }
        = ExcelVerticalAlignment.Bottom;

    /// <summary>
    /// Reserved for future column-level wrap text support.
    /// The current generator does not apply this value.
    /// </summary>
    public WrapText? WrapText { get; set; }
}
