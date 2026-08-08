namespace ExcelGen.Abstractions;

/// <summary>
/// Wrap text behavior for cells.
/// </summary>
public enum WrapText
{
    /// <summary>
    /// Inherit the worksheet-level wrap-text setting.
    /// This value is only valid for column-level configuration.
    /// </summary>
    Inherit = -1,

    /// <summary>
    /// Do not wrap text.
    /// </summary>
    None = 0,

    /// <summary>
    /// Wrap text within the cell.
    /// </summary>
    Wrap = 1
}
