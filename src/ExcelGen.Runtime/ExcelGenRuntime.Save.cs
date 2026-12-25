using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using ExcelGen.Abstractions;
using ExcelGen.Runtime.Writing;

namespace ExcelGen.Runtime;

public static partial class ExcelGenRuntime
{
    extension(ExcelWorkbook workbook)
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
                    workbook.SaveTo(stream, compression);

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
            workbook.SaveTo(stream, compression);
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

            WorkbookFactory.Unwrap(workbook).Save(stream, compression);
        }

        /// <summary>
        /// Writes the workbook to a stream without blocking on it, such as the response body in ASP.NET Core. The stream stays open.
        /// Your data is still read synchronously, and the finished file is kept in memory until it has been written.
        /// If exporting fails, nothing is written to the stream.
        /// </summary>
        /// <param name="stream">The stream to write to.</param>
        /// <param name="compression">Use <see cref="CompressionLevel.Optimal"/> for smaller files that take longer to write.</param>
        /// <param name="cancellationToken">Stops writing to the stream.</param>
        public async Task SaveToAsync(
            Stream stream,
            CompressionLevel compression = CompressionLevel.Fastest,
            CancellationToken cancellationToken = default)
        {
            if (stream is null)
                throw new ArgumentNullException(nameof(stream));

            cancellationToken.ThrowIfCancellationRequested();
            var file = new ChunkedBuffer();
            workbook.SaveTo(file, compression);
            await file.WriteToAsync(stream, cancellationToken).ConfigureAwait(false);
        }
    }
}
