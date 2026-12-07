namespace Fuju;

/// <summary>Schedules and runs dirty computations.</summary>
/// <remarks>
/// <para>
/// Writes never run computations immediately. They mark the computations that read the written
/// property dirty and ask for a frame: the window that owns the computation's scope is asked
/// directly; a computation outside any window asks through the application, which asks one of its
/// windows for a frame or, with none of its own open, posts a flush to its platform. The frame begins
/// with <see cref="Flush"/>, and so does an event a window receives from the platform between
/// frames (a key, a click, typed text, a native text field's report) while work is pending, so
/// that the event applies to what the application last set; tests call it explicitly. Flushing
/// with nothing pending does nothing.
/// </para>
/// <para>
/// A flush runs every dirty computation once, in creation order, from a binary heap keyed by
/// creation id. A computation that creates or destroys other computations (a <c>Show</c>, a
/// <c>For</c>, a component's build) always exists before them, so it runs first: parents run
/// before children, and a child that a parent's run disposes is skipped rather than run.
/// A computation dirtied again during the flush, including by its own run, runs again in the
/// same flush; one that keeps doing so is reported as a cycle.
/// </para>
/// <para>State is read and written on the UI thread only.</para>
/// </remarks>
public static class Reactive
{
    /// <summary>How often one computation may run within a single flush before it counts as a cycle.</summary>
    internal const int MaxRunsPerFlush = 100;

    private static Computation[] s_heap = new Computation[64];
    private static int s_count;
    private static bool s_flushing;
    private static uint s_epoch;

    /// <summary>
    /// Called whenever a computation that belongs to no window becomes dirty. The application points this at a request
    /// for a flush, which it makes once until the flush runs: a frame of one of its windows, or a post to its platform.
    /// </summary>
    internal static Action? WakeRequested;

    /// <summary>Whether any computation is waiting to run.</summary>
    public static bool HasPendingWork => s_count > 0;

    /// <summary>Runs every dirty computation, parents before children, until none is left.</summary>
    /// <exception cref="InvalidOperationException">A computation kept invalidating itself.</exception>
    public static void Flush()
    {
        if (s_flushing)
            return;
        s_flushing = true;
        uint epoch = ++s_epoch;
        try
        {
            while (s_count > 0)
            {
                Computation computation = Pop();
                if (computation.IsDisposed || !computation.IsDirty)
                    continue;

                if (computation.FlushEpoch != epoch)
                {
                    computation.FlushEpoch = epoch;
                    computation.FlushRuns = 0;
                }

                if (++computation.FlushRuns > MaxRunsPerFlush)
                    throw new InvalidOperationException(
                        "A computation invalidated itself more than " + MaxRunsPerFlush.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + " times in one flush. It probably writes state that it also reads.");

                computation.Run();
            }
        }
        finally
        {
            s_flushing = false;
        }
    }

    /// <summary>Evaluates a function without recording what it reads.</summary>
    public static T Untracked<T>(Func<T> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        Computation? previous = Computation.Current;
        Computation.Current = null;
        try
        {
            return body();
        }
        finally
        {
            Computation.Current = previous;
        }
    }

    internal static void Schedule(Computation computation)
    {
        Push(computation);

        WindowHost? host = computation.Owner?.Host;
        if (host is not null)
            host.RequestFlush();
        else
            WakeRequested?.Invoke(); // Even with other work pending: that work's window may not draw soon, or close first.
    }

    private static void Push(Computation computation)
    {
        if (s_count == s_heap.Length)
            Array.Resize(ref s_heap, s_heap.Length * 2);

        Computation[] heap = s_heap;
        ulong id = computation.Id;
        int i = s_count++;
        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (heap[parent].Id <= id)
                break;
            heap[i] = heap[parent];
            i = parent;
        }

        heap[i] = computation;
    }

    private static Computation Pop()
    {
        Computation[] heap = s_heap;
        Computation top = heap[0];
        int count = --s_count;
        Computation last = heap[count];
        heap[count] = null!;
        if (count == 0)
            return top;

        ulong id = last.Id;
        int i = 0;
        while (true)
        {
            int child = (i << 1) + 1;
            if (child >= count)
                break;
            if (child + 1 < count && heap[child + 1].Id < heap[child].Id)
                child++;
            if (heap[child].Id >= id)
                break;
            heap[i] = heap[child];
            i = child;
        }

        heap[i] = last;
        return top;
    }
}
