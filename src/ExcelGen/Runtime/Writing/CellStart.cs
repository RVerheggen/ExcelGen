using System;
using System.Globalization;
using System.Text;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The prepared XML that cells with a certain style start with. Shared between exports, because the first few
/// styles are used by almost all of them.
/// </summary>
internal sealed class CellStart
{
    private static readonly CellStart?[] Shared = new CellStart?[64];

    private CellStart(int style)
    {
        // Style 0 is the default and can be left out.
        var cell = style == 0 ? "<c" : "<c s=\"" + style.ToString(CultureInfo.InvariantCulture) + "\"";
        Number = Encoding.ASCII.GetBytes(cell + "><v>");
        Formula = Encoding.ASCII.GetBytes(cell + "><f>");
        // The shortest notation for a text. Shared strings would need a table of all texts in memory.
        Text = Encoding.ASCII.GetBytes(cell + " t=\"str\"><v>");
        Link = Encoding.ASCII.GetBytes(cell + " t=\"str\"><f>HYPERLINK(\"");
        SpacedText = Encoding.ASCII.GetBytes(cell + " t=\"inlineStr\"><is><t xml:space=\"preserve\">");
        True = Encoding.ASCII.GetBytes(cell + " t=\"b\"><v>1</v></c>");
        False = Encoding.ASCII.GetBytes(cell + " t=\"b\"><v>0</v></c>");
        Empty = Encoding.ASCII.GetBytes(cell + "/>");
    }

    public byte[] Number { get; }
    public byte[] Formula { get; }
    public byte[] Text { get; }

    /// <summary>
    /// A link as a formula. Excel's other kind of link is stored after all rows, so it would have to stay in memory.
    /// </summary>
    public byte[] Link { get; }

    /// <summary>For texts that begin or end with a space or line break, which readers may otherwise drop.</summary>
    public byte[] SpacedText { get; }

    public byte[] True { get; }
    public byte[] False { get; }
    public byte[] Empty { get; }

    public static CellStart Get(int style)
    {
        if (style >= Shared.Length)
            return new CellStart(style);

        // Creating one twice at the same time is harmless.
        return Shared[style] ??= new CellStart(style);
    }
}
