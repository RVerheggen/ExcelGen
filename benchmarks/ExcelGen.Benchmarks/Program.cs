using BenchmarkDotNet.Running;
using ExcelGen.Benchmarks;

if (args is ["verify"])
{
    return Verification.Run(1_000) + Verification.Run(50_000);
}

BenchmarkSwitcher.FromAssembly(typeof(ExportBenchmarks).Assembly).Run(args);
return 0;
