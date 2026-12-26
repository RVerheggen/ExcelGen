using System.Runtime.InteropServices;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The complete look of a cell. <see cref="Format"/> takes precedence over <see cref="BuiltInFormat"/>.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct CellStyle(
    FontStyle Font,
    string? Fill,
    string? Format,
    int BuiltInFormat,
    ExcelHorizontalAlignment Horizontal,
    ExcelVerticalAlignment Vertical,
    bool Wrap,
    bool IsCheckbox = false)
{
    public static readonly CellStyle Default = new(
        FontStyle.Default,
        Fill: null,
        Format: null,
        BuiltInFormat: 0,
        ExcelHorizontalAlignment.General,
        ExcelVerticalAlignment.Bottom,
        Wrap: false);
}
