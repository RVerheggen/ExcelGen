using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ExcelGen.Runtime.Writing;

/// <summary>
/// A sheet that has been added to a workbook. Its data is only read when the workbook is saved.
/// </summary>
internal abstract class SheetSource(string name)
{
    public string Name { get; } = name;

    /// <summary>Whether the data can only be read with <see cref="WriteAsync"/>.</summary>
    public virtual bool IsAsync => false;

    public virtual Task WriteAsync(Utf8Writer writer, Stream stream, StyleTable styles, CancellationToken cancellationToken)
    {
        Write(writer, stream, styles);
        return Task.CompletedTask;
    }

    public abstract void Write(Utf8Writer writer, Stream stream, StyleTable styles);
}

internal sealed class SheetSource<T>(string name, IEnumerable<T> items, Action<ExcelWorksheet, IEnumerable<T>> write)
    : SheetSource(name)
{
    // Only collections are certain to be cheap and to give the same items again; a query could be neither.
    private bool CanReadTwice => items is ICollection<T> or IReadOnlyCollection<T>;

    public override void Write(Utf8Writer writer, Stream stream, StyleTable styles)
    {
        var sheet = new SheetWriter(Name, styles, writer, stream, CanReadTwice, measured: null);
        write(new ExcelWorksheet(sheet), items);
        sheet.Complete();
        if (!sheet.HasOnlyMeasured)
            return;

        sheet = new SheetWriter(Name, styles, writer, stream, CanReadTwice, measured: sheet);
        write(new ExcelWorksheet(sheet), items);
        sheet.Complete();
    }
}
