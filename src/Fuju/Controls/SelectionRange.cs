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

    /// <summary>Selected content changed, for example when text was edited or items were reordered.</summary>
    ContentChanged,

    /// <summary>Selected items left the source. The selection now covers the remainder, or is empty.</summary>
    Evicted,
}

/// <summary>A position in selectable content, independent of the lifetime of a list item's nodes.</summary>
public readonly struct SelectionPosition : IEquatable<SelectionPosition>
{
    internal SelectionPosition(int unitIndex, object? itemKey, int slot, int offset)
    {
        UnitIndex = unitIndex;
        ItemKey = itemKey;
        Slot = slot;
        Offset = offset;
    }

    /// <summary>The zero-based place of the participant or outermost list among the area's participants and lists in tree order.</summary>
    public int UnitIndex { get; }

    /// <summary>The key of the item in the outermost list, or <see langword="null"/> outside a list.</summary>
    public object? ItemKey { get; }

    /// <summary>The zero-based place of the participant or nested list inside the item, zero outside lists, or <see cref="int.MaxValue"/> at the item's end.</summary>
    public int Slot { get; }

    /// <summary>Whether this is the boundary after the whole item, as for the last item of a select-all.</summary>
    public bool IsItemEnd => Slot == SelectionEndpoint.ItemEnd;

    /// <summary>The position in the participant (a UTF-16 offset for text), zero at a whole item's end.</summary>
    public int Offset { get; }

    /// <inheritdoc/>
    public bool Equals(SelectionPosition other) =>
        UnitIndex == other.UnitIndex && Equals(ItemKey, other.ItemKey) && Slot == other.Slot && Offset == other.Offset;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SelectionPosition other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(UnitIndex, ItemKey, Slot, Offset);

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
