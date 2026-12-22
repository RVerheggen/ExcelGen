using System;
using System.IO;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

public static partial class ExcelGenRuntime
{
    extension(ExcelWorkbook workbook)
    {
        /// <summary>
        /// Saves the workbook as an .xlsx file, replacing any existing file.
        /// </summary>
        public void SaveAs(string path)
        {
            using var stream = File.Create(path);
            workbook.SaveTo(stream);
        }

        /// <summary>
        /// Returns the workbook as the bytes of an .xlsx file.
        /// </summary>
        public byte[] ToByteArray()
        {
            using var stream = new MemoryStream();
            workbook.SaveTo(stream);
            return stream.ToArray();
        }

        /// <summary>
        /// Writes the workbook to a stream as an .xlsx file. The stream does not need to be seekable and stays open.
        /// </summary>
        public void SaveTo(Stream stream)
        {
            if (stream is null)
                throw new ArgumentNullException(nameof(stream));

            WorkbookFactory.Unwrap(workbook).Save(stream);
        }
    }
}
