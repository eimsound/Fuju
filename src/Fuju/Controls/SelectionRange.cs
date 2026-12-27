namespace Fuju;

/// <summary>Why a selection area changed its selection.</summary>
public enum SelectionChangeReason
{
    /// <summary>The user changed the selection with the pointer, keyboard or assistive technology.</summary>
    User,

    /// <summary>The program called <see cref="SelectionArea.SelectAll()"/>.</summary>
    Programmatic,

    /// <summary>The program called <see cref="SelectionArea.Clear()"/>.</summary>
    Cleared,

    /// <summary>An edit moved an end, an endpoint left the tree, or items were inserted or reordered within the range.</summary>
    ContentChanged,

    /// <summary>Selected items left the source. The selection now covers the remainder, or is empty.</summary>
    Evicted,
}

/// <summary>A change to a selection area. Read <see cref="SelectionArea.Selection"/> for the current range.</summary>
public readonly struct SelectionChange : IEquatable<SelectionChange>
{
    internal SelectionChange(SelectionChangeReason reason) => Reason = reason;

    /// <summary>What caused the selection to change.</summary>
    public SelectionChangeReason Reason { get; }

    /// <inheritdoc/>
    public bool Equals(SelectionChange other) => Reason == other.Reason;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionChange other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Reason;

    /// <summary>Whether two changes have the same reason.</summary>
    public static bool operator ==(SelectionChange left, SelectionChange right) => left.Equals(right);

    /// <summary>Whether two changes have different reasons.</summary>
    public static bool operator !=(SelectionChange left, SelectionChange right) => !left.Equals(right);
}

/// <summary>A position in selectable content, independent of the lifetime of a list item's nodes.</summary>
/// <remarks>
/// Outside lazy lists a position is a participant (<see cref="UnitIndex"/>) and an <see cref="Offset"/> in it. Inside
/// one it is a path: for each list level from zero (the outermost) to <see cref="Depth"/> - 1, an item's key
/// (<see cref="ItemKeyAt"/>) and the slot in that item (<see cref="SlotAt"/>) of the participant or nested list the
/// position is in, then the offset in the participant. A position can also be the end of an innermost item, after all
/// of it (<see cref="IsItemEnd"/>): it is in no participant, so its innermost level has a key but no slot, and it has no
/// offset.
/// </remarks>
public readonly struct SelectionPosition : IEquatable<SelectionPosition>
{
    private readonly (int Index, int Slot, object Key, object[]? Away)[]? _nested;
    private readonly int _slot;
    private readonly int _offset;

    internal SelectionPosition(int unitIndex, object? itemKey, in SelectionEndpoint at)
    {
        UnitIndex = unitIndex;
        ItemKey = itemKey;
        _slot = at.Slot;
        _offset = at.Offset;
        _nested = at.Nested;
        if (at.IsAway)
        {
            // Only the live endpoint needs the other items' keys when a list returns.
            _nested = ((int Index, int Slot, object Key, object[]? Away)[])_nested!.Clone();
            for (int i = 0; i < _nested.Length; i++)
                _nested[i].Away = null;
        }
    }

    /// <summary>The zero-based place of the participant or outermost list among the area's participants and lists in tree order.</summary>
    public int UnitIndex { get; }

    /// <summary>The key of the item in the outermost list, or <see langword="null"/> outside a list.</summary>
    public object? ItemKey { get; }

    /// <summary>How many lists contain the position, zero outside lists.</summary>
    public int Depth => ItemKey is null ? 0 : 1 + (_nested?.Length ?? 0);

    /// <summary>
    /// Whether the position is the end of the innermost item (at level <see cref="Depth"/> - 1), after all of it, as for
    /// the last item of a select-all, rather than a place in one of its participants.
    /// </summary>
    public bool IsItemEnd => Depth > 0 && RawSlotAt(Depth - 1) == SelectionEndpoint.ItemEnd;

    /// <summary>The position in the participant: for text, a UTF-16 offset in its content.</summary>
    /// <exception cref="InvalidOperationException">The position is an item's end (<see cref="IsItemEnd"/>), which is in no participant.</exception>
    public int Offset => IsItemEnd ? throw new InvalidOperationException("An item's end is in no participant, so it has no offset.") : _offset;

    /// <summary>The item key at a list level, counting from zero at the outermost list.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is negative or not less than <see cref="Depth"/>.</exception>
    public object ItemKeyAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)level, (uint)Depth, nameof(level));
        return level == 0 ? ItemKey! : _nested![level - 1].Key;
    }

    /// <summary>
    /// The slot at a list level, counting from zero at the outermost list: the zero-based place, among the item's
    /// participants and nested lists in tree order, of the one the position is in.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is negative or not less than <see cref="Depth"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The position is an item's end (<see cref="IsItemEnd"/>) and <paramref name="level"/> is its innermost level, where
    /// it is in no slot.
    /// </exception>
    public int SlotAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)level, (uint)Depth, nameof(level));
        int slot = RawSlotAt(level);
        return slot == SelectionEndpoint.ItemEnd ? throw new InvalidOperationException("An item's end is in no slot of the item.") : slot;
    }

    private int RawSlotAt(int level) => level == 0 ? _slot : _nested![level - 1].Slot;

    /// <inheritdoc/>
    public bool Equals(SelectionPosition other)
    {
        if (UnitIndex != other.UnitIndex || _offset != other._offset || Depth != other.Depth)
            return false;
        for (int i = 0; i < Depth; i++)
        {
            if (RawSlotAt(i) != other.RawSlotAt(i) || !Equals(ItemKeyAt(i), other.ItemKeyAt(i)))
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionPosition other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        int hash = HashCode.Combine(UnitIndex, ItemKey, _slot, _offset);
        for (int i = 1; i < Depth; i++)
            hash = HashCode.Combine(hash, ItemKeyAt(i), RawSlotAt(i));
        return hash;
    }

    /// <summary>Whether two positions are the same.</summary>
    public static bool operator ==(SelectionPosition left, SelectionPosition right) => left.Equals(right);

    /// <summary>Whether two positions differ.</summary>
    public static bool operator !=(SelectionPosition left, SelectionPosition right) => !left.Equals(right);
}

/// <summary>A snapshot of a selection in its original direction, without reading the selected text.</summary>
public readonly struct SelectionRange : IEquatable<SelectionRange>
{
    internal SelectionRange(SelectionPosition anchor, SelectionPosition focus, bool isReversed, bool isIncomplete)
    {
        Anchor = anchor;
        Focus = focus;
        IsReversed = isReversed;
        IsIncomplete = isIncomplete;
    }

    /// <summary>Where the selection began.</summary>
    public SelectionPosition Anchor { get; }

    /// <summary>The moving end of the selection.</summary>
    public SelectionPosition Focus { get; }

    /// <summary>Whether the focus comes before the anchor in document order.</summary>
    public bool IsReversed { get; }

    /// <summary>Whether selected items have been removed since this selection was made.</summary>
    public bool IsIncomplete { get; }

    /// <inheritdoc/>
    public bool Equals(SelectionRange other) =>
        Anchor == other.Anchor && Focus == other.Focus && IsReversed == other.IsReversed && IsIncomplete == other.IsIncomplete;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionRange other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Anchor, Focus, IsReversed, IsIncomplete);

    /// <summary>Whether two selections are the same.</summary>
    public static bool operator ==(SelectionRange left, SelectionRange right) => left.Equals(right);

    /// <summary>Whether two selections differ.</summary>
    public static bool operator !=(SelectionRange left, SelectionRange right) => !left.Equals(right);
}
