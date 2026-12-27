using ExcelGen.Runtime.Writing;

namespace ExcelGen;

/// <summary>
/// An Excel file in the making. Add at least one sheet before saving it.
/// </summary>
public sealed partial class ExcelWorkbook
{
    internal WorkbookPackage Package { get; } = new();
}
