using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;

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
    public void WhatTheRuntimeAllocatesToResolveAnInterfaceCallIsNotTheSteps()
    {
        object? kept = null;
        bool nativeAot = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is null;
        AllocationMeasurement resolving = MeasureResolving<byte, short>(_ => { });
        Assert.AreEqual(0L, resolving.Bytes, resolving.ToString());
        Assert.AreEqual(nativeAot ? 64L : 0L, resolving.RuntimeBytes, resolving.ToString());

        // An object of the same size is the step's, alone or beside a call that is resolved.
        AllocationMeasurement own = Allocations.Measure(2, i => kept = i == 1 ? new Pair() : kept);
        Assert.AreEqual((32L, 0L), (own.BytesPerStep[1], own.RuntimeBytes), own.ToString());
        AllocationMeasurement both = MeasureResolving<int, long>(i => kept = i == 1 ? new Pair() : kept);
        GC.KeepAlive(kept);
        Assert.AreEqual(nativeAot ? 64L : 32L, both.Bytes, both.ToString());
        Assert.AreEqual(both.Bytes, both.BytesPerStep[1], both.ToString());
        Assert.AreEqual(nativeAot ? 32L : 0L, both.RuntimeBytes, both.ToString());
    }

    // Two steps with a call each that the warm-up does not make: under Native AOT its target has to be resolved, as that
    // of a call has whose target the runtime's table has given up. The runtime may also have to grow that table for it,
    // by an array of thousands of bytes that counts; the calls are then made again from another method, with room.
    private static AllocationMeasurement MeasureResolving<TFirst, TSecond>(Action<int> then)
        where TFirst : unmanaged
        where TSecond : unmanaged
    {
        AllocationMeasurement measured = MeasureResolving<TFirst>(then);
        return measured.Bytes < 4096 ? measured : MeasureResolving<TSecond>(then);
    }

    private static AllocationMeasurement MeasureResolving<T>(Action<int> then)
        where T : unmanaged
    {
        IDisposable[] targets = [new Pair(), new Triple()];
        int calls = 0;
        return Allocations.Measure(2, i =>
        {
            if (calls++ >= 2)
                Dispose<T>(targets[i]);
            then(i);
        });
    }

    // Each value type has a method of its own, and with it a call whose targets are not resolved yet. The interface has
    // many implementations: the compiler makes type checks of a call through one with a few.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Dispose<T>(IDisposable target)
        where T : unmanaged
    {
        target.Dispose();
        s_sizes += Unsafe.SizeOf<T>();
    }

    private sealed class Pair : IDisposable
    {
        public long First = 1, Second = 1;

        public void Dispose() => s_sizes += First + Second;
    }

    private sealed class Triple : IDisposable
    {
        public long First = 1, Second = 1, Third = 1;

        public void Dispose() => s_sizes += First + Second + Third;
    }

    private static long s_sizes;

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
