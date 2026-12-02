using System.Runtime.CompilerServices;

namespace Fuju;

/// <summary>
/// The subscriptions between observed properties and the computations that read them.
/// </summary>
/// <remarks>
/// <para>
/// Every subscription is one <see cref="Edge"/> in a single pooled array, addressed by index, with
/// index zero meaning "none". An edge sits on two intrusive doubly linked lists at once: the
/// subscribers of one property (rooted in that object's <see cref="Slot"/> table) and the
/// dependencies of one computation. That makes every operation independent of how many other
/// subscriptions exist:
/// </para>
/// <list type="bullet">
/// <item>Notifying a property walks only that property's subscribers.</item>
/// <item>Unsubscribing an edge is O(1) on both lists; disposing a computation is O(its dependencies).</item>
/// <item>
/// Re-running a computation does not unlink and relink what it reads again. Each run gets a fresh
/// stamp; a read that finds the existing edge restamps it, and after the run the edges still
/// carrying an old stamp are swept. The existing edge is found in O(1): reads usually come in the
/// same order as on the previous run, so a cursor walking the computation's dependency list hits
/// first time; failing that, each property remembers its most recently added edge, which catches
/// repeated reads within one run.
/// </item>
/// <item>
/// When neither check hits (a branch changed which properties are read), a new edge is added and
/// the stale one is swept. A duplicate edge can only arise from an interleaving the checks miss,
/// is harmless (a computation is queued at most once), and disappears on the next run.
/// </item>
/// </list>
/// <para>
/// The per-object table is searched linearly, but it has one entry per distinct observed property of
/// that object, not per subscriber, so it stays a handful of entries. After warm-up nothing here
/// allocates: freed edges go onto a free list.
/// </para>
/// </remarks>
internal static class DependencyGraph
{
    /// <summary>One observed property of one object: its identity and its subscriber list.</summary>
    internal struct Slot
    {
        public nint Offset;
        public int Head;
        public int Last;
    }

    private struct Edge
    {
        public Observable? Source;
        public Computation? Target;
        public int Slot;
        public int PrevSubscriber;
        public int NextSubscriber;
        public int PrevDependency;
        public int NextDependency;
        public uint Stamp;
    }

    private static Edge[] s_edges = new Edge[256];
    private static int s_used = 1; // Index zero is the "none" sentinel.
    private static int s_free;
    private static int s_live;

    /// <summary>The number of live subscriptions; for tests and diagnostics.</summary>
    internal static int LiveEdges => s_live;

    internal static void Track(Observable source, nint offset, Computation target)
    {
        int slot = FindOrAddSlot(source, offset);
        Edge[] edges = s_edges;
        uint stamp = target.Stamp;

        int cursor = target.Cursor;
        if (cursor != 0)
        {
            ref Edge expected = ref edges[cursor];
            if (expected.Slot == slot && ReferenceEquals(expected.Source, source))
            {
                expected.Stamp = stamp;
                target.Cursor = expected.NextDependency;
                return;
            }
        }

        int last = source.Slots![slot].Last;
        if (last != 0 && ReferenceEquals(edges[last].Target, target))
        {
            edges[last].Stamp = stamp;
            return;
        }

        AddEdge(source, slot, target, stamp);
    }

    internal static void Notify(Observable source, nint offset)
    {
        Slot[] slots = source.Slots!;
        for (int i = 0; i < slots.Length && slots[i].Offset != 0; i++)
        {
            if (slots[i].Offset != offset)
                continue;

            // Marking dirty never changes the graph, so the list can be walked directly.
            for (int e = slots[i].Head; e != 0; e = s_edges[e].NextSubscriber)
                s_edges[e].Target!.MarkDirty();
            return;
        }
    }

    /// <summary>Removes the dependencies a computation did not read during the run stamped <paramref name="stamp"/>.</summary>
    internal static void Sweep(Computation target, uint stamp)
    {
        int e = target.FirstDependency;
        while (e != 0)
        {
            int next = s_edges[e].NextDependency;
            if (s_edges[e].Stamp != stamp)
                RemoveEdge(e);
            e = next;
        }
    }

    /// <summary>Removes every dependency of a computation.</summary>
    internal static void Clear(Computation target)
    {
        int e = target.FirstDependency;
        while (e != 0)
        {
            int next = s_edges[e].NextDependency;
            RemoveEdge(e);
            e = next;
        }
    }

    internal static int CountSubscriptions(Observable source)
    {
        Slot[]? slots = source.Slots;
        if (slots is null)
            return 0;
        int count = 0;
        for (int i = 0; i < slots.Length && slots[i].Offset != 0; i++)
        {
            for (int e = slots[i].Head; e != 0; e = s_edges[e].NextSubscriber)
                count++;
        }

        return count;
    }

    internal static int CountDependencies(Computation target)
    {
        int count = 0;
        for (int e = target.FirstDependency; e != 0; e = s_edges[e].NextDependency)
            count++;
        return count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindOrAddSlot(Observable source, nint offset)
    {
        Slot[]? slots = source.Slots;
        if (slots is not null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                nint existing = slots[i].Offset;
                if (existing == offset)
                    return i;
                if (existing == 0)
                {
                    slots[i].Offset = offset;
                    return i;
                }
            }
        }

        return AddSlot(source, offset);
    }

    private static int AddSlot(Observable source, nint offset)
    {
        ref Slot[]? slots = ref source.Slots;
        int index = slots?.Length ?? 0;
        Array.Resize(ref slots, index == 0 ? 2 : index * 2);
        slots[index].Offset = offset;
        return index;
    }

    private static void AddEdge(Observable source, int slot, Computation target, uint stamp)
    {
        int e = s_free;
        if (e != 0)
        {
            s_free = s_edges[e].NextSubscriber;
        }
        else
        {
            if (s_used == s_edges.Length)
                Array.Resize(ref s_edges, s_edges.Length * 2);
            e = s_used++;
        }

        s_live++;
        Edge[] edges = s_edges;
        ref Slot entry = ref source.Slots![slot];
        ref Edge edge = ref edges[e];
        edge.Source = source;
        edge.Target = target;
        edge.Slot = slot;
        edge.Stamp = stamp;

        edge.PrevSubscriber = 0;
        edge.NextSubscriber = entry.Head;
        if (entry.Head != 0)
            edges[entry.Head].PrevSubscriber = e;
        entry.Head = e;
        entry.Last = e;

        edge.NextDependency = 0;
        edge.PrevDependency = target.LastDependency;
        if (target.LastDependency != 0)
            edges[target.LastDependency].NextDependency = e;
        else
            target.FirstDependency = e;
        target.LastDependency = e;
    }

    private static void RemoveEdge(int e)
    {
        Edge[] edges = s_edges;
        ref Edge edge = ref edges[e];
        Computation target = edge.Target!;
        ref Slot entry = ref edge.Source!.Slots![edge.Slot];

        if (edge.PrevSubscriber != 0)
            edges[edge.PrevSubscriber].NextSubscriber = edge.NextSubscriber;
        else
            entry.Head = edge.NextSubscriber;
        if (edge.NextSubscriber != 0)
            edges[edge.NextSubscriber].PrevSubscriber = edge.PrevSubscriber;
        if (entry.Last == e)
            entry.Last = entry.Head;

        if (edge.PrevDependency != 0)
            edges[edge.PrevDependency].NextDependency = edge.NextDependency;
        else
            target.FirstDependency = edge.NextDependency;
        if (edge.NextDependency != 0)
            edges[edge.NextDependency].PrevDependency = edge.PrevDependency;
        else
            target.LastDependency = edge.PrevDependency;
        if (target.Cursor == e)
            target.Cursor = edge.NextDependency;

        edge = default;
        edge.NextSubscriber = s_free;
        s_free = e;
        s_live--;
    }
}
