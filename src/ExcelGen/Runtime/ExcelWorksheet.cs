using System.ComponentModel;
using ExcelGen.Runtime.Writing;

namespace ExcelGen.Runtime;

/// <summary>
/// The worksheet that generated code writes to.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class ExcelWorksheet
{
    internal ExcelWorksheet(SheetWriter writer)
    {
        Writer = writer;
    }

    internal SheetWriter Writer { get; }
}
