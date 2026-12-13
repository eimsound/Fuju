using System.Globalization;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Text;

namespace Fuju.Testing;

/// <summary>
/// Measures the managed bytes code allocates on the calling thread, for a test that checks that a steady frame, an
/// event or a call allocates nothing once warm: <c>Allocations.AssertNone(16, i =&gt; ui.AdvanceTime(frame))</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps.</b> The code is given as a step, called with 0 to <c>steps - 1</c>: once to warm up, then again to be
/// measured, so the measured calls follow the same paths as calls already made. A step that alternates between states
/// (<c>i % 2</c>) covers both in the warm-up. Under Native AOT the first call through an interface call site allocates
/// the site's dispatch cache, and a buffer grows the first time it is filled; the warm-up pays for both. Whatever
/// a step does it does twice, which a test that counts its effects allows for.
/// </para>
/// <para>
/// <b>Why not read <see cref="GC.GetAllocatedBytesForCurrentThread"/> around the code.</b> A garbage collection that
/// runs while the code runs, a background collection in particular, can retire the thread's allocation buffer, and
/// the counter then reports the unused rest of it (up to a few kilobytes) as allocated although nothing was. Whether
/// one runs depends on what earlier tests left behind and on real time, so such a test fails now and then, by a
/// different number of bytes each time. The measured calls run in a region in which no collection may run
/// (<see cref="GC.TryStartNoGCRegion(long)"/>): starting it collects in full, waiting for a background collection in
/// progress, and the region still being in place when the calls end shows that none ran. Only the steps or other threads allocating
/// more than the region allows (64 MB) end it early, which <see cref="AllocationMeasurement.Interrupted"/> reports.
/// </para>
/// <para>
/// <b>One at a time.</b> The region is the whole process's, so measurements on several threads run one after another,
/// and a step must not measure.
/// </para>
/// </remarks>
public static class Allocations
{
    private const long RegionBytes = 64L << 20;

    private static readonly Lock s_gate = new();

    /// <summary>Warms up and measures the bytes the steps allocate on the calling thread.</summary>
    /// <param name="steps">The number of steps measured; at least one.</param>
    /// <param name="step">One step, given its index: a frame, an event, a call.</param>
    /// <returns>The bytes each measured step allocated, and the warm-up's.</returns>
    public static AllocationMeasurement Measure(int steps, Action<int> step)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        ArgumentNullException.ThrowIfNull(step);

        // Readings of the counter: before the first step and after each.
        long[] readings = new long[steps + 1];
        lock (s_gate)
        {
            Run(step, readings);
            long warmUp = readings[steps] - readings[0];

            bool region = GC.TryStartNoGCRegion(RegionBytes);
            bool interrupted;
            try
            {
                Run(step, readings);
            }
            finally
            {
                // Ended even when a step throws, so that the process does not stay in the region.
                interrupted = !(region && EndRegion());
            }

            long[] bytes = new long[steps];
            for (int i = 0; i < steps; i++)
                bytes[i] = readings[i + 1] - readings[i];
            return new AllocationMeasurement(bytes, warmUp, interrupted);
        }
    }

    /// <summary>Warms up, measures, and throws if a measured step allocated anything.</summary>
    /// <param name="steps">The number of steps measured; at least one.</param>
    /// <param name="step">One step, given its index: a frame, an event, a call.</param>
    /// <param name="what">What the steps are, for the message: "idle frames".</param>
    /// <exception cref="UITestException">A step allocated; the message names each step that did and its bytes.</exception>
    public static void AssertNone(int steps, Action<int> step, string? what = null)
    {
        AllocationMeasurement measurement = Measure(steps, step);
        if (measurement.Bytes != 0)
            throw new UITestException((what ?? "The steps") + " allocated " + measurement + ".");
    }

    // The warm-up and the measured calls run through this one method, so the measured calls use only call sites the
    // warm-up has used: between two readings there is nothing but the step.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Action<int> step, long[] readings)
    {
        readings[0] = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < readings.Length - 1; i++)
        {
            step(i);
            readings[i + 1] = GC.GetAllocatedBytesForCurrentThread();
        }
    }

    private static bool EndRegion()
    {
        if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
            return false;
        try
        {
            GC.EndNoGCRegion();
            return true;
        }
        catch (InvalidOperationException)
        {
            // Another thread's allocation ended the region between the check and the call.
            return false;
        }
    }
}

/// <summary>The bytes measured steps allocated on their thread; see <see cref="Allocations.Measure"/>.</summary>
public sealed class AllocationMeasurement
{
    private readonly long[] _bytes;

    internal AllocationMeasurement(long[] bytes, long warmUpBytes, bool interrupted)
    {
        _bytes = bytes;
        WarmUpBytes = warmUpBytes;
        Interrupted = interrupted;
        foreach (long b in bytes)
            Bytes += b;
    }

    /// <summary>The bytes all measured steps allocated.</summary>
    public long Bytes { get; }

    /// <summary>The bytes each measured step allocated, by the step's index.</summary>
    public ReadOnlySpan<long> BytesPerStep => _bytes;

    /// <summary>The number of steps measured.</summary>
    public int Steps => _bytes.Length;

    /// <summary>The bytes the warm-up allocated: what the first calls cost, buffers grown and caches filled.</summary>
    public long WarmUpBytes { get; }

    /// <summary>
    /// Whether a garbage collection may have run during the measured steps, so that <see cref="Bytes"/> may include
    /// bytes nothing allocated: the steps or other threads allocated more than 64 MB.
    /// </summary>
    public bool Interrupted { get; }

    /// <summary>The bytes and each step that allocated: "48 bytes in 2 of 16 steps (step 3: 24, step 11: 24)".</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        text.Append(Bytes.ToString(CultureInfo.InvariantCulture)).Append(" bytes");
        int allocating = 0;
        foreach (long b in _bytes)
        {
            if (b != 0)
                allocating++;
        }

        if (allocating == 0)
        {
            text.Append(" in ").Append(Steps.ToString(CultureInfo.InvariantCulture)).Append(Steps == 1 ? " step" : " steps");
        }
        else
        {
            text.Append(" in ").Append(allocating.ToString(CultureInfo.InvariantCulture)).Append(" of ")
                .Append(Steps.ToString(CultureInfo.InvariantCulture)).Append(Steps == 1 ? " step (" : " steps (");
            int listed = 0;
            for (int i = 0; i < _bytes.Length; i++)
            {
                if (_bytes[i] == 0)
                    continue;
                if (listed == 8)
                {
                    text.Append(", …");
                    break;
                }

                if (listed++ > 0)
                    text.Append(", ");
                text.Append("step ").Append(i.ToString(CultureInfo.InvariantCulture)).Append(": ")
                    .Append(_bytes[i].ToString(CultureInfo.InvariantCulture));
            }

            text.Append(')');
        }

        text.Append("; the warm-up allocated ").Append(WarmUpBytes.ToString(CultureInfo.InvariantCulture));
        if (Interrupted)
            text.Append("; a garbage collection may have run during the steps and added bytes nothing allocated");
        return text.ToString();
    }
}
