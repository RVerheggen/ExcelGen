using System.Runtime.InteropServices;

namespace ExcelGen.Runtime.Writing;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct FontStyle(string Name, double Size, bool Bold, bool IsLink = false, string? Color = null)
{
    public static readonly FontStyle Default = new("Calibri", 11, Bold: false);
}
