using System.Diagnostics;
using System.Runtime;

namespace Fuju.Testing.Tests;

[TestClass]
public sealed class AllocationsTests
{
    [TestMethod]
    public void ABackgroundCollectionInProgressAddsNothingToAMeasurement()
    {
        // A background collection of a heap this size outlasts the measured step, and the thread takes a fresh
        // allocation buffer while it runs: read around the step, the counter would report the buffer's unused rest
        // when the collection retires it.
        var live = new object[300_000];
        for (int i = 0; i < live.Length; i++)
            live[i] = new byte[64];
        GC.Collect(2, GCCollectionMode.Forced, blocking: false);
        _ = new byte[64];

        int calls = 0;
        AllocationMeasurement measurement = Allocations.Measure(1, _ =>
        {
            // The warm-up's call returns at once; the measured one waits, allocating nothing.
            if (calls++ == 0)
                return;
            long until = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 30;
            while (Stopwatch.GetTimestamp() < until)
            {
            }
        });

        GC.KeepAlive(live);
        Assert.AreEqual(0L, measurement.Bytes, measurement.ToString());
        Assert.IsFalse(measurement.Interrupted);
    }

    [TestMethod]
    public void AStepThatThrowsLeavesNoRegionBehind()
    {
        int calls = 0;
        Assert.ThrowsExactly<InvalidOperationException>(() => Allocations.Measure(1, _ =>
        {
            if (calls++ == 1)
                throw new InvalidOperationException("the measured call");
        }));
        Assert.AreNotEqual(GCLatencyMode.NoGCRegion, GCSettings.LatencyMode);
    }

    [TestMethod]
    public void AnAllocatingStepIsNamedWithItsBytes()
    {
        object? kept = null;
        var e = Assert.ThrowsExactly<UITestException>(() =>
            Allocations.AssertNone(4, i => kept = i == 2 ? new object() : kept, "the frames"));
        StringAssert.Matches(e.Message, new System.Text.RegularExpressions.Regex(
            @"^the frames allocated ([1-9]\d*) bytes in 1 of 4 steps \(step 2: \1\)"));
    }
}
