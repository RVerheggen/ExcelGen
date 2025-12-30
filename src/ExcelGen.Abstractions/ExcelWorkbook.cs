using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("ExcelGen.Runtime")]
namespace ExcelGen.Abstractions;
/// <summary>
/// Public workbook abstraction. Implementation object is internal to runtime.
/// </summary>
public sealed class ExcelWorkbook
{
    internal object InnerWorkbook { get; }

    internal ExcelWorkbook(object inner)
    {
        InnerWorkbook = inner;
    }
}