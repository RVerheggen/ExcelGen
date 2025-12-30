using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("ExcelGen.Runtime")]
namespace ExcelGen.Abstractions;

/// <summary>
/// Public worksheet abstraction returned by runtime helpers.
/// </summary>
public sealed class ExcelWorksheet
{
    internal object InnerWorksheet { get; }

    internal ExcelWorksheet(object inner)
    {
        InnerWorksheet = inner;
    }
}