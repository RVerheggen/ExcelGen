namespace ExcelGen;

/// <summary>
/// How a column shows <c>bool</c> values.
/// </summary>
public enum ExcelBooleanStyle
{
    /// <summary>
    /// Excel's own TRUE and FALSE, in the language of the reader.
    /// </summary>
    TrueFalse = 0,

    /// <summary>
    /// The numbers 1 and 0.
    /// </summary>
    Number = 1,

    /// <summary>
    /// Checkboxes that can be clicked. Excel versions without checkboxes in cells show TRUE and FALSE.
    /// </summary>
    Checkbox = 2
}
