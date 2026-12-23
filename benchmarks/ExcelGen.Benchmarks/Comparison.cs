using System.Diagnostics;
using System.IO.Compression;
using SpreadCheetah;

namespace ExcelGen.Benchmarks;

/// <summary>
/// Times ExcelGen and its closest competitor in turns, so that other activity on the machine affects both equally.
/// The difference is therefore more reliable than separate times, which matters on shared machines.
/// </summary>
internal static class Comparison
{
    private const int Rounds = 4;

    public static void Run()
    {
        Console.WriteLine("| Rows | Round | ExcelGen | SpreadCheetah | Difference | Pairs ExcelGen won |");
        Console.WriteLine("|---:|---:|---:|---:|---:|---:|");
        foreach (var (rows, pairs) in new[] { (1_000, 1_000), (50_000, 60) })
        {
            var orders = Order.Create(rows);
            using var stream = new MemoryStream(64 * 1024 * 1024);
            Compare(orders, stream, pairs); // Lets the runtime optimize the code first.

            for (var round = 1; round <= Rounds; round++)
            {
                var (excelGen, spreadCheetah, won) = Compare(orders, stream, pairs);
                Console.WriteLine(FormattableString.Invariant(
                    $"| {rows:N0} | {round} | {excelGen:N2} ms | {spreadCheetah:N2} ms | {excelGen / spreadCheetah - 1:+0.0%;-0.0%} | {won} of {pairs} |"));
            }
        }
    }

    private static (double ExcelGen, double SpreadCheetah, int Won) Compare(List<Order> orders, MemoryStream stream, int pairs)
    {
        var excelGen = new double[pairs];
        var spreadCheetah = new double[pairs];
        for (var pair = 0; pair < pairs; pair++)
        {
            // Take turns in going first as well.
            if (pair % 2 == 0)
            {
                excelGen[pair] = TimeExcelGen();
                spreadCheetah[pair] = TimeSpreadCheetah();
            }
            else
            {
                spreadCheetah[pair] = TimeSpreadCheetah();
                excelGen[pair] = TimeExcelGen();
            }
        }

        var won = excelGen.Zip(spreadCheetah).Count(static times => times.First < times.Second);
        return (Median(excelGen), Median(spreadCheetah), won);

        double TimeExcelGen() => Time(() => Exporters.ExcelGen(orders, stream, CompressionLevel.Fastest));
        double TimeSpreadCheetah() => Time(() => Exporters.SpreadCheetah(orders, stream, SpreadCheetahCompressionLevel.Fastest));

        double Time(Action export)
        {
            stream.SetLength(0);
            var start = Stopwatch.GetTimestamp();
            export();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    private static double Median(double[] times)
    {
        Array.Sort(times);
        return times[times.Length / 2];
    }
}
