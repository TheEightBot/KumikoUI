using BenchmarkDotNet.Running;

// `pdf-memory` (#340): one 100 000-row PDF export outside BenchmarkDotNet, reporting the time, the managed bytes
// allocated and the process's peak working set, which includes Skia's native per-document state.
if (args.Length > 0 && args[0] == "pdf-memory")
{
    int rows = args.Length > 1 && int.TryParse(args[1], out int n) ? n : 100_000;
    await KumikoUI.Benchmarks.PdfExportMemory.RunAsync(grouped: args.Contains("--grouped"), rows);
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
