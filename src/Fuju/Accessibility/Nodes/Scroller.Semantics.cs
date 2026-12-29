using Fuju.Accessibility;

namespace Fuju;

// A scroll container is a scroll view with its offsets; scrolling it by an assistive technology goes through
// ScrollTo and ScrollBy, as the wheel and the keyboard do, and only while the user may scroll it.
public abstract partial class Scroller
{
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.ScrollView;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        // Tracked: a scroll describes the container again, which also places its children again.
        Point offset = ScrollOffset;
        Point max = MaxScrollOffset;
        bool horizontal = (Axes & ScrollAxes.Horizontal) != 0;
        bool vertical = (Axes & ScrollAxes.Vertical) != 0;
        semantics.Scroll(horizontal ? offset.X : double.NaN, horizontal ? max.X : double.NaN, vertical ? offset.Y : double.NaN, vertical ? max.Y : double.NaN);
        if (IsUserScrollEnabled)
        {
            SemanticActions actions = SemanticActions.SetScrollOffset;
            if (vertical)
                actions |= SemanticActions.ScrollUp | SemanticActions.ScrollDown;
            if (horizontal)
                actions |= SemanticActions.ScrollLeft | SemanticActions.ScrollRight;
            semantics.Actions(actions);
        }

        semantics.Properties.Flags |= SemanticFlags.ClipsChildren;
    }
}

// A lazy list is a list whose items know their place among all items, materialised or not.
public abstract partial class ListNode
{
    /// <inheritdoc/>
    protected internal override SemanticRole SemanticRoleHint => SemanticRole.List;

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        base.DescribeSemantics(semantics);
        semantics.Orientation(FlowOrientation);
    }

    /// <summary>The index of a materialised item's node in the whole list, or -1.</summary>
    internal int ItemIndexOf(Node node)
    {
        foreach (Item item in _items)
        {
            if (item.Node == node)
                return item.Index;
        }

        return -1;
    }
}
