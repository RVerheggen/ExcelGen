using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using LargeXlsx;
using SpreadCheetah;

namespace ExcelGen.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[HideColumns("Error", "Gen0", "Gen1", "Gen2", "RatioSD", "Alloc Ratio")]
public class ExportBenchmarks
{
    // Large enough for every file, so that growing the stream does not influence the result.
    private readonly MemoryStream stream = new(64 * 1024 * 1024);
    private List<Order> orders = [];

    [Params(1_000, 50_000)]
    public int Rows { get; set; }

    [GlobalSetup]
    public void Setup() => orders = Order.Create(Rows);

    [Benchmark(Baseline = true)]
    public long ExcelGen() => Run(Exporters.ExcelGen);

    [Benchmark]
    public long SpreadCheetah() => Run((o, s) => Exporters.SpreadCheetah(o, s, SpreadCheetahCompressionLevel.Optimal));

    [Benchmark(Description = "SpreadCheetah (Fastest)")]
    public long SpreadCheetahFastest() => Run((o, s) => Exporters.SpreadCheetah(o, s, SpreadCheetahCompressionLevel.Fastest));

    [Benchmark]
    public long LargeXlsx() => Run((o, s) => Exporters.LargeXlsx(o, s, XlsxCompressionLevel.Optimal));

    [Benchmark(Description = "LargeXlsx (Fastest)")]
    public long LargeXlsxFastest() => Run((o, s) => Exporters.LargeXlsx(o, s, XlsxCompressionLevel.Fastest));

    [Benchmark]
    public long MiniExcel() => Run(Exporters.MiniExcel);

    [Benchmark(Description = "Open XML SDK")]
    public long OpenXmlSdk() => Run(Exporters.OpenXmlSdk);

    [Benchmark]
    public long ClosedXML() => Run(Exporters.ClosedXml);

    [Benchmark(Description = "EPPlus 4")]
    public long EPPlus() => Run(Exporters.EpPlus);

    [Benchmark]
    public long NPOI() => Run(Exporters.Npoi);

    [Benchmark(Description = "NPOI (streaming)")]
    public long NpoiStreaming() => Run(Exporters.NpoiStreaming);

    private long Run(Action<List<Order>, Stream> export)
    {
        stream.SetLength(0);
        export(orders, stream);
        return stream.Length;
    }
}
