using BenchmarkDotNet.Running;

// PERF.2 — entry point.  Runs every benchmark in the assembly when invoked as
//   dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj
// or a single class via
//   dotnet run -c Release --project tests/Benchmarks/Benchmarks.csproj -- --filter *RenderIR*
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

internal sealed partial class Program;
