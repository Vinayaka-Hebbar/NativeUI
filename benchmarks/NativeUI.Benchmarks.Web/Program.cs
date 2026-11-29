using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using NativeUI.Controls;
using NativeUI.Controls.Web;
using NativeUI.Styling;

namespace NativeUI.Benchmarks.Web;

internal static partial class BenchInterop
{
    [JSImport("globalThis.__bench.reset")]
    internal static partial void ResetCounters(bool enable);

    [JSImport("globalThis.__bench.stop")]
    internal static partial string StopCounters();

    [JSImport("globalThis.__bench.setOutput")]
    internal static partial void SetOutput(string text);

    [JSImport("globalThis.__bench.clearStage")]
    internal static partial void ClearStage();
}

internal sealed class CachedPeerState
{
    public string? AttributeValue;
    public string? StyleValue;
    public string? ClassName;
    public string? TextContent;
}

internal static class Program
{
    private const int ElementCount = 10_000;
    private const int WarmupIterations = 2;
    private const int MeasuredIterations = 5;

    private static string[] _ids = null!;
    private static string[] _idsAlt = null!;

    private static async Task Main()
    {
        if (!OperatingSystem.IsBrowser())
        {
            return;
        }

        _ids = new string[ElementCount];
        _idsAlt = new string[ElementCount];
        for (int i = 0; i < ElementCount; i++)
        {
            _ids[i] = $"n{i}";
            _idsAlt[i] = $"u{i}";
        }

        StringBuilder report = new();
        report.AppendLine("NativeUI Browser WebAssembly DOM Interop Benchmarks (Release, 10,000 elements)");
        report.AppendLine($"Warmup={WarmupIterations}, Measured={MeasuredIterations}");
        report.AppendLine();
        BenchInterop.SetOutput(report.ToString());
        await Task.Delay(50);

        await RunMountAndDisposeBenchmark(report);
        await RunUpdateBenchmarks(report);

        report.AppendLine("BENCHMARK_COMPLETE");
        BenchInterop.SetOutput(report.ToString());
    }

    private static async Task RunMountAndDisposeBenchmark(StringBuilder report)
    {
        double[] mountTimes = new double[MeasuredIterations];
        double[] disposeTimes = new double[MeasuredIterations];
        long[] mountAlloc = new long[MeasuredIterations];
        long retainedAfterMount = 0;
        string mountJsCalls = "";
        string disposeJsCalls = "";

        for (int iter = 0; iter < WarmupIterations + MeasuredIterations; iter++)
        {
            BenchInterop.ClearStage();
            StackPanel panel = CreatePanel();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long heapBefore = GC.GetTotalMemory(true);
            long allocBefore = GC.GetAllocatedBytesForCurrentThread();

            BenchInterop.ResetCounters(true);
            long t0 = Stopwatch.GetTimestamp();
            HtmlDomRoot domRoot = new();
            domRoot.Mount(panel, "#bench-stage");
            long t1 = Stopwatch.GetTimestamp();
            string mountCounts = BenchInterop.StopCounters();

            long allocAfter = GC.GetAllocatedBytesForCurrentThread();
            long heapAfter = GC.GetTotalMemory(true);

            BenchInterop.ResetCounters(true);
            long d0 = Stopwatch.GetTimestamp();
            domRoot.Dispose();
            long d1 = Stopwatch.GetTimestamp();
            string disposeCounts = BenchInterop.StopCounters();

            if (iter >= WarmupIterations)
            {
                int idx = iter - WarmupIterations;
                mountTimes[idx] = Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
                disposeTimes[idx] = Stopwatch.GetElapsedTime(d0, d1).TotalMilliseconds;
                mountAlloc[idx] = allocAfter - allocBefore;
                retainedAfterMount = heapAfter - heapBefore;
                mountJsCalls = mountCounts;
                disposeJsCalls = disposeCounts;
            }

            await Task.Yield();
        }

        report.AppendLine("=== Mount & Dispose (10,000 Text elements in #bench-stage) ===");
        report.AppendLine($"Mount10k:   mean={Mean(mountTimes):F2} ms | min={Min(mountTimes):F2} ms | max={Max(mountTimes):F2} ms | alloc={Mean(mountAlloc) / (1024.0 * 1024.0):F2} MB | retained={retainedAfterMount / (1024.0 * 1024.0):F2} MB");
        report.AppendLine($"            JS calls: {mountJsCalls}");
        report.AppendLine($"Dispose10k: mean={Mean(disposeTimes):F2} ms | min={Min(disposeTimes):F2} ms | max={Max(disposeTimes):F2} ms");
        report.AppendLine($"            JS calls: {disposeJsCalls}");
        report.AppendLine();
        BenchInterop.SetOutput(report.ToString());
        await Task.Yield();
    }

    private static async Task RunUpdateBenchmarks(StringBuilder report)
    {
        BenchInterop.ClearStage();
        StackPanel panel = CreatePanel(out Text[] items, out Style[] styles);
        using HtmlDomRoot domRoot = new();
        domRoot.Mount(panel, "#bench-stage");

        HtmlDomElement[] peers = new HtmlDomElement[ElementCount];
        CachedPeerState[] cachedStates = new CachedPeerState[ElementCount];
        for (int i = 0; i < ElementCount; i++)
        {
            peers[i] = (HtmlDomElement)items[i].Handler!;
            cachedStates[i] = new CachedPeerState
            {
                AttributeValue = _ids[i],
                StyleValue = "1",
                ClassName = "item",
                TextContent = "Initial"
            };
        }

        int toggle = 0;

        AppendResult(report, "Existing (DirectChangedUpdates10k)", MeasureUpdate(() =>
        {
            toggle++;
            string suffix = (toggle & 1) == 0 ? "a" : "b";
            string opacity = (toggle & 1) == 0 ? "0.8" : "0.9";
            for (int i = 0; i < ElementCount; i++)
            {
                HtmlDomElement peer = peers[i];
                peer.SetAttribute("data-state", suffix);
                peer.SetStyleProperty("opacity", opacity);
                peer.SetClassName(suffix);
                peer.SetTextContent(suffix);
            }
        }));
        await Task.Yield();

        AppendResult(report, "Existing (DirectRedundantUpdates10k)", MeasureUpdate(() =>
        {
            for (int i = 0; i < ElementCount; i++)
            {
                HtmlDomElement peer = peers[i];
                peer.SetAttribute("data-state", "same");
                peer.SetStyleProperty("opacity", "1");
                peer.SetClassName("item");
                peer.SetTextContent("Initial");
            }
        }));
        await Task.Yield();

        AppendResult(report, "PerElementCache (CachedChangedUpdates10k)", MeasureUpdate(() =>
        {
            toggle++;
            string suffix = (toggle & 1) == 0 ? "a" : "b";
            string opacity = (toggle & 1) == 0 ? "0.8" : "0.9";
            for (int i = 0; i < ElementCount; i++)
            {
                HtmlDomElement peer = peers[i];
                CachedPeerState cache = cachedStates[i];
                if (!string.Equals(cache.AttributeValue, suffix, StringComparison.Ordinal))
                {
                    cache.AttributeValue = suffix;
                    peer.SetAttribute("data-state", suffix);
                }

                if (!string.Equals(cache.StyleValue, opacity, StringComparison.Ordinal))
                {
                    cache.StyleValue = opacity;
                    peer.SetStyleProperty("opacity", opacity);
                }

                if (!string.Equals(cache.ClassName, suffix, StringComparison.Ordinal))
                {
                    cache.ClassName = suffix;
                    peer.SetClassName(suffix);
                }

                if (!string.Equals(cache.TextContent, suffix, StringComparison.Ordinal))
                {
                    cache.TextContent = suffix;
                    peer.SetTextContent(suffix);
                }
            }
        }));
        await Task.Yield();

        AppendResult(report, "PerElementCache (CachedRedundantUpdates10k)", MeasureUpdate(() =>
        {
            for (int i = 0; i < ElementCount; i++)
            {
                HtmlDomElement peer = peers[i];
                CachedPeerState cache = cachedStates[i];
                if (!string.Equals(cache.AttributeValue, "same", StringComparison.Ordinal))
                {
                    cache.AttributeValue = "same";
                    peer.SetAttribute("data-state", "same");
                }

                if (!string.Equals(cache.StyleValue, "1", StringComparison.Ordinal))
                {
                    cache.StyleValue = "1";
                    peer.SetStyleProperty("opacity", "1");
                }

                if (!string.Equals(cache.ClassName, "item", StringComparison.Ordinal))
                {
                    cache.ClassName = "item";
                    peer.SetClassName("item");
                }

                if (!string.Equals(cache.TextContent, "Initial", StringComparison.Ordinal))
                {
                    cache.TextContent = "Initial";
                    peer.SetTextContent("Initial");
                }
            }
        }));
        await Task.Yield();

        AppendResult(report, "UpstreamChangeDetection (UpstreamChangedUpdates10k)", MeasureUpdate(() =>
        {
            toggle++;
            bool even = (toggle & 1) == 0;
            string[] ids = even ? _ids : _idsAlt;
            double opacity = even ? 0.8 : 0.9;
            string cls = even ? "a" : "b";
            string val = even ? "A" : "B";
            for (int i = 0; i < ElementCount; i++)
            {
                Text item = items[i];
                item.Id = ids[i];
                styles[i].Opacity = opacity;
                item.Class = cls;
                item.Value = val;
            }
        }));
        await Task.Yield();

        for (int i = 0; i < ElementCount; i++)
        {
            items[i].Id = _ids[i];
            styles[i].Opacity = 1.0;
            items[i].Class = "item";
            items[i].Value = "Initial";
        }

        AppendResult(report, "UpstreamChangeDetection (UpstreamRedundantUpdates10k)", MeasureUpdate(() =>
        {
            for (int i = 0; i < ElementCount; i++)
            {
                Text item = items[i];
                item.Id = _ids[i];
                styles[i].Opacity = 1.0;
                item.Class = "item";
                item.Value = "Initial";
            }
        }));
        await Task.Yield();

        BenchInterop.SetOutput(report.ToString());
    }

    private static (double MeanMs, double MinMs, double MaxMs, double AllocBytes, string JsCalls) MeasureUpdate(Action action)
    {
        double[] times = new double[MeasuredIterations];
        long[] allocs = new long[MeasuredIterations];
        string jsCalls = "";

        for (int iter = 0; iter < WarmupIterations + MeasuredIterations; iter++)
        {
            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            BenchInterop.ResetCounters(true);
            long t0 = Stopwatch.GetTimestamp();
            action();
            long t1 = Stopwatch.GetTimestamp();
            string counts = BenchInterop.StopCounters();
            long allocAfter = GC.GetAllocatedBytesForCurrentThread();

            if (iter >= WarmupIterations)
            {
                int idx = iter - WarmupIterations;
                times[idx] = Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
                allocs[idx] = allocAfter - allocBefore;
                jsCalls = counts;
            }
        }

        return (Mean(times), Min(times), Max(times), Mean(allocs), jsCalls);
    }

    private static void AppendResult(
        StringBuilder report,
        string name,
        (double MeanMs, double MinMs, double MaxMs, double AllocBytes, string JsCalls) result)
    {
        report.AppendLine(name);
        report.AppendLine($"  mean={result.MeanMs:F2} ms | min={result.MinMs:F2} ms | max={result.MaxMs:F2} ms | alloc={result.AllocBytes:N0} B");
        report.AppendLine($"  JS calls: {result.JsCalls}");
        BenchInterop.SetOutput(report.ToString());
    }

    private static StackPanel CreatePanel()
    {
        return CreatePanel(out _, out _);
    }

    private static StackPanel CreatePanel(out Text[] items, out Style[] styles)
    {
        StackPanel panel = new();
        items = new Text[ElementCount];
        styles = new Style[ElementCount];
        for (int i = 0; i < ElementCount; i++)
        {
            Style style = new() { Opacity = 1.0 };
            Text text = new() { Value = "Initial", Id = _ids[i], Class = "item", Style = style };
            items[i] = text;
            styles[i] = style;
            panel.Children.Add(text);
        }

        return panel;
    }

    private static double Mean(double[] values)
    {
        double sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            sum += values[i];
        }

        return sum / values.Length;
    }

    private static double Mean(long[] values)
    {
        double sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            sum += values[i];
        }

        return sum / values.Length;
    }

    private static double Min(double[] values)
    {
        double min = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] < min)
            {
                min = values[i];
            }
        }

        return min;
    }

    private static double Max(double[] values)
    {
        double max = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] > max)
            {
                max = values[i];
            }
        }

        return max;
    }
}
