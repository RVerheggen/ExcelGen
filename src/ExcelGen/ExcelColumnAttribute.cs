using System;

namespace ExcelGen;

/// <summary>
/// Specifies Excel formatting and behavior for a class property. Use it more than once to show several values of an
/// object, each with its own <see cref="Path"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public sealed class ExcelColumnAttribute : Attribute
{
    /// <summary>
    /// The header name of the column. If null, the property name is used.
    /// Explicit values cannot be empty or whitespace.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The value to show of an object in this property, such as "Name" or "Address.City". The cell is empty when one of
    /// the objects is null. The column is called after the property and the path, such as CustomerAddressCity.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// Excel number format (e.g. "yyyy-MM-dd", "#,##0.00"). Goes before the formats of the class and the project; use null
    /// to not follow those either.
    /// Explicit empty or whitespace values produce a generator warning.
    /// </summary>
    public string? Format { get; set; }

    /// <summary>
    /// Whether the generated Excel column is hidden.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    /// Column width in Excel units (approx. number of characters).
    /// Overrides autosizing if set.
    /// Explicit values must be greater than zero.
    /// </summary>
    public double Width { get; set; }

    /// <summary>
    /// One-based explicit column position. Leave this property unset for implicit ordering.
    /// Explicit values must be greater than zero. Do not explicitly assign the default value of -1.
    /// </summary>
    public int Order { get; set; } = -1;
    
    /// <summary>
    /// Horizontal alignment for every cell in the generated Excel column.
    /// </summary>
    public ExcelHorizontalAlignment HorizontalAlignment { get; set; }
        = ExcelHorizontalAlignment.General;

    /// <summary>
    /// Vertical alignment for every cell in the generated Excel column.
    /// </summary>
    public ExcelVerticalAlignment VerticalAlignment { get; set; }
        = ExcelVerticalAlignment.Bottom;

    /// <summary>
    /// Whether long text continues on the next line, for every cell in the column. Leave it out to follow the
    /// setting of the class, or set it to false to never wrap.
    /// </summary>
    public bool WrapText { get; set; }

    /// <summary>
    /// Text color of the cells below the header, as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? TextColor { get; set; }

    /// <summary>
    /// Background color of the cells below the header, as hex string. Can use constants from <see cref="ExcelColors"/>.
    /// </summary>
    public string? BackgroundColor { get; set; }

    /// <summary>
    /// Whether the web or email address of a <see cref="Uri"/> can be clicked. Only for properties of that type.
    /// </summary>
    public bool IsLink { get; set; } = true;

    /// <summary>
    /// How <c>bool</c> values are shown: as TRUE and FALSE, as 1 and 0, or as checkboxes.
    /// </summary>
    public ExcelBooleanStyle BooleanStyle { get; set; } = ExcelBooleanStyle.TrueFalse;

    /// <summary>
    /// Text for <c>true</c>, used together with <see cref="FalseText"/>. An empty text gives an empty cell.
    /// </summary>
    public string? TrueText { get; set; }

    /// <summary>
    /// Text for <c>false</c>, used together with <see cref="TrueText"/>. An empty text gives an empty cell.
    /// </summary>
    public string? FalseText { get; set; }

    /// <summary>
    /// Excel formula for the cells of this column, such as <c>{Price} * {Quantity}</c>. Names in braces are
    /// properties with <see cref="ExcelColumnAttribute"/>, and stand for their cell in the same row. Use the English
    /// names of functions, and commas between arguments. The value of the property itself is stored as the result.
    /// </summary>
    public string? Formula { get; set; }

    /// <summary>
    /// What to calculate for this column in a totals row below the data.
    /// </summary>
    public ExcelTotal Total { get; set; } = ExcelTotal.None;
}
