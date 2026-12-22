using ExcelGen.Abstractions;
using ExcelGen.Runtime.Writing;

namespace ExcelGen.Runtime;

public static class WorkbookFactory
{
    /// <summary>
    /// Creates an empty workbook. Add at least one sheet before saving it.
    /// </summary>
    public static ExcelWorkbook Create() => new(new WorkbookPackage());

    internal static WorkbookPackage Unwrap(ExcelWorkbook workbook) => (WorkbookPackage)workbook.InnerWorkbook;
}
