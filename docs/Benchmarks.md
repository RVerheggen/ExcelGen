# Benchmarks

Export of a list of objects to one sheet with 10 columns: four texts, four numbers, a boolean and a formatted date, below a bold header row. Every library writes the same data to memory.

| Library | 1,000 rows | 50,000 rows | Memory allocated (50,000 rows) | File size (50,000 rows) |
|---|---:|---:|---:|---:|
| SpreadCheetah 1.29.0 | 0.62 ms | 32 ms | 0.01 MB | 3.3 MB |
| **ExcelGen** | **0.90 ms** | **45 ms** | **31 MB** | **3.5 MB** |
| LargeXlsx 2.0.2 | 1.0 ms | 46 ms | 0.1 MB | 5.1 MB |
| SpreadCheetah 1.29.0, `Optimal` compression | 2.5 ms | 119 ms | 0.01 MB | 1.7 MB |
| MiniExcel 2.0.1 | 5.7 ms | 121 ms | 181 MB | 6.0 MB |
| LargeXlsx 2.0.2, `Optimal` compression | 3.4 ms | 174 ms | 0.1 MB | 3.0 MB |
| Open XML SDK 3.5.1 (streaming) | 6.0 ms | 349 ms | 188 MB | 1.7 MB |
| NPOI 2.7.7 (streaming) | 12.6 ms | 476 ms | 330 MB | 2.9 MB |
| EPPlus 4.5.3.3 | 12.3 ms | 619 ms | 206 MB | 2.8 MB |
| ClosedXML 0.105.1 | 13.7 ms | 734 ms | 494 MB | 3.0 MB |
| NPOI 2.7.7 | 20.5 ms | 1,222 ms | 687 MB | 2.7 MB |

Measured with BenchmarkDotNet 0.15.8 on .NET 10.0.16, Windows 11 and an AMD Ryzen 7 9800X3D.

## Notes

- ExcelGen, SpreadCheetah and LargeXlsx use the `Fastest` compression level unless stated otherwise. The other libraries use their own default, which can be slower and give smaller files.
- EPPlus and NPOI are the last versions with a free licence for any use. Newer versions were not measured.
- MiniExcel cannot write a bold header, so its header row is plain.
- Memory allocated is the total during the export, not the peak.

## Running them

Check first that all libraries write the same content, then measure. A full run takes about four minutes.

```powershell
dotnet run --project benchmarks/ExcelGen.Benchmarks --configuration Release -- verify
dotnet run --project benchmarks/ExcelGen.Benchmarks --configuration Release -- --filter *
```
