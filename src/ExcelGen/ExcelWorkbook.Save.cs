using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using ExcelGen.Runtime.Writing;

namespace ExcelGen;

public sealed partial class ExcelWorkbook
{
    /// <summary>
    /// Saves the workbook as an .xlsx file, replacing any existing file. If exporting fails, the existing file stays as it was.
    /// </summary>
    /// <param name="path">The file to create.</param>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    public void SaveAs(string path, CompressionLevel compression = CompressionLevel.Fastest)
    {
        var fullPath = Path.GetFullPath(path);
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
                SaveTo(stream, compression);

            ReplaceFile(temporaryPath, fullPath);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    /// <summary>
    /// Saves the workbook as an .xlsx file and waits for rows that come in asynchronously, such as those of a database query.
    /// If exporting fails or is canceled, an existing file stays as it was.
    /// </summary>
    /// <param name="path">The file to create.</param>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    /// <param name="cancellationToken">Stops the export. It is also passed on to the source of the rows.</param>
    public async Task SaveAsAsync(
        string path,
        CompressionLevel compression = CompressionLevel.Fastest,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        var temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
                await Package.SaveAsync(stream, compression, cancellationToken).ConfigureAwait(false);

            ReplaceFile(temporaryPath, fullPath);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    /// <summary>
    /// Returns the workbook as the bytes of an .xlsx file.
    /// </summary>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    public byte[] ToByteArray(CompressionLevel compression = CompressionLevel.Fastest)
    {
        using var stream = new MemoryStream();
        SaveTo(stream, compression);
        return stream.ToArray();
    }

    /// <summary>
    /// Returns the workbook as the bytes of an .xlsx file and waits for rows that come in asynchronously.
    /// </summary>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    /// <param name="cancellationToken">Stops the export. It is also passed on to the source of the rows.</param>
    public async Task<byte[]> ToByteArrayAsync(
        CompressionLevel compression = CompressionLevel.Fastest,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new MemoryStream();
        await Package.SaveAsync(stream, compression, cancellationToken).ConfigureAwait(false);
        return stream.ToArray();
    }

    /// <summary>
    /// Writes the workbook to a stream as an .xlsx file. The stream does not need to be seekable and stays open.
    /// Writing is synchronous, which ASP.NET Core does not allow for its response body by default; use SaveToAsync there.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    public void SaveTo(Stream stream, CompressionLevel compression = CompressionLevel.Fastest)
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));

        Package.Save(stream, compression);
    }

    /// <summary>
    /// Writes the workbook to a stream without blocking on it, such as the response body in ASP.NET Core. The stream stays open.
    /// Rows that come in asynchronously are awaited; other data is read synchronously. The finished file is kept in memory
    /// until it has been written.
    /// If exporting fails, nothing is written to the stream.
    /// </summary>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
    /// <param name="cancellationToken">Stops the export. It is also passed on to the source of the rows.</param>
    public async Task SaveToAsync(
        Stream stream,
        CompressionLevel compression = CompressionLevel.Fastest,
        CancellationToken cancellationToken = default)
    {
        if (stream is null)
            throw new ArgumentNullException(nameof(stream));

        cancellationToken.ThrowIfCancellationRequested();
        var file = new ChunkedBuffer();
        await Package.SaveAsync(file, compression, cancellationToken).ConfigureAwait(false);
        await file.WriteToAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    private static void ReplaceFile(string temporaryPath, string fullPath)
    {
#if NET8_0_OR_GREATER
        File.Move(temporaryPath, fullPath, overwrite: true);
#else
        // Deleting the old file first would lose it if the new one could then not be moved.
        if (File.Exists(fullPath))
            File.Replace(temporaryPath, fullPath, destinationBackupFileName: null);
        else
            File.Move(temporaryPath, fullPath);
#endif
    }
}
