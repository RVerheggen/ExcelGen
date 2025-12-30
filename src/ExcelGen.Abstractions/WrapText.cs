namespace ExcelGen.Abstractions;

/// <summary>
/// Wrap text behavior for cells.
/// </summary>
public enum WrapText
{
    /// <summary>
    /// Do not wrap text (default).
    /// </summary>
    None = 0,

    /// <summary>
    /// Wrap text within the cell.
    /// </summary>
    Wrap = 1
}