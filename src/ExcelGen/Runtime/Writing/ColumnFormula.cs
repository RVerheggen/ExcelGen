using System.IO;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// The formula of a column as prepared XML. Only the row numbers differ between cells.
/// </summary>
internal sealed class ColumnFormula
{
    private readonly byte[][] _texts;

    /// <param name="texts">The texts around the cells, so one more than there are cells.</param>
    /// <param name="columns">The columns of the cells, which are in the same row as the formula.</param>
    public ColumnFormula(string[] texts, int[] columns)
    {
        _texts = new byte[texts.Length][];
        using var writer = new Utf8Writer();
        for (var index = 0; index < texts.Length; index++)
        {
            using var target = new MemoryStream();
            writer.SetTarget(target);
            XmlText.Write(writer, texts[index]);
            if (index < columns.Length)
                writer.Write(SheetColumn.GetName(columns[index]));
            writer.Flush();
            _texts[index] = target.ToArray();
        }
    }

    public void Write(Utf8Writer writer, int row)
    {
        writer.Write("<f>");
        writer.Write(_texts[0]);
        for (var index = 1; index < _texts.Length; index++)
        {
            writer.Write(row);
            writer.Write(_texts[index]);
        }

        writer.Write("</f>");
    }
}
