namespace ExcelGen.Abstractions;

/// <summary>
/// Horizontal alignment options for Excel cells.
/// Maps 1:1 to ClosedXML's XLAlignmentHorizontalValues.
/// </summary>
public enum ExcelHorizontalAlignment
{
    /// <summary>
    /// General alignment (Excel default).
    /// </summary>
    General,

    /// <summary>
    /// Align text to the left.
    /// </summary>
    Left,

    /// <summary>
    /// Center text horizontally.
    /// </summary>
    Center,

    /// <summary>
    /// Align text to the right.
    /// </summary>
    Right,

    /// <summary>
    /// Fill cell contents by repeating the text.
    /// </summary>
    Fill,

    /// <summary>
    /// Justify text horizontally.
    /// </summary>
    Justify,

    /// <summary>
    /// Center text across multiple columns.
    /// </summary>
    CenterContinuous,

    /// <summary>
    /// Distribute text evenly across the width of the cell.
    /// </summary>
    Distributed
}