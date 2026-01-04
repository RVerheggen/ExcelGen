using System;
using System.IO;
using ExcelGen.Abstractions;

namespace ExcelGen.Runtime;

/// <summary>
/// Helpers used by generated code. These hide ClosedXML from consumers and generated code.
/// </summary>
public static partial class ExcelGenRuntime
{
    extension(ExcelWorkbook workbook)
    {
        public void SaveAs(string path)
        {
            var wb = WorkbookFactory.Unwrap(workbook);
            wb.SaveAs(path);
        }

        public byte[] ToByteArray()
        {
            using var ms = new MemoryStream();
            workbook.SaveTo(ms);
            return ms.ToArray();
        }

        private void SaveTo(Stream stream)
        {
            if (stream is null)
                throw new ArgumentNullException(nameof(stream));

            var wb = WorkbookFactory.Unwrap(workbook);
            wb.SaveAs(stream);
        }
    }
}