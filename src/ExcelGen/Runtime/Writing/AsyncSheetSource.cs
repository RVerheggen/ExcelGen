#if NET8_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// A sheet with rows that come in while the workbook is saved, such as those of a database query.
/// </summary>
internal sealed class AsyncSheetSource<T>(
    string name,
    IAsyncEnumerable<T> items,
    Action<ExcelWorksheet> start,
    Action<ExcelWorksheet, int, T> writeRow,
    Action<ExcelWorksheet, int>? writeTotals)
    : SheetSource(name)
{
    public override bool IsAsync => true;

    public override void Write(Utf8Writer writer, Stream stream, StyleTable styles) =>
        throw new InvalidOperationException(
            $"The rows of sheet '{Name}' come in asynchronously. Save with SaveAsAsync, SaveToAsync or ToByteArrayAsync.");

    public override async Task WriteAsync(
        Utf8Writer writer,
        Stream stream,
        StyleTable styles,
        CancellationToken cancellationToken)
    {
        // Reading twice could run a query twice, so automatic sizing has to buffer the rows.
        var sheet = new SheetWriter(Name, styles, writer, stream, canReadTwice: false, measured: null);
        var worksheet = new ExcelWorksheet(sheet);
        start(worksheet);

        var row = 2;
        await foreach (var item in items.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            // Not every source looks at the token itself.
            cancellationToken.ThrowIfCancellationRequested();
            if (item is null)
                throw new InvalidOperationException($"Item {row - 1} of the list is null. Remove null items before exporting.");

            writeRow(worksheet, row++, item);
        }

        writeTotals?.Invoke(worksheet, row);
        sheet.Complete();
    }
}
#endif
