using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using NSkia.Benchmarks;

// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --filter '*Compare*'     NSkia against SkiaSharp
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --verify [DIR]          both libraries draw the same pixels
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --quick [REGEX]         stopwatch timing, no BenchmarkDotNet
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --filter '*'
// The ZeroAlloc category is the CI gate (./build.sh BenchmarkGate).
if (args.Length > 0 && args[0] == "--verify")
    return Verify.Run(args.Length > 1 ? args[1] : null);
if (args.Length > 0 && args[0] == "--quick")
    return Quick.Run(args.Length > 1 ? args[1] : null);
BenchmarkSwitcher.FromAssembly(typeof(Compare).Assembly).Run(args, DefaultConfig.Instance.WithOptions(ConfigOptions.JoinSummary));
return 0;
