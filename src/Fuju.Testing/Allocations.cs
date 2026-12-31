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
/// (<c>i % 2</c>) covers both in the warm-up. A cache is filled by the first call that
/// needs it, and a buffer grows the first time it is filled; the warm-up pays for both. Whatever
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
/// <b>What the runtime allocates to make a call.</b> Under Native AOT an interface call site keeps the target of the
/// first type it sees; those of other types are in a table the whole process shares, which gives entries up as it
/// fills and is replaced as it grows, by calls on any thread. A call whose entry has gone resolves its target again, for
/// which the runtime allocates one reader of its own tables, so a step that allocates nothing would now and then be
/// charged with its 32 bytes. A step whose allocations are these readers and nothing else is not charged; they are
/// in <see cref="AllocationMeasurement.RuntimeBytes"/>. They are recognised by their type, in the memory between
/// objects allocated just before and just after the step, so an object of the same size that the step allocates
/// counts, and so does everything in a step that allocates anything else besides. That includes the table's own
/// growth, when the step's call is the one that fills it: a few times in a process, by thousands of bytes.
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

        // What each step allocated, and how much of it was the runtime's.
        long[] bytes = new long[steps], runtime = new long[steps];
        lock (s_gate)
        {
            Run(step, bytes, runtime, 0);
            long warmUp = 0;
            foreach (long b in bytes)
                warmUp += b;

            bool region = GC.TryStartNoGCRegion(RegionBytes);
            bool interrupted;
            try
            {
                Run(step, bytes, runtime, region ? DispatchReaders.Type : 0);
            }
            finally
            {
                // Ended even when a step throws, so that the process does not stay in the region.
                interrupted = !(region && EndRegion());
            }

            return new AllocationMeasurement(bytes, runtime, warmUp, interrupted);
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
    // warm-up has used: between the two readings of a step there is nothing but the step.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Action<int> step, long[] bytes, long[] runtime, nint readerType)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            Marker marker = Marker.OnTheHeap();
            long before = GC.GetAllocatedBytesForCurrentThread();
            step(i);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            bool readers = allocated != 0 && readerType != 0 && DispatchReaders.AreAll(marker, allocated, readerType);
            bytes[i] = readers ? 0 : allocated;
            runtime[i] = readers ? allocated : 0;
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

    /// <summary>
    /// An object allocated just before or after a step. A thread's objects lie one after the other in its allocation
    /// buffer, so the step's begin behind the one before it, and end in front of the one after it when the buffer was
    /// replaced in between. A buffer ends in unused memory or filler, which has no reader's type.
    /// </summary>
    private sealed class Marker
    {
        // The object's header, its type and this field.
        public const int Size = 24;

        public nint Value;

        // Not inlined: an object that does not leave the method it is created in can be put on the stack.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Marker OnTheHeap() => new();

        // The type word of an object whose own is a number of bytes from this one's.
        public nint TypeAt(long offset) => Unsafe.AddByteOffset(ref Value, (nint)(offset - sizeof(long)));

        public long DistanceTo(Marker other) => Unsafe.ByteOffset(ref Value, ref other.Value);
    }

    /// <summary>The objects the Native AOT runtime allocates to resolve an interface call; see the remarks on <see cref="Allocations"/>.</summary>
    private static class DispatchReaders
    {
        // An object's header, its type and two fields: the reader's address and length.
        private const int Size = 32;

        private static nint s_type;
        private static bool s_learnt;

        /// <summary>
        /// The readers' type as an object's memory starts with it, or zero where resolving a call allocates none (the
        /// JIT's runtime). Learnt from calls made nowhere else, so that the first for each type of target has to be
        /// resolved: it is known once two of them allocated one object of this size and the same type. The others are
        /// for a call that also makes the runtime's table grow, or whose reader is in a new allocation buffer. Read it
        /// in a region without collections.
        /// </summary>
        public static nint Type
        {
            get
            {
                if (s_learnt || nint.Size != 8)
                    return s_type;
                s_learnt = true;
                nint seen = 0;
                foreach (IDisposable target in (IDisposable[])[new First(), new Second(), new Third(), new Fourth()])
                {
                    nint type = TypeResolving(target);
                    if (type != 0 && type == seen)
                        return s_type = type;
                    if (type != 0)
                        seen = type;
                }

                return 0;
            }
        }

        /// <summary>
        /// Whether everything allocated since a marker is readers. Call it in a region without collections, on the
        /// marker's thread, before anything else is allocated.
        /// </summary>
        public static bool AreAll(Marker before, long bytes, nint type)
        {
            if (bytes % Size != 0 || GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
                return false;

            // Those behind the first marker, then, where a new buffer was begun, those in front of the second. Anything
            // else ends either count, and takes bytes that readers would have to make up.
            Marker after = Marker.OnTheHeap();
            long left = bytes;
            for (long at = Marker.Size; left > 0 && before.TypeAt(at) == type; at += Size)
                left -= Size;
            for (long at = -Size; left > 0 && after.TypeAt(at) == type; at -= Size)
                left -= Size;
            return left == 0;
        }

        // The type of the one object a call allocates, seen between two markers; zero for anything else.
        private static nint TypeResolving(IDisposable target)
        {
            Marker before = Marker.OnTheHeap();
            long start = GC.GetAllocatedBytesForCurrentThread();
            Call(target);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            Marker after = Marker.OnTheHeap();
            return allocated == Size && before.DistanceTo(after) == Marker.Size + Size ? before.TypeAt(Marker.Size) : 0;
        }

        // An interface of the class library, with many implementations: the compiler makes type checks of a call through
        // one with a few.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Call(IDisposable target) => target.Dispose();

        private sealed class First : IDisposable
        {
            public void Dispose()
            {
            }
        }

        private sealed class Second : IDisposable
        {
            public void Dispose()
            {
            }
        }

        private sealed class Third : IDisposable
        {
            public void Dispose()
            {
            }
        }

        private sealed class Fourth : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}

/// <summary>The bytes measured steps allocated on their thread; see <see cref="Allocations.Measure"/>.</summary>
public sealed class AllocationMeasurement
{
    private readonly long[] _bytes;

    internal AllocationMeasurement(long[] bytes, long[] runtimeBytes, long warmUpBytes, bool interrupted)
    {
        _bytes = bytes;
        WarmUpBytes = warmUpBytes;
        Interrupted = interrupted;
        foreach (long b in bytes)
            Bytes += b;
        foreach (long b in runtimeBytes)
            RuntimeBytes += b;
    }

    /// <summary>The bytes all measured steps allocated.</summary>
    public long Bytes { get; }

    /// <summary>
    /// The bytes the Native AOT runtime allocated in measured steps to resolve interface calls whose targets it no longer
    /// had, which are not in <see cref="Bytes"/>; see the remarks on <see cref="Allocations"/>.
    /// </summary>
    public long RuntimeBytes { get; }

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
        if (RuntimeBytes != 0)
            text.Append("; the runtime allocated ").Append(RuntimeBytes.ToString(CultureInfo.InvariantCulture)).Append(" more to resolve interface calls");
        if (Interrupted)
            text.Append("; a garbage collection may have run during the steps and added bytes nothing allocated");
        return text.ToString();
    }
}
