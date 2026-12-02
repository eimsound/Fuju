namespace Fuju;

/// <summary>The kind of structural mutation recorded in a <see cref="StateList{T}"/> change ring.</summary>
internal static class StateListChangeKind
{
    public const byte Insert = 1;
    public const byte Remove = 2;
    public const byte Replace = 3;
    public const byte Move = 4;
    public const byte Reset = 5;
}

/// <summary>One recorded mutation in a <see cref="StateList{T}"/>.</summary>
internal readonly struct StateListChange : IEquatable<StateListChange>
{
    public readonly byte Kind;
    public readonly int Index;
    public readonly int Count;
    public readonly int ToIndex;

    public StateListChange(byte kind, int index, int count, int toIndex)
    {
        Kind = kind;
        Index = index;
        Count = count;
        ToIndex = toIndex;
    }

    public static StateListChange Insert(int index, int count) => new(StateListChangeKind.Insert, index, count, 0);

    public static StateListChange Remove(int index, int count) => new(StateListChangeKind.Remove, index, count, 0);

    public static StateListChange Replace(int index) => new(StateListChangeKind.Replace, index, 1, 0);

    public static StateListChange Move(int from, int to) => new(StateListChangeKind.Move, from, 1, to);

    public static StateListChange ResetChange => new(StateListChangeKind.Reset, 0, 0, 0);

    public bool Equals(StateListChange other) =>
        Kind == other.Kind && Index == other.Index && Count == other.Count && ToIndex == other.ToIndex;

    public override bool Equals(object? obj) => obj is StateListChange other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Kind, Index, Count, ToIndex);

    public static bool operator ==(StateListChange left, StateListChange right) => left.Equals(right);

    public static bool operator !=(StateListChange left, StateListChange right) => !left.Equals(right);
}

/// <summary>A contiguous run of items after replaying a batch of <see cref="StateListChange"/> entries.</summary>
internal readonly struct StateListSegment : IEquatable<StateListSegment>
{
    /// <summary>Starting index in the pre-batch list, or -1 if newly inserted, or -2 if replaced.</summary>
    public readonly int OldStart;

    /// <summary>Number of consecutive items in this segment.</summary>
    public readonly int Length;

    public StateListSegment(int oldStart, int length)
    {
        OldStart = oldStart;
        Length = length;
    }

    public bool Equals(StateListSegment other) => OldStart == other.OldStart && Length == other.Length;

    public override bool Equals(object? obj) => obj is StateListSegment other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(OldStart, Length);

    public static bool operator ==(StateListSegment left, StateListSegment right) => left.Equals(right);

    public static bool operator !=(StateListSegment left, StateListSegment right) => !left.Equals(right);
}

/// <summary>Non-generic helpers for replaying a batch of <see cref="StateList{T}"/> changes.</summary>
internal static class StateListSplice
{
    public const int RingSize = 64;
    public const int RingMask = RingSize - 1;
    public const int MaxRemovedTracked = 64;

    // Single UI thread: scratch buffer reused when reading batches out of a StateList ring before templates run.
    public static readonly StateListChange[] SharedBuffer = new StateListChange[RingSize];

    /// <summary>
    /// Replays <paramref name="changes"/> onto an initial run of <paramref name="oldCount"/> surviving items.
    /// Returns <see langword="false"/> if a reset occurred or too many old items were removed alongside new slots,
    /// in which case callers fall back to full key matching.
    /// </summary>
    public static bool TryBuildSegments(
        int oldCount,
        ReadOnlySpan<StateListChange> changes,
        List<StateListSegment> segments,
        List<int> removedOldIndices)
    {
        segments.Clear();
        removedOldIndices.Clear();
        if (oldCount > 0)
            segments.Add(new StateListSegment(0, oldCount));

        bool overflowRemoved = false;
        for (int i = 0; i < changes.Length; i++)
        {
            StateListChange change = changes[i];
            switch (change.Kind)
            {
                case StateListChangeKind.Insert:
                {
                    if (change.Count <= 0)
                        continue;
                    int at = SplitAt(segments, change.Index);
                    if (at < 0)
                        return false;
                    segments.Insert(at, new StateListSegment(-1, change.Count));
                    break;
                }

                case StateListChangeKind.Remove:
                {
                    if (change.Count <= 0)
                        continue;
                    int startSeg = SplitAt(segments, change.Index);
                    int endSeg = SplitAt(segments, change.Index + change.Count);
                    if (startSeg < 0 || endSeg < startSeg)
                        return false;
                    for (int s = startSeg; s < endSeg; s++)
                    {
                        StateListSegment seg = segments[s];
                        if (seg.OldStart < 0)
                            continue;
                        if (removedOldIndices.Count + seg.Length > MaxRemovedTracked)
                            overflowRemoved = true;
                        else
                        {
                            for (int k = 0; k < seg.Length; k++)
                                removedOldIndices.Add(seg.OldStart + k);
                        }
                    }

                    segments.RemoveRange(startSeg, endSeg - startSeg);
                    break;
                }

                case StateListChangeKind.Move:
                {
                    int fromSeg = SplitAt(segments, change.Index);
                    int fromEnd = SplitAt(segments, change.Index + 1);
                    if (fromSeg < 0 || fromEnd != fromSeg + 1)
                        return false;
                    StateListSegment moved = segments[fromSeg];
                    segments.RemoveAt(fromSeg);
                    int toSeg = SplitAt(segments, change.ToIndex);
                    if (toSeg < 0)
                        return false;
                    segments.Insert(toSeg, moved);
                    break;
                }

                case StateListChangeKind.Replace:
                {
                    int at = SplitAt(segments, change.Index);
                    int end = SplitAt(segments, change.Index + 1);
                    if (at < 0 || end != at + 1)
                        return false;
                    StateListSegment seg = segments[at];
                    if (seg.OldStart >= 0)
                    {
                        if (removedOldIndices.Count + 1 > MaxRemovedTracked)
                            overflowRemoved = true;
                        else
                            removedOldIndices.Add(seg.OldStart);
                    }

                    segments[at] = new StateListSegment(-2, 1);
                    break;
                }

                default:
                    return false;
            }
        }

        if (overflowRemoved && segments.Count > 0)
            return false;

        Coalesce(segments);
        return true;
    }

    private static int SplitAt(List<StateListSegment> segments, int index)
    {
        if (index < 0)
            return -1;
        if (index == 0)
            return 0;
        int pos = 0;
        for (int i = 0; i < segments.Count; i++)
        {
            if (pos == index)
                return i;
            StateListSegment seg = segments[i];
            int end = pos + seg.Length;
            if (end > index)
            {
                int leftLen = index - pos;
                int rightLen = seg.Length - leftLen;
                int rightOldStart = seg.OldStart >= 0 ? seg.OldStart + leftLen : seg.OldStart;
                segments[i] = new StateListSegment(seg.OldStart, leftLen);
                segments.Insert(i + 1, new StateListSegment(rightOldStart, rightLen));
                return i + 1;
            }

            pos = end;
        }

        return pos == index ? segments.Count : -1;
    }

    private static void Coalesce(List<StateListSegment> segments)
    {
        for (int i = segments.Count - 2; i >= 0; i--)
        {
            StateListSegment left = segments[i];
            StateListSegment right = segments[i + 1];
            if (left.OldStart >= 0 && right.OldStart == left.OldStart + left.Length)
            {
                segments[i] = new StateListSegment(left.OldStart, left.Length + right.Length);
                segments.RemoveAt(i + 1);
            }
        }
    }
}
