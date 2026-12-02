using System.Runtime.InteropServices;

namespace Fuju.Windows.Tests.Support;

/// <summary>Interval statistics for frame timing measurements.</summary>
internal static class Statistics
{
    public static double Percentile(List<double> values, double percent)
    {
        List<double> sorted = [.. values];
        sorted.Sort();
        int index = (int)Math.Min(sorted.Count - 1, Math.Max(0, Math.Round(percent / 100 * (sorted.Count - 1))));
        return sorted[index];
    }

    public static double StandardDeviation(List<double> values)
    {
        double mean = 0;
        foreach (double v in values)
            mean += v;
        mean /= values.Count;
        double sum = 0;
        foreach (double v in values)
            sum += (v - mean) * (v - mean);
        return Math.Sqrt(sum / values.Count);
    }

    /// <summary>Minimum, median, 95th and 99th percentile, maximum and standard deviation, in milliseconds.</summary>
    public static string Describe(List<double> intervals)
    {
        double median = Percentile(intervals, 50);
        int late = 0;
        foreach (double v in intervals)
        {
            if (v > median * 1.5)
                late++;
        }
        return "min " + Percentile(intervals, 0).ToString("F3") + " ms, median " + median.ToString("F3") +
            " ms, p95 " + Percentile(intervals, 95).ToString("F3") + " ms, p99 " + Percentile(intervals, 99).ToString("F3") +
            " ms, max " + Percentile(intervals, 100).ToString("F3") + " ms, sd " + StandardDeviation(intervals).ToString("F3") +
            " ms, longer than 1.5 x median: " + late;
    }
}

/// <summary>CPU time of the process and of threads in processor cycles, which unlike <c>GetProcessTimes</c> is not quantised to the 15.6 ms scheduler tick.</summary>
internal static unsafe partial class Cpu
{
    [LibraryImport("kernel32")]
    private static partial int QueryProcessCycleTime(nint process, ulong* cycles);

    [LibraryImport("kernel32")]
    private static partial int QueryThreadCycleTime(nint thread, ulong* cycles);

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32")]
    private static partial nint GetCurrentThread();

    public static long ProcessCycles()
    {
        ulong cycles;
        QueryProcessCycleTime(GetCurrentProcess(), &cycles);
        return (long)cycles;
    }

    public static long ThreadCycles()
    {
        ulong cycles;
        QueryThreadCycleTime(GetCurrentThread(), &cycles);
        return (long)cycles;
    }
}
