namespace ExcelGen.Abstractions;

/// <summary>
/// Vertical alignment options for Excel cells.
/// Maps 1:1 to ClosedXML's XLAlignmentVerticalValues.
/// </summary>
public enum ExcelVerticalAlignment
{
    /// <summary>
    /// Align text to the top of the cell.
    /// </summary>
    Top,

    /// <summary>
    /// Center text vertically in the cell.
    /// </summary>
    Center,

    /// <summary>
    /// Align text to the bottom of the cell.
    /// </summary>
    Bottom,

    /// <summary>
    /// Justify text vertically (if supported).
    /// </summary>
    Justify,

    /// <summary>
    /// Distribute text evenly across the height of the cell.
    /// </summary>
    Distributed
}