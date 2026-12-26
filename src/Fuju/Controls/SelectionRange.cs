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
public readonly struct SelectionPosition : IEquatable<SelectionPosition>
{
    private readonly (int Index, int Slot, object Key, object[]? Away)[]? _nested;

    internal SelectionPosition(int unitIndex, object? itemKey, int slot, (int Index, int Slot, object Key, object[]? Away)[]? nested, int offset)
    {
        UnitIndex = unitIndex;
        ItemKey = itemKey;
        Slot = slot;
        _nested = nested;
        Offset = offset;
    }

    /// <summary>The zero-based place of the participant or outermost list among the area's participants and lists in tree order.</summary>
    public int UnitIndex { get; }

    /// <summary>The key of the item in the outermost list, or <see langword="null"/> outside a list.</summary>
    public object? ItemKey { get; }

    /// <summary>The zero-based place of the participant or nested list inside the item, zero outside lists, or <see cref="int.MaxValue"/> at the item's end.</summary>
    public int Slot { get; }

    /// <summary>How many lists contain the position, zero outside lists.</summary>
    public int Depth => ItemKey is null ? 0 : 1 + (_nested?.Length ?? 0);

    /// <summary>The item key at a list level, counting from zero at the outermost list.</summary>
    public object ItemKeyAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)level, (uint)Depth, nameof(level));
        return level == 0 ? ItemKey! : _nested![level - 1].Key;
    }

    /// <summary>The slot within the item at a list level, counting from zero at the outermost list.</summary>
    public int SlotAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)level, (uint)Depth, nameof(level));
        return level == 0 ? Slot : _nested![level - 1].Slot;
    }

    /// <summary>Whether this is the boundary after the whole innermost item, as for the last item of a select-all.</summary>
    public bool IsItemEnd => Depth > 0 && SlotAt(Depth - 1) == SelectionEndpoint.ItemEnd;

    /// <summary>The position in the participant (a UTF-16 offset for text), zero at a whole item's end.</summary>
    public int Offset { get; }

    /// <inheritdoc/>
    public bool Equals(SelectionPosition other)
    {
        if (UnitIndex != other.UnitIndex || Offset != other.Offset || Depth != other.Depth)
            return false;
        for (int i = 0; i < Depth; i++)
        {
            if (SlotAt(i) != other.SlotAt(i) || !Equals(ItemKeyAt(i), other.ItemKeyAt(i)))
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionPosition other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        int hash = HashCode.Combine(UnitIndex, ItemKey, Slot, Offset);
        for (int i = 1; i < Depth; i++)
            hash = HashCode.Combine(hash, ItemKeyAt(i), SlotAt(i));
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
