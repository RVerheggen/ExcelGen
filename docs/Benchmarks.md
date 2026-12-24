# Benchmarks

Export of a list of objects to one sheet with 10 columns: four texts, four numbers, a boolean and a formatted date, below a bold header row. Every library writes the same data to memory.

| Library | 1,000 rows | 50,000 rows | Memory allocated (50,000 rows) | File size (50,000 rows) |
|---|---:|---:|---:|---:|
| **ExcelGen** | **0.58 ms** | **29 ms** | **0.009 MB** | **3.0 MB** |
| SpreadCheetah 1.29.0 | 0.64 ms | 33 ms | 0.011 MB | 3.3 MB |
| LargeXlsx 2.0.2 | 0.66 ms | 36 ms | 0.1 MB | 3.1 MB |
| MiniExcel 2.0.1 | 5.7 ms | 103 ms | 181 MB | 6.0 MB |
| LargeXlsx 2.0.2, `Optimal` compression | 2.5 ms | 119 ms | 0.1 MB | 1.6 MB |
| **ExcelGen, `Optimal` compression** | **2.5 ms** | **121 ms** | **0.009 MB** | **1.6 MB** |
| SpreadCheetah 1.29.0, `Optimal` compression | 2.5 ms | 122 ms | 0.011 MB | 1.7 MB |
| Open XML SDK 3.5.1 (streaming) | 5.9 ms | 296 ms | 188 MB | 1.7 MB |
| NPOI 2.7.7 (streaming) | 12.8 ms | 444 ms | 330 MB | 2.9 MB |
| EPPlus 4.5.3.3 | 11.5 ms | 586 ms | 206 MB | 2.8 MB |
| ClosedXML 0.105.1 | 13.0 ms | 648 ms | 494 MB | 3.0 MB |
| NPOI 2.7.7 | 20.4 ms | 1,159 ms | 687 MB | 2.7 MB |

Measured with BenchmarkDotNet 0.15.8 on .NET 10.0.16, Windows 11 and an AMD Ryzen 7 9800X3D.

## Notes

- Times vary by about 5% between runs. When ExcelGen and SpreadCheetah are timed in turns with `compare`, ExcelGen takes 12% to 14% less time.
- With `Optimal` compression, ExcelGen, SpreadCheetah and LargeXlsx are about equally fast. Compressing the file then takes most of the time.
- ExcelGen was measured without `AutoSizeColumns`. Measuring the columns takes extra time, and extra memory for queries.
- `Fastest` is the default compression level of ExcelGen, SpreadCheetah and LargeXlsx, and is used unless stated otherwise. The other libraries use their own default, which can be slower and give smaller files.
- LargeXlsx writes the position of each cell by default. That was turned off, because ExcelGen and SpreadCheetah leave it out too.
- EPPlus and NPOI are the last versions with a free licence for any use. Newer versions were not measured.
- MiniExcel cannot write a bold header, so its header row is plain.
- Memory allocated is the total during the export, not the peak.

## Running them

Check first that all libraries write the same content, then measure. `compare` times ExcelGen and SpreadCheetah in turns, which shows small differences more reliably. A full run takes about five minutes.

```powershell
dotnet run --project benchmarks/ExcelGen.Benchmarks --configuration Release -- verify
dotnet run --project benchmarks/ExcelGen.Benchmarks --configuration Release -- compare
dotnet run --project benchmarks/ExcelGen.Benchmarks --configuration Release -- --filter *
```

The *Benchmarks* workflow on GitHub does all of this on a GitHub runner. Start it by hand from the Actions tab; the results appear on the page of the run.
