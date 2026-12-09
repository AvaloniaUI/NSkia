using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using Avalonia.NSkia.Benchmarks;

// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --filter '*Compare*'     NSkia against SkiaSharp
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --verify [DIR]          both libraries draw the same pixels
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --quick [REGEX]         stopwatch timing, no BenchmarkDotNet
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --profile NAME LIB [S]  run one side for a profiler
// dotnet run -c Release --project benchmarks/NSkia.Benchmarks -- --filter '*'
// The ZeroAlloc category is the CI gate (./build.sh BenchmarkGate).
if (args.Length > 0 && args[0] == "--verify")
    return Verify.Run(args.Length > 1 ? args[1] : null);
if (args.Length > 2 && args[0] == "--profile")
    return Quick.Profile(args[1], args[2], args.Length > 3 ? double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : 5);
if (args.Length > 0 && args[0] == "--quick")
    return Quick.Run(args.Length > 1 ? args[1] : null);
BenchmarkSwitcher.FromAssembly(typeof(Compare).Assembly).Run(args, DefaultConfig.Instance.WithOptions(ConfigOptions.JoinSummary));
return 0;
