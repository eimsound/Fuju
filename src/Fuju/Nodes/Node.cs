using System.Diagnostics;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// An element of the interface tree. A node is created once and lives as long as it is on screen;
/// updates change its properties and never rebuild it.
/// </summary>
/// <remarks>
/// <para>
/// Geometry is in logical pixels. <see cref="Position"/> is relative to the parent's top-left corner
/// and is assigned by the parent's layout; <see cref="Size"/> is the result of the last layout.
/// </para>
/// <para>
/// Changing a property marks the node as needing layout, paint, or neither, and the window it is
/// mounted in requests a frame only when something is marked. The invalidation rules are:
/// </para>
/// <list type="bullet">
/// <item>
/// A change to what a node contains or how it arranges it (text, font size, padding, gap,
/// alignment, children added, removed or moved) marks the node and its ancestors as needing layout.
/// </item>
/// <item>
/// A change to how the node sits in its parent (fixed width or height, size limits, aspect ratio,
/// grow factor, self alignment, grid cell or span, visibility) marks the node and starts the walk at
/// its parent, because the parent's arrangement depends on it.
/// </item>
/// <item>
/// A change of layout direction (<see cref="FlowDirection"/>, or the window's) lays the node out
/// again; descendants are laid out again because a change of inherited direction counts as a change
/// of constraints.
/// </item>
/// <item>
/// Scrolling a <see cref="ScrollViewNode"/> lays nothing out: it moves the content and repaints. Scrolling
/// a <see cref="ListNode"/>, or changing its source, lays out only the list when its size cannot
/// change (see <see cref="ListNode"/>); its items already measured under unchanged constraints are
/// only moved.
/// </item>
/// <item>
/// The walk stops at a <i>relayout boundary</i>: a node whose last constraints were tight, so that its
/// size cannot change whatever happens inside it. The window then lays out that subtree on its own,
/// with the same constraints and at the same position, without touching anything above it.
/// </item>
/// <item>
/// During layout a node whose constraints are unchanged and that is not marked returns its previous
/// size without visiting its subtree.
/// </item>
/// <item>
/// A change that only affects appearance (colours, border colour, state styles, corner radii, theme
/// colours, paint-time transforms and opacity) repaints without layout. A change of an inherited text
/// property lays out the text nodes that inherit it.
/// </item>
/// </list>
/// <para>
/// Painting is retained: a node whose subtree needs no paint contributes its previous frame's primitives
/// without running its paint code. What makes a node paint again is listed in <c>Node.Graphics.cs</c>.
/// </para>
/// </remarks>
public abstract partial class Node : Observable
{
    [Flags]
    private enum NodeFlags : ushort
    {
        None = 0,
        Mounted = 1 << 0,
        Hidden = 1 << 1,
        Disabled = 1 << 2,
        NeedsLayout = 1 << 3,
        HasLayout = 1 << 4,
        Fragment = 1 << 5,
        LayoutBoundary = 1 << 6,
        RightToLeft = 1 << 7,
        PaintDirty = 1 << 8,
        SubtreePaintDirty = 1 << 9,
        Exiting = 1 << 10,
        CreatedInBlock = 1 << 11,
        BlockRunEnded = 1 << 12,

        // Laid out again, or its children moved, since it last painted: its paint likely takes another shape, which a
        // patched frame does not try to write in place (Node.CollectPatch).
        LaidOut = 1 << 13,

        // Its first or last line was read (Node.FirstLine, LastLine), so its parent's layout depends on it: a change inside does not stop at
        // it as a relayout boundary. Cleared when a change passes it on; the reader sets it again when it reads anew.
        FirstLineRead = 1 << 14,

        // It or a node inside it was laid out again, or had its children moved, since it last painted: what it paints may
        // read their places and sizes. Set up the chain as SubtreePaintDirty is; see IPaintSink.BeginNode.
        SubtreeLaidOut = 1 << 15,
    }

    /// <summary>How many <c>Dynamic</c> blocks are running now; nodes created meanwhile belong to a block's run.</summary>
    internal static int DynamicBlocksRunning;

    private Node? _parent;
    private Node[]? _children;
    private int _childCount;
    private NodeFlags _flags = NodeFlags.NeedsLayout;
    private WindowHost? _host;
    private NodeExtras? _extras;
    private Point _position;
    private Size _size;
    private Constraints _constraints;
    private uint _measuredPass;

    // The last measurement was only for the size (LayoutPass.IsSizing) and left a node inside without its final layout.
    // Not a flag: those are all taken, and this fits beside them.
    private bool _isUnsettled;

    /// <summary>Creates a node.</summary>
    protected Node()
    {
        Counters.NodesCreated++;
        if (DynamicBlocksRunning != 0)
            _flags |= NodeFlags.CreatedInBlock;
    }

    /// <summary>The parent, or <see langword="null"/> for a root or a detached node.</summary>
    public Node? Parent => _parent;

    /// <summary>The children, in paint order (back to front).</summary>
    public ReadOnlySpan<Node> Children => new(_children, 0, _childCount);

    /// <summary>Whether the node is part of a window's tree.</summary>
    public bool IsMounted => (_flags & NodeFlags.Mounted) != 0;

    /// <summary>
    /// Whether the node is shown. A hidden node keeps its state and subtree but takes no space in
    /// layout, is not painted and is not hit by the pointer.
    /// </summary>
    public bool IsVisible
    {
        get => (_flags & NodeFlags.Hidden) == 0;
        set
        {
            if (value == IsVisible)
                return;
            _flags ^= NodeFlags.Hidden;
            InvalidatePlacement();
            _host?.Input.OnAvailabilityChanged(this);
            _host?.ActiveSemantics?.OnPresenceChanged(this);
        }
    }

    /// <summary>
    /// Shows or hides the node as its parent's layout decides while it lays out. Unlike <see cref="IsVisible"/> it leaves
    /// the node's layout valid: the parent has measured it, and a later change inside it, hidden or not, reaches the parent.
    /// </summary>
    internal void SetVisibleByLayout(bool visible)
    {
        if (visible == IsVisible)
            return;
        _flags ^= NodeFlags.Hidden;
        MarkPaintDirty();
        _host?.Input.OnAvailabilityChanged(this);
        _host?.ActiveSemantics?.OnPresenceChanged(this);
    }

    /// <summary>
    /// Whether the node reacts to input. A disabled node and everything inside it ignore clicks, keys
    /// and scrolling, cannot take focus (a focused node that becomes disabled loses it), and show their
    /// <c>Disabled</c> state style if they have one.
    /// </summary>
    public bool IsEnabled
    {
        get => (_flags & NodeFlags.Disabled) == 0;
        set
        {
            if (value == IsEnabled)
                return;
            _flags ^= NodeFlags.Disabled;
            InvalidateSubtreePaint(); // Descendants resolve their Disabled styles from their ancestors.
            _host?.Input.OnAvailabilityChanged(this);
            _host?.ActiveSemantics?.OnEnabledChanged(this);
        }
    }

    /// <summary>Whether the node has focus in its window: it receives key presses and typed text.</summary>
    /// <remarks>It stays <see langword="true"/> while the window itself is in the background.</remarks>
    public bool IsFocused => _host is { } host && host.Input.Focused == this;

    // Position and Size are internal so that a component's own state may be called Size or Position without
    // hiding a Node member (CS0108); applications read both through Bounds.

    /// <summary>The position relative to the parent's top-left corner, as of the last layout.</summary>
    internal Point Position => _position;

    /// <summary>The size as of the last layout.</summary>
    internal Size Size => _size;

    /// <summary>The rectangle occupied in the parent's coordinates, as of the last layout.</summary>
    /// <remarks>Its <see cref="Rect.Size"/> is the node's size and its <see cref="Rect.Origin"/> its position.</remarks>
    public Rect Bounds => new(_position, _size);

    /// <summary>
    /// Space between the node's edges and its content, in direction-relative terms: the start inset is
    /// on the left in left-to-right layout and on the right in right-to-left layout.
    /// </summary>
    public Insets ContentPadding
    {
        get => _extras?.Padding ?? default;
        set
        {
            NodeExtras extras = Extras;
            extras.OwnPadding = true;
            extras.VariantPadding = false;
            if (value == extras.Padding)
                return;
            extras.Padding = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The padding of the style a tracked <c>.Style(() =&gt; ...)</c> picked, or none: applied unless the node has
    /// padding of its own, which wins.
    /// </summary>
    internal void SetVariantPadding(Insets? padding)
    {
        if (_extras is { OwnPadding: true })
            return;
        if (padding is not { } value)
        {
            if (_extras is not { VariantPadding: true } had)
                return;
            had.VariantPadding = false;
            value = default;
        }
        else
        {
            Extras.VariantPadding = true;
        }

        if (value == _extras!.Padding)
            return;
        _extras.Padding = value;
        InvalidateLayout();
    }

    /// <summary>A fixed width, or <see cref="float.NaN"/> to size to the content. Clamped by the parent's constraints.</summary>
    public float FixedWidth
    {
        get => _extras?.Width ?? float.NaN;
        set
        {
            if (value.Equals(FixedWidth))
                return;
            Extras.Width = value;
            InvalidatePlacement();
        }
    }

    /// <summary>A fixed height, or <see cref="float.NaN"/> to size to the content. Clamped by the parent's constraints.</summary>
    public float FixedHeight
    {
        get => _extras?.Height ?? float.NaN;
        set
        {
            if (value.Equals(FixedHeight))
                return;
            Extras.Height = value;
            InvalidatePlacement();
        }
    }

    /// <summary>
    /// The share of a row's or column's free space this node takes, relative to its siblings' factors.
    /// Zero, the default, takes none.
    /// </summary>
    public float GrowFactor
    {
        get => _extras?.Grow ?? 0;
        set
        {
            if (value == GrowFactor)
                return;
            Extras.Grow = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The fill colour behind the node's content, as last set as a fixed value (a token reads as transparent).</summary>
    public Color BackgroundColor
    {
        get => _extras?.Style is { } style && (style.Local.Set & StyleProperties.Background) != 0 ? style.Local.BackgroundValue.Color : default;
        set
        {
            NodeStyle style = StyleData;
            if ((style.Local.Set & StyleProperties.Background) != 0 && style.Local.BackgroundValue.Equals(ColorValue.Of(value)))
                return;
            style.Local.SetBackground(ColorValue.Of(value));
            style.Touch();
        }
    }

    /// <summary>The colour of the border, as last set as a fixed value (a token reads as transparent).</summary>
    public Color BorderColor
    {
        get => _extras?.Style is { } style && (style.Local.Set & StyleProperties.BorderColor) != 0 ? style.Local.BorderValue.Color.Color : default;
        set
        {
            NodeStyle style = StyleData;
            if ((style.Local.Set & StyleProperties.BorderColor) != 0 && style.Local.BorderValue.StrokeToken == 0 && style.Local.BorderValue.Color.Equals(ColorValue.Of(value)))
                return;
            style.Local.SetBorder(new StrokeValue { Color = ColorValue.Of(value) });
            style.Touch();
        }
    }

    /// <summary>
    /// The border width on each side, in direction-relative terms (the start width is on the left in left-to-right
    /// layout, on the right in right-to-left layout). The border is drawn inside the node's bounds and takes no
    /// layout space.
    /// </summary>
    public Insets BorderWidths
    {
        get => _extras?.Style?.Local.BorderWidthsValue ?? default;
        set
        {
            if (value == BorderWidths && _extras?.Style is not null)
                return;
            NodeStyle style = StyleData;
            style.Local.BorderWidth(value);
            style.Touch();
        }
    }

    /// <summary>
    /// The radii of the background's and border's corners, and of the clip if the node clips, as last set as values:
    /// physical corners. Radii set in start/end terms (<see cref="RelativeCornerRadii"/>) read as they resolve in the
    /// node's direction; setting this property makes them physical.
    /// </summary>
    public CornerRadii CornerRadii
    {
        get => _extras?.Style?.Local.RadiiValue is { } value ? (value.Relative && IsRightToLeft ? RadiiValue.Mirror(value.Radii) : value.Radii) : default;
        set
        {
            NodeStyle style = StyleData;
            if ((style.Local.Set & StyleProperties.CornerRadii) != 0 && style.Local.RadiiValue.Token == 0 && !style.Local.RadiiValue.Relative && style.Local.RadiiValue.Radii == value)
                return;
            style.Local.CornerRadius(value);
            style.Touch();
        }
    }

    /// <summary>Whether descendants are confined to this node's bounds, for painting and for hit testing.</summary>
    public bool ClipsContent
    {
        get => _extras?.ClipsContent ?? false;
        set
        {
            if (value == ClipsContent)
                return;
            Extras.ClipsContent = value;
            InvalidatePaint();
        }
    }

    /// <summary>
    /// An arbitrary geometric clip applied to this node's background, border, content and descendants (leaving outer
    /// shadows and focus rings unclipped) and to pointer hit testing. <see langword="null"/> draws unclipped.
    /// </summary>
    public IShape? ClipShape
    {
        get => _extras?.ClipShape?.Shape;
        set
        {
            if (Equals(ClipShape, value))
                return;
            if (value is null && _extras?.ClipShape is null)
                return;
            (Extras.ClipShape ??= new ClipShapeState()).SetShape(this, value);
            InvalidatePaint();
        }
    }

    /// <summary>
    /// Whether the node is playing its exit animation: it has been removed from its <c>Show</c>, <c>For</c>, <c>Dynamic</c> or <c>List</c> and
    /// stays, painted but out of reach of input and focus, until the animation ends.
    /// </summary>
    public bool IsExiting => (_flags & NodeFlags.Exiting) != 0;

    internal WindowHost? Host => _host;

    /// <summary>The device pixel grid of the node's window, which its layout lies on; that of scale 1 while it has none.</summary>
    internal PixelGrid LayoutGrid => new(_host?.Scale ?? 1);

    /// <summary>
    /// Marks the node and every node under it, shown or not, as needing layout, without scheduling anything: the window's
    /// scale changed, and with it the grid every measurement was rounded to.
    /// </summary>
    internal void MarkSubtreeForLayout()
    {
        _flags |= NodeFlags.NeedsLayout;
        ReadOnlySpan<Node> children = Children;
        for (int i = 0; i < children.Length; i++)
            children[i].MarkSubtreeForLayout();
    }

    /// <summary>
    /// The window the node is in while it is mounted, null otherwise: its clock (<see cref="WindowHost.Clock"/>), theme,
    /// focus and overlays, for a node of one's own.
    /// </summary>
    public WindowHost? WindowHost => _host;

    /// <summary>Whether the node is a fragment: attached to another node without being its child (<see cref="AttachFragment"/>).</summary>
    public bool IsFragment => (_flags & NodeFlags.Fragment) != 0;

    internal bool NeedsLayout => (_flags & NodeFlags.NeedsLayout) != 0;

    /// <summary>Whether the node has been laid out and has not changed since.</summary>
    internal bool HasCurrentLayout => (_flags & (NodeFlags.NeedsLayout | NodeFlags.HasLayout)) == NodeFlags.HasLayout;

    internal Constraints LastConstraints => _constraints;

    internal Interaction? InteractionState => _extras?.Interaction;

    internal Interaction Interaction => (Extras.Interaction ??= new Interaction());

    /// <summary>The node's styling data, allocated on first use.</summary>
    internal NodeStyle StyleData => Extras.Style ??= CreateStyle();

    /// <summary>The node's styling data, if it has any.</summary>
    internal NodeStyle? StyleDataOrNull => _extras?.Style;

    /// <summary>Creates the node's styling data; a text node seeds it with its own colour.</summary>
    private protected virtual NodeStyle CreateStyle() => new(this);

    /// <summary>Whether this node and all its ancestors are enabled.</summary>
    public bool IsEffectivelyEnabled
    {
        get
        {
            for (Node? node = this; node is not null; node = node._parent)
            {
                if ((node._flags & NodeFlags.Disabled) != 0)
                    return false;
            }

            return true;
        }
    }

    /// <summary>Whether this node and all its ancestors are visible, and none is exiting: whether input can reach it.</summary>
    public bool IsEffectivelyVisible
    {
        get
        {
            for (Node? node = this; node is not null; node = node._parent)
            {
                if ((node._flags & (NodeFlags.Hidden | NodeFlags.Exiting)) != 0)
                    return false;
            }

            return true;
        }
    }

    private NodeExtras Extras => _extras ??= new NodeExtras();

    /// <summary>The bitmaps the node drew the last time it was painted into a sink, if it ever drew one there.</summary>
    internal Graphics.SinkImages? SinkImages => _extras?.SinkImages;

    /// <summary>The bitmaps the node drew the last time it was painted into a sink, created when it first draws one there.</summary>
    internal Graphics.SinkImages SinkImagesData => Extras.SinkImages ??= new Graphics.SinkImages();


    /// <summary>
    /// Gives the node focus, if it can take it: it must be mounted, focusable (see
    /// <c>.Focusable()</c>; clickable nodes are), visible and enabled. The program gives it
    /// (<see cref="FocusOrigin.Program"/>): it is shown as keyboard focus if the keyboard was used last, and scrolled into
    /// view.
    /// </summary>
    /// <returns>Whether the node has focus now.</returns>
    public bool Focus() => Focus(FocusOrigin.Program);

    /// <summary>
    /// Gives the node focus, if it can take it, from where the user's action came, which decides whether it is shown as
    /// keyboard focus and whether it is scrolled into view, as the core's own focus is: a node that takes focus as it is
    /// pressed gives <see cref="FocusOrigin.Pointer"/>, so that nothing scrolls under the pointer and no focus visual
    /// shows; a control moving focus among its parts with the arrow keys gives <see cref="FocusOrigin.Keyboard"/>.
    /// </summary>
    /// <param name="origin">Where the focus comes from.</param>
    /// <param name="preventScroll">
    /// Leave the content where it is: focus given back to an editor when a bar over it closes, where the user's place
    /// in it must not move. Focus from a pointer never scrolls.
    /// </param>
    /// <returns>Whether the node has focus now.</returns>
    public bool Focus(FocusOrigin origin, bool preventScroll = false)
    {
        if (origin > FocusOrigin.Keyboard)
            throw new ArgumentOutOfRangeException(nameof(origin));
        return _host is { } host && host.Input.Focus(this, origin, preventScroll);
    }

    // ---- Tree ----

    /// <summary>Appends a child.</summary>
    /// <exception cref="InvalidOperationException">The child already has a parent.</exception>
    protected void AddChild(Node child) => InsertChild(_childCount, child);

    /// <summary>Inserts a child at an index.</summary>
    /// <exception cref="InvalidOperationException">The child already has a parent.</exception>
    protected void InsertChild(int index, Node child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (child._parent is not null)
            throw new InvalidOperationException("The node already has a parent.");
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)_childCount, nameof(index));

        EnsureChildCapacity(_childCount + 1);
        Array.Copy(_children!, index, _children!, index + 1, _childCount - index);
        _children![index] = child;
        _childCount++;
        child._parent = this;
        Counters.TreeMutations++;
        if (IsMounted)
            child.Mount(_host!);
        InvalidateLayout();
        _host?.ActiveSemantics?.OnChildrenChanged(this);
    }

    /// <summary>Removes the child at an index, unmounting it.</summary>
    protected void RemoveChildAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_childCount, nameof(index));
        Node child = _children![index];
        Detach(child);
        _childCount--;
        Array.Copy(_children, index + 1, _children, index, _childCount - index);
        _children[_childCount] = null!;
        Counters.TreeMutations++;
        InvalidateLayout();
        _host?.ActiveSemantics?.OnChildrenChanged(this);
    }

    /// <summary>
    /// Takes the child at an index out without unmounting it, to be given to another node of the same window at once
    /// (<see cref="AdoptChild"/>): its state, its bindings and its native views go on. The caller has moved out what points
    /// into it from the way up (<see cref="WindowHost.OnSubtreeMoving"/>).
    /// </summary>
    internal void GiveUpChild(int index)
    {
        Node child = _children![index];
        child._parent = null;
        _childCount--;
        Array.Copy(_children, index + 1, _children, index, _childCount - index);
        _children[_childCount] = null!;
        Counters.TreeMutations++;
        InvalidateLayout();
        _host?.ActiveSemantics?.OnChildrenChanged(this);
    }

    /// <summary>Appends a child another node gave up (<see cref="GiveUpChild"/>), mounted or not as it is.</summary>
    internal void AdoptChild(Node child)
    {
        EnsureChildCapacity(_childCount + 1);
        _children![_childCount++] = child;
        child._parent = this;
        Counters.TreeMutations++;
        InvalidateLayout();
        _host?.ActiveSemantics?.OnChildrenChanged(this);
    }

    /// <summary>The index of a child, or -1.</summary>
    public int IndexOfChild(Node child)
    {
        for (int i = 0; i < _childCount; i++)
        {
            if (_children![i] == child)
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Replaces the children with a new sequence in one step. Every node in it must be a current
    /// child or have no parent; current children left out must already have been detached with
    /// <see cref="Detach"/>.
    /// </summary>
    public void ReplaceChildren(ReadOnlySpan<Node> children)
    {
        EnsureChildCapacity(children.Length);
        children.CopyTo(_children);
        for (int i = children.Length; i < _childCount; i++)
            _children![i] = null!;
        _childCount = children.Length;
        Counters.TreeMutations++;

        bool mounted = IsMounted;
        for (int i = 0; i < children.Length; i++)
        {
            Node child = children[i];
            if (child._parent == this)
                continue;
            Debug.Assert(child._parent is null, "A new child must not have a parent.");
            child._parent = this;
            if (mounted)
                child.Mount(_host!);
        }

        InvalidateLayout();
        _host?.ActiveSemantics?.OnChildrenChanged(this);
    }

    /// <summary>
    /// Unmounts a child and clears its parent without removing it from the child array.
    /// For use by <see cref="ReplaceChildren"/> callers and <see cref="RemoveChildAt"/>.
    /// </summary>
    public void Detach(Node child)
    {
        Debug.Assert(child._parent == this, "Not a child of this node.");
        if (child.IsMounted)
        {
            _host?.OnSubtreeRemoving(child, this);
            child.Unmount();
        }

        child._parent = null;
    }

    /// <summary>Drops every child without unmounting them; for a subtree that is being unmounted anyway.</summary>
    internal void DropChildren()
    {
        for (int i = 0; i < _childCount; i++)
        {
            _children![i]._parent = null;
            _children[i] = null!;
        }

        _childCount = 0;
    }

    private void EnsureChildCapacity(int capacity)
    {
        if (_children is null)
        {
            _children = new Node[Math.Max(capacity, 4)];
        }
        else if (_children.Length < capacity)
        {
            Array.Resize(ref _children, Math.Max(capacity, _children.Length * 2));
        }
    }

    // ---- Mounting ----

    internal void Mount(WindowHost host)
    {
        if (IsMounted)
            return;
        _flags |= NodeFlags.Mounted;
        _host = host;
        if (Slots is not null)
            Changed(ref _host);
        if (_extras?.Style is { Enter: not null } style && host.IsShowing)
            style.PendingEnter = true;
        _extras?.ClipShape?.Attach(this);
        OnMount();
        _extras?.Interaction?.Behavior?.Mounted(this, host);
        _extras?.Selection?.Mounted(this);
        for (int i = 0; i < _childCount; i++)
            _children![i].Mount(host);
        if (_extras?.Attached is { } attached)
            attached.Mount(host);
    }

    internal void Unmount()
    {
        if (!IsMounted)
            return;
        _host?.ActiveSemantics?.OnUnmounting(this);
        _extras?.Interaction?.SetHovered(this, false);
        _extras?.Attached?.Unmount();
        for (int i = 0; i < _childCount; i++)
            _children![i].Unmount();
        OnUnmount();
        _extras?.ClipShape?.Detach();
        _extras?.Style?.OnUnmount();
        _flags &= ~NodeFlags.Exiting;
        _extras?.Interaction?.Behavior?.Unmounted(this);
        _extras?.Selection?.Unmounted(this);
        if (_extras?.Interaction is { } interaction)
            interaction.IsPressed = interaction.IsKeyPressed = interaction.IsFocused = interaction.IsFocusVisible = false; // IsDragOver: the drag-and-drop behaviour clears it (DragDropBehavior.Unmounted).
        _flags &= ~(NodeFlags.Mounted | NodeFlags.LayoutBoundary | NodeFlags.FirstLineRead);

        // Its paint record numbers paintings of this window, which another window's numbers may equal: wherever the node is
        // mounted next, it paints afresh rather than replaying or retaining by a number that only matches.
        _paint = default;
        if (_extras?.SinkImages is { } images && (images.Count > 0 || images.ListedIn is not null))
        {
            images.Clear(); // The window shows nothing of the node any longer.
            _host?.OnSinkImagesReleased(this);
        }

        _host = null;
    }

    /// <summary>Called when the node becomes part of a window's tree, before its children are mounted.</summary>
    protected virtual void OnMount()
    {
    }

    /// <summary>Called when the node leaves a window's tree, after its children have been unmounted.</summary>
    protected virtual void OnUnmount()
    {
    }

    /// <summary>Marks the node as a fragment: transparent to layout, painting and hit testing.</summary>
    protected void MarkAsFragment() => _flags |= NodeFlags.Fragment;

    /// <summary>
    /// Attaches a fragment to the node: it has the node as its parent and is mounted and unmounted with it, but it is
    /// not one of its children, so it is never laid out, painted or hit. How a popup, a tooltip or a context menu
    /// belongs to the node it is declared on (<c>.Flyout(...)</c>, <c>.ToolTip(...)</c>) without being part of its content.
    /// </summary>
    /// <remarks>
    /// Attached fragments are chained: each new one is attached to the last. They live as long as the node; a fragment
    /// must not change its own layout (it is never laid out).
    /// </remarks>
    public void AttachFragment(Node fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        if (fragment._parent is not null)
            throw new InvalidOperationException("The node already has a parent.");
        if (!fragment.IsFragment)
            throw new ArgumentException("Only a fragment can be attached.", nameof(fragment));
        Node owner = this;
        while (owner._extras?.Attached is { } next)
            owner = next;
        fragment._parent = owner;
        owner.Extras.Attached = fragment;
        if (IsMounted)
            fragment.Mount(_host!);
    }

    /// <summary>The first fragment attached to the node with <see cref="AttachFragment"/>, if any.</summary>
    public Node? AttachedFragment => _extras?.Attached;

    // ---- Invalidation ----

    /// <summary>
    /// Marks the node as needing layout because what it contains or how it arranges it changed.
    /// Also repaints.
    /// </summary>
    protected void InvalidateLayout()
    {
        if ((_flags & NodeFlags.NeedsLayout) != 0)
            return;
        _flags |= NodeFlags.NeedsLayout;
        Propagate(this);
    }

    /// <summary><see cref="InvalidateLayout"/> for the framework's own code outside the node's class (a window-wide setting the node lays out from).</summary>
    internal void InvalidateLayoutFromOutside() => InvalidateLayout();

    /// <summary>Marks the node as needing paint.</summary>
    public void InvalidatePaint() => InvalidateOwnPaint();

    /// <summary>Marks the node and its parent as needing layout because how it sits in its parent changed.</summary>
    private void InvalidatePlacement()
    {
        _flags |= NodeFlags.NeedsLayout;
        Node? parent = _parent;
        if (parent is null)
        {
            _host?.ScheduleLayout(this);
            return;
        }

        if ((parent._flags & NodeFlags.NeedsLayout) != 0)
            return;
        parent._flags |= NodeFlags.NeedsLayout;
        Propagate(parent);
    }

    /// <summary>
    /// Marks the node as needing layout and has the window lay it out again on its own, with its last
    /// constraints and at its position, without visiting its ancestors. Only for a change that cannot
    /// alter the node's size or its <see cref="FirstLine"/>, such as scrolling a list whose size its constraints fix; a node that has
    /// never been laid out, or a root, is invalidated normally.
    /// </summary>
    protected internal void InvalidateOwnLayout()
    {
        if ((_flags & NodeFlags.NeedsLayout) != 0)
            return;
        if ((_flags & NodeFlags.HasLayout) == 0 || _parent is null)
        {
            InvalidateLayout();
            return;
        }

        _flags |= NodeFlags.NeedsLayout;
        _host?.ScheduleLayout(this);
    }

    /// <summary>
    /// Walks up from a node that has just been marked, to its relayout boundary. A boundary whose first line a parent
    /// read is passed: what changes inside it can move its first line without changing its size.
    /// </summary>
    private static void Propagate(Node node)
    {
        while (true)
        {
            NodeFlags flags = node._flags;
            node._flags = flags & ~NodeFlags.FirstLineRead;
            if ((flags & (NodeFlags.LayoutBoundary | NodeFlags.FirstLineRead)) == NodeFlags.LayoutBoundary || node._parent is null)
            {
                node._host?.ScheduleLayout(node);
                return;
            }

            node = node._parent;
            if ((node._flags & NodeFlags.NeedsLayout) != 0)
                return; // Already marked, so the walk from there has been done.
            node._flags |= NodeFlags.NeedsLayout;
        }
    }

    // ---- Layout ----

    /// <summary>Measures the content for the node's size, noting whether something inside was left without its final layout.</summary>
    private Size MeasureContentForSize(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        bool outside = pass.LeavesUnsettled;
        pass.LeavesUnsettled = false;
        Size content = MeasureContent(pass, constraints, padding);
        _isUnsettled = pass.LeavesUnsettled;
        pass.LeavesUnsettled |= outside;
        return content;
    }

    /// <summary>Whether the node, and all inside it, is laid out as measuring it under these constraints would.</summary>
    internal bool IsLaidOutUnder(in Constraints constraints) => HasCurrentLayout && !_isUnsettled && constraints == _constraints;

    /// <summary>
    /// Ends the layout of a node that was measured only for its size, for a container that reads a line of its text while it
    /// is itself being sized.
    /// </summary>
    private void SettleForLine()
    {
        if (!_isUnsettled || !HasCurrentLayout || _host?.LayoutPass is not { } pass)
            return;
        bool sizing = pass.IsSizing;
        bool again = pass.IsMeasuringAgain;
        pass.AllowRemeasure();
        pass.IsSizing = false;
        pass.IsMeasuringAgain = true;
        Measure(pass, _constraints);
        pass.IsSizing = sizing;
        pass.IsMeasuringAgain = again;
    }

    /// <summary>Measures the node under constraints, laying out its subtree, and returns its size.</summary>
    /// <remarks>
    /// The size is a whole number of device pixels (<see cref="LayoutPass.Grid"/>): the constraints, the node's own
    /// limits, fixed size and aspect ratio, and its padding are rounded to the nearest device pixel, and the size its
    /// content asks for is rounded up, so that a text is never given less width than it needs.
    /// The node lays out in its own direction if it sets one, else in the one the pass inherits from
    /// the parent; a change of direction counts as a change of constraints. While its content is
    /// measured the node counts as needing layout, so that changes it makes to its own children (as a
    /// lazy list does) do not walk up the tree.
    /// </remarks>
    public Size Measure(LayoutPass pass, in Constraints constraints)
    {
        CheckMeasuredOnce(pass.Id);

        NodeExtras? extras = _extras;
        bool inherited = pass.RightToLeft;
        bool rtl = ResolveRightToLeft(extras, inherited);
        if ((_flags & (NodeFlags.NeedsLayout | NodeFlags.HasLayout)) == NodeFlags.HasLayout && constraints == _constraints &&
            rtl == ((_flags & NodeFlags.RightToLeft) != 0) && (!_isUnsettled || pass.IsSizing))
        {
            if (_isUnsettled)
                pass.LeavesUnsettled = true;
            return _size;
        }

        MarkPaintDirty(); // Laid out again: its size or content may have changed.
        MarkLaidOut();
        _constraints = constraints;
        _flags = (_flags & ~NodeFlags.RightToLeft) | NodeFlags.NeedsLayout | (rtl ? NodeFlags.RightToLeft : NodeFlags.None);
        // Everything that decides the size is put on the device pixel grid: the constraints with the limits, fixed size
        // and aspect ratio applied, and the padding, to the nearest grid value; the content's size, up. The result, a
        // grid value clamped between grid values, is on the grid too.
        PixelGrid grid = pass.Grid;
        Constraints own = constraints;
        Edges padding = default;
        if (extras is not null)
        {
            own = ApplySizing(extras, own);
            padding = grid.Round(extras.Padding.Resolve(rtl));
        }

        own = grid.Round(own);
        pass.RightToLeft = rtl;
        _isUnsettled = false;
        Size content = pass.IsSizing
            ? MeasureContentForSize(pass, own.Deflate(padding), padding)
            : MeasureContent(pass, own.Deflate(padding), padding);
        pass.RightToLeft = inherited;
        Size size = own.Constrain(grid.RoundUp(new Size(content.Width + padding.Horizontal, content.Height + padding.Vertical)));
        _size = size;
        _host?.ActiveSemantics?.OnMeasured(this);

        // A size its container took from its content does not make a node a boundary (LayoutPass.IsMeasuringAgain).
        bool boundary = own.IsTight && !IsFragment && (!pass.IsMeasuringAgain || (_flags & NodeFlags.LayoutBoundary) != 0);
        _flags = (_flags & ~(NodeFlags.NeedsLayout | NodeFlags.LayoutBoundary)) | NodeFlags.HasLayout;
        if (boundary)
            _flags |= NodeFlags.LayoutBoundary;
        return size;
    }

    /// <summary>
    /// Measures and places the content inside the padding. The default overlays the children at the
    /// content's start-top corner, giving each the same constraints, which makes a single-child node
    /// transparent.
    /// </summary>
    /// <param name="pass">The layout pass.</param>
    /// <param name="constraints">The constraints for the content, already reduced by the padding.</param>
    /// <param name="padding">The padding, for offsetting what is placed.</param>
    /// <returns>The size of the content, without padding.</returns>
    protected internal virtual Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        int start = pass.Gather(this, out int count);
        try
        {
            float width = constraints.MinWidth;
            float height = constraints.MinHeight;
            for (int i = 0; i < count; i++)
            {
                Node child = pass.ChildAt(start + i);
                Size size = child.Measure(pass, constraints);
                child.SetPosition(new Point(padding.Left, padding.Top));
                width = MathF.Max(width, size.Width);
                height = MathF.Max(height, size.Height);
            }

            if (pass.RightToLeft)
                pass.Mirror(start, count, padding.Left, width);
            return new Size(width, height);
        }
        finally
        {
            pass.Release(start);
        }
    }

    /// <summary>
    /// Sets the node's position relative to its parent's top-left corner, rounded to the nearest device pixel of its
    /// window (<see cref="PixelGrid.Round(Point)"/>), so that what the node paints is the same wherever it is placed.
    /// </summary>
    /// <remarks>
    /// A move marks the parent's paint: the parent's recorded range holds the node where it was, so it must not be
    /// replayed as it is. The node's own range can still replay, moved. A parent that places its children in its own
    /// layout is marked already; this covers a node that positions nodes deeper down (the text editor's chunks inside
    /// its viewport).
    /// </remarks>
    public void SetPosition(Point position)
    {
        position = LayoutGrid.Round(position);
        if (position == _position)
            return;
        _position = position;
        if (_parent is { } parent)
        {
            if ((parent._flags & NodeFlags.PaintDirty) == 0)
                parent.MarkPaintDirty();
            parent.MarkLaidOut();
        }
    }

    /// <summary>Records that a fragment was passed through by its layout parent.</summary>
    internal void ClearFragmentLayout(Size parentSize, bool rightToLeft)
    {
        MarkPaintDirty();
        MarkLaidOut();
        _flags = (_flags & ~(NodeFlags.NeedsLayout | NodeFlags.RightToLeft)) | NodeFlags.HasLayout |
            (rightToLeft ? NodeFlags.RightToLeft : NodeFlags.None);
        _position = default;
        _size = parentSize;
    }

    /// <summary>
    /// Records that the node was laid out again or its children moved, and, in a window that paints into a sink, that its
    /// ancestors hold such a node. The walk up stops at the first ancestor already marked, whose own ancestors are marked
    /// too. Only a sink reads the mark (<see cref="PaintsAnew"/>), so a scene window does not walk; a node laid out before
    /// its window has a sink is painted first in a full frame, which tells the sink that everything changed.
    /// </summary>
    private void MarkLaidOut()
    {
        if (_host is not { UsesPaintSink: true })
        {
            _flags |= NodeFlags.LaidOut;
            return;
        }

        _flags |= NodeFlags.LaidOut | NodeFlags.SubtreeLaidOut;
        for (Node? node = _parent; node is not null; node = node._parent)
        {
            if ((node._flags & NodeFlags.SubtreeLaidOut) != 0)
                return;
            node._flags |= NodeFlags.SubtreeLaidOut;
        }
    }

    [Conditional("DEBUG")]
    private void CheckMeasuredOnce(uint pass)
    {
        if (_measuredPass == pass)
            throw new InvalidOperationException(
                "A node was measured twice in one layout pass. A container must measure each child at most once.");
        _measuredPass = pass;
    }

    // ---- Painting ----

    /// <summary>
    /// The marks that say the node's own paint may differ from its last painting: its paint was marked, or it or a node
    /// inside it was laid out again, whose places and sizes its paint may read. A node painted only because something inside
    /// it changed has neither (see <see cref="IPaintSink.BeginNode"/>).
    /// </summary>
    private const NodeFlags PaintsAnew = NodeFlags.PaintDirty | NodeFlags.SubtreeLaidOut;

    internal void PaintTree(PaintContext context)
    {
        if ((_flags & NodeFlags.Hidden) != 0)
            return;

        // Entered and left by saving the state, not by translating back, which would not return to it exactly. What it
        // leaves is what it found, to the bit, so the state's number comes back too (PaintContext.NoteEntry).
        ulong epoch = context.Epoch;
        context.NoteEntry(this, ref _paint, _position);
        PaintContext.TransformState outside = context.Enter(_position);
        NodeExtras? extras = _extras;
        if (extras?.Style is null && (_flags & NodeFlags.Disabled) == 0)
        {
            // The common case: nothing to resolve and nothing inherited changes here.
            if ((_flags & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty)) != 0 || !context.TryReplay(this, ref _paint, _position))
            {
                context.BeginRecord(this, ref _paint, _position, (_flags & PaintsAnew) != 0);
                _flags &= ~(NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty | NodeFlags.LaidOut | NodeFlags.SubtreeLaidOut);
                PaintPlain(context, extras);
                context.EndRecord(ref _paint);
            }
        }
        else
        {
            PaintStyledTree(context, extras);
        }

        context.PopTransform(outside);
        context.RestoreEpoch(epoch);
    }

    /// <summary>Paints the content and the children of a node without styling data, translated to the node.</summary>
    private void PaintPlain(PaintContext context, NodeExtras? extras)
    {
        bool shapeClipped = false;
        if (extras?.ClipShape is { Shape: not null } clipState)
        {
            ShapeOutline outline = clipState.ResolveForPaint(_size, IsRightToLeft);
            shapeClipped = context.PushClipOutline(in outline, clipState.Builder);
            if (!shapeClipped)
                return;
        }

        bool clipped = false;
        if (extras is { ClipsContent: true })
        {
            clipped = context.PushClip(ContentClip, default);
            if (!clipped)
            {
                if (shapeClipped)
                    context.PopClip();
                return;
            }
        }

        PaintContent(context);
        if (_childCount > 0)
            PaintChildren(context);
        if (clipped)
            context.PopClip();
        if (shapeClipped)
            context.PopClip();
    }

    /// <summary>
    /// Paints, or replays, a node that is disabled or has styling data: resolves its style, applies its paint-time
    /// transform and passes on what it inherits.
    /// </summary>
    /// <remarks>
    /// The transform is applied before the node's paint is recorded, so the record's position includes the
    /// translation and a replayed range moves with it; into a sink it is part of the node's own commands, so that a
    /// retained node keeps it and its parent's commands do not change with it. What the node passes to its subtree (theme, foreground,
    /// disabled, scale) is compared with what it passed when it last painted; a difference marks the whole subtree
    /// as needing paint, since descendants' recorded ranges were painted under the old values.
    /// </remarks>
    private void PaintStyledTree(PaintContext context, NodeExtras? extras)
    {
        NodeStyle? style = extras?.Style;
        PaintEnvironment environment = _host!.PaintEnvironment;
        PaintEnvironment.Saved saved = environment.Save();
        if ((_flags & NodeFlags.Disabled) != 0)
            environment.DisabledDepth++;

        bool dirty = (_flags & (NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty)) != 0;
        bool anew = (_flags & PaintsAnew) != 0;
        PaintContext.TransformState transform = default;
        bool transformed = false;
        bool sinkTransform = false;
        float paintedX = 0, paintedY = 0, paintedScale = 1, shownX = 0, shownY = 0, shownScale = 1, pivotX = 0, pivotY = 0;
        AffineTransform paintedMap = default, shownMap = default;
        bool general = false;
        Point position = _position;
        if (style is not null)
        {
            if (style.HasThemeOverride)
                environment.Theme = style.ThemeFor(environment.Theme);
            ref readonly ResolvedStyle r = ref style.Prepare(environment.Theme, environment.DisabledDepth > 0);
            if (r.HasForeground)
            {
                environment.Foreground = r.Foreground;
                environment.HasForeground = true;
            }

            // Painted at the transform's target, which a running transition ends at, and shown at its current value: the
            // renderer draws what the subtree painted moved, scaled and turned, and the subtree replays while it animates. A
            // translation with one scale is painted at that scale; any other map is painted upright and drawn through it.
            ref readonly ResolvedStyle target = ref style.Target;
            bool transforms = r.HasTransform || target.HasTransform;
            general = transforms && !(r.IsScaleTranslate && target.IsScaleTranslate);
            float rasterScale;
            if (general)
            {
                paintedMap = target.MapIn(_size, keepZeroScale: false);
                shownMap = r.MapIn(_size, keepZeroScale: false);
                rasterScale = PaintContext.PaintedScaleOf(paintedMap);
            }
            else
            {
                rasterScale = target.ScaleX > 0 ? target.ScaleX : 1;
                (pivotX, pivotY) = (r.Origin.X * _size.Width, r.Origin.Y * _size.Height);
                (paintedX, paintedY, paintedScale) = (target.Translation.X, target.Translation.Y, rasterScale);
                (shownX, shownY, shownScale) = (r.Translation.X, r.Translation.Y, MathF.Max(r.ScaleX, 1e-6f));
            }

            if (transforms && context.PaintsIntoSink)
            {
                sinkTransform = true; // Pushed inside the node's own commands, once it begins (below).
            }
            else if (transforms)
            {
                Point origin = context.Origin;
                transform = general
                    ? context.PushTransform(paintedMap, shownMap)
                    : context.PushTransform(paintedX, paintedY, paintedScale, pivotX, pivotY, shownX, shownY, shownScale);
                transformed = true;
                Point moved = context.Origin;
                position = new Point(position.X + moved.X - origin.X, position.Y + moved.Y - origin.Y);
            }

            if (_host.ActiveSemantics is { } semantics && (r.HasTransform || semantics.HasTransformedNodes))
                semantics.OnTransformPainted(this, r.HasTransform ? r.MapIn(_size, keepZeroScale: true) : AffineTransform.Identity);

            // Prepare found a change nothing marked (a safety net), or the subtree inherits something else now.
            if (style.TakePaintChange(environment.Theme, environment.Foreground, environment.HasForeground, environment.DisabledDepth > 0, rasterScale, out bool subtree))
                dirty = anew = true;
            if (subtree)
                MarkDescendantsPaintDirty();
        }

        if (dirty || !context.TryReplay(this, ref _paint, position))
        {
            context.BeginRecord(this, ref _paint, position, anew);
            _flags &= ~(NodeFlags.PaintDirty | NodeFlags.SubtreePaintDirty | NodeFlags.LaidOut | NodeFlags.SubtreeLaidOut);
            PaintContext.TransformState inside = !sinkTransform ? default
                : general ? context.PushTransform(paintedMap, shownMap)
                : context.PushTransform(paintedX, paintedY, paintedScale, pivotX, pivotY, shownX, shownY, shownScale);
            PaintStyled(context, extras, style);
            if (sinkTransform)
                context.PopTransform(inside);
            context.EndRecord(ref _paint);
        }

        if (transformed)
            context.PopTransform(transform);
        environment.Restore(saved);
    }

    /// <summary>Paints the decoration, layer, content, children and ring of a styled or disabled node.</summary>
    /// <remarks>
    /// An opacity below one composites the whole node (shadow, decoration, content, children and ring) through one
    /// unbounded layer.
    /// </remarks>
    private void PaintStyled(PaintContext context, NodeExtras? extras, NodeStyle? style)
    {
        bool layered = false;
        CornerRadii radii = default;
        Rect frame = default;
        Edges deferredBorderWidths = default;
        bool deferBorder = false;
        if (style is not null)
        {
            ref readonly ResolvedStyle r = ref style.Current;
            if (r.Opacity <= 0)
                return; // Fully transparent: nothing to draw, not even a layer.
            radii = r.RadiiFor(IsRightToLeft);
            frame = FrameBounds;
            layered = PushLayer(context, r.Opacity);
            context.Translate(frame.X, frame.Y);
            StylePainter.PaintShadows(context, frame.Size, in r, 1, radii);
            context.Translate(-frame.X, -frame.Y);
        }

        bool shapeClipped = false;
        bool canPaintBody = true;
        if (extras?.ClipShape is { Shape: not null } clipState)
        {
            ShapeOutline outline = clipState.ResolveForPaint(_size, IsRightToLeft);
            shapeClipped = context.PushClipOutline(in outline, clipState.Builder);
            canPaintBody = shapeClipped;
        }

        if (canPaintBody)
        {
            if (style is not null)
            {
                ref readonly ResolvedStyle r = ref style.Current;
                context.Translate(frame.X, frame.Y);
                deferBorder = extras is { ClipsContent: true } &&
                              frame == new Rect(0, 0, _size.Width, _size.Height) &&
                              StylePainter.HasVisibleBorder(in r, IsRightToLeft, out deferredBorderWidths);
                if (_host!.MaterialNode == this)
                {
                    // A system material is shown behind this node instead of its background (WindowHost.Material).
                    ResolvedStyle behind = r;
                    behind.Background = _host.MaterialFill;
                    if (deferBorder)
                        StylePainter.PaintBackground(context, frame.Size, in behind, deferredBorderWidths, radii);
                    else
                        StylePainter.PaintDecoration(context, frame.Size, in behind, IsRightToLeft, radii);
                }
                else if (deferBorder)
                {
                    StylePainter.PaintBackground(context, frame.Size, in r, deferredBorderWidths, radii);
                }
                else
                {
                    StylePainter.PaintDecoration(context, frame.Size, in r, IsRightToLeft, radii);
                }

                context.Translate(-frame.X, -frame.Y);
            }

            bool clipped = false;
            bool visible = true;
            if (extras is { ClipsContent: true })
            {
                Rect clipBounds = ContentClip;
                CornerRadii clipRadii = radii;
                if (clipBounds != new Rect(0, 0, _size.Width, _size.Height))
                    clipRadii = default; // Wider than the node: its corners do not round it.
                else if (deferBorder && style!.Current.InsideBorder)
                    StylePainter.DeflateInsideBorder(clipBounds, deferredBorderWidths, radii, out clipBounds, out clipRadii);
                visible = context.PushClip(clipBounds, clipRadii);
                clipped = visible;
            }

            if (visible)
            {
                PaintContent(context);
                if (_childCount > 0)
                    PaintChildren(context);
            }

            if (clipped)
                context.PopClip();
            if (deferBorder)
            {
                context.Translate(frame.X, frame.Y);
                StylePainter.PaintBorder(context, frame.Size, in style!.Current, deferredBorderWidths, radii);
                context.Translate(-frame.X, -frame.Y);
            }
        }

        if (shapeClipped)
            context.PopClip();
        if (style is not null && style.Current.HasRing)
        {
            Rect ringFrame = FrameBounds;
            context.Translate(ringFrame.X, ringFrame.Y);
            StylePainter.PaintRing(context, ringFrame.Size, radii, in style.Current.Ring, 1);
            context.Translate(-ringFrame.X, -ringFrame.Y);
        }

        if (layered)
            context.PopLayer();
    }

    /// <summary>
    /// Where the node's style draws its frame (shadow, background, border, focus ring): its whole bounds, except in a
    /// control that puts something outside its frame, as a text box puts its header above it.
    /// </summary>
    protected internal virtual Rect FrameBounds => new(0, 0, _size.Width, _size.Height);

    /// <summary>
    /// The part of the node that is its frame, relative to the node, as last laid out: a text box's box without its header,
    /// description and validation message, and the whole node where it has no such bands. For placing a part beside it.
    /// </summary>
    public Rect FrameArea => FrameBounds;

    /// <summary>
    /// The rectangle a node that clips its content (<see cref="ClipsContent"/>) confines its descendants' painting to:
    /// its bounds, unless a scroller leaves room around them for its content's shadows. Hit testing keeps to the bounds.
    /// </summary>
    private protected virtual Rect ContentClip => new(0, 0, _size.Width, _size.Height);

    /// <summary>
    /// Marks every node inside this one as needing paint, without marking ancestors: for use while this node
    /// paints, when its own flags have been handled and its descendants are about to be visited.
    /// </summary>
    internal void MarkDescendantsPaintDirty()
    {
        for (int i = 0; i < _childCount; i++)
        {
            Node child = _children![i];
            child._flags |= NodeFlags.PaintDirty;
            child.MarkDescendantsPaintDirty();
        }
    }

    /// <summary>Paints the node's children in back-to-front order.</summary>
    protected internal virtual void PaintChildren(PaintContext context)
    {
        for (int i = 0; i < _childCount; i++)
            _children![i].PaintTree(context);
    }

    /// <summary>
    /// Paints the node's own content, between its decoration and its children. Coordinates are
    /// relative to the node's top-left corner, in logical pixels.
    /// </summary>
    protected virtual void PaintContent(PaintContext context)
    {
    }

    // ---- Styling ----

    /// <summary>
    /// The theme in effect at this node: the nearest <c>.Theme(...)</c> above it applied to the theme its tree inherits,
    /// which is its window's, or for an overlay shown from a node, that node's (<see cref="WindowHost.ShowOverlay(Node, bool, Node?)"/>).
    /// What the node and its subtree paint with; a node outside a window has the light theme. Read it where code needs a
    /// token's value outside painting: <c>node.EffectiveTheme.Get(token)</c>.
    /// </summary>
    public Theme EffectiveTheme => ThemeAt();

    /// <summary>The theme in effect at this node: the nearest override above it applied to its window's theme.</summary>
    internal Theme ThemeAt()
    {
        Theme inherited = _parent is { } parent ? parent.ThemeAt() : RootTheme();
        return _extras?.Style is { HasThemeOverride: true } style ? style.ThemeFor(inherited) : inherited;
    }

    /// <summary>What a tree's root inherits: the theme at the node an overlay was shown from, else the window's.</summary>
    internal Theme RootTheme()
    {
        if (_extras is { Origin: { } origin } extras)
        {
            if (origin.IsMounted && origin._host == _host)
                return extras.OriginTheme = origin.ThemeAt();
            if (extras.OriginTheme is { } last)
                return last;
        }

        return _host?.Theme ?? AppTheme.Light;
    }

    /// <summary>Sets or clears the node an overlay's root was shown from; returns whether it had one.</summary>
    internal bool SetOrigin(Node? origin)
    {
        bool had = _extras?.Origin is not null;
        if (origin is null && !had)
            return false;
        NodeExtras extras = Extras;
        extras.Origin = origin;
        extras.OriginTheme = null;
        return had;
    }

    /// <summary>The node an overlay's root was shown from, while it is in the same window; see <see cref="NodeExtras.Origin"/>.</summary>
    internal Node? LiveOrigin => _extras?.Origin is { IsMounted: true } origin && origin._host == _host ? origin : null;

    /// <summary>Whether this overlay's root passes on the text settings at its origin too, as if it were placed there.</summary>
    internal bool InheritsTextFromOrigin
    {
        get => _extras is { InheritsTextFromOrigin: true };
        set => Extras.InheritsTextFromOrigin = value;
    }

    /// <summary>The node text settings are inherited from: the parent, or for a root with <see cref="InheritsTextFromOrigin"/> its origin.</summary>
    internal Node? TextParent => _parent ?? (InheritsTextFromOrigin ? LiveOrigin : null);

    /// <summary>
    /// The language of text at this node: the nearest <c>.Language(...)</c> of the node or an ancestor, else its window's
    /// (<see cref="Window.Language"/>, or for a popup the language where it is declared).
    /// </summary>
    internal string? LanguageAt()
    {
        for (Node? node = this; node is not null; node = node._parent ?? node.LiveOrigin)
        {
            if (node._extras?.Style is { } style && (style.Local.Set & StyleProperties.Language) != 0 && style.Local.LanguageValue is { } stated)
                return stated;
            if (node._extras?.Locale is { } locale)
                return locale.Language;
        }

        return _host?.Language;
    }

    /// <summary>What the node paints now, resolved without starting transitions; for tests and diagnostics.</summary>
    internal ResolvedStyle PeekStyle() =>
        _extras?.Style?.Peek(ThemeAt(), !IsEffectivelyEnabled) ?? ResolvedStyle.Initial;

    /// <summary>
    /// Called when an inherited text property (font, size, weight, line height, text style) or the theme of this
    /// subtree changed: every text node inside that does not set the property itself is laid out again.
    /// </summary>
    internal void InvalidateInheritedText()
    {
        if (!IsMounted)
            return;
        InvalidateInheritedTextTree();
        if (Typography.TextLanguage.Resolver is not null)
            _host!.ActiveSemantics?.OnLanguageChanged(this);
        _host!.OnSubtreeInheritedChanged(this, text: true);
    }

    private void InvalidateInheritedTextTree()
    {
        OnInheritedTextChanged();
        for (int i = 0; i < _childCount; i++)
            _children![i].InvalidateInheritedTextTree();
    }

    /// <summary>
    /// Called on a mounted node when an inherited text property (the family, size, weight, slant, line height, letter
    /// spacing, features, axes, a text style, the language), the theme or the system's text scale changed around it.
    /// Text nodes drop what they resolved and lay out again; a node that lays out text of its own with
    /// <see cref="ResolveInheritedFont"/> does the same.
    /// </summary>
    protected internal virtual void OnInheritedTextChanged()
    {
    }

    /// <summary>
    /// The font text drawn by this node inherits: what a text node here, with no font modifiers of its own, is drawn in.
    /// For a node that lays out its own text (an editor on <see cref="Typography.TextLayout"/>): resolve it when laying
    /// out, keep it, and resolve it again after <see cref="OnInheritedTextChanged"/>.
    /// </summary>
    /// <param name="textSystem">The text system of the window the text is shown in (<see cref="LayoutPass.TextSystem"/>, <see cref="WindowHost.TextSystem"/>).</param>
    /// <returns>The font, its size, line height, features, letter spacing and language, resolved.</returns>
    public Typography.InheritedFont ResolveInheritedFont(Typography.ITextSystem textSystem)
    {
        ArgumentNullException.ThrowIfNull(textSystem);
        return Typography.TextFonts.Resolve(this, textSystem);
    }

    /// <summary>
    /// Starts the node's exit animation, if it has one, on its way out of its parent: it is marked exiting (out of
    /// reach of input and focus) and <paramref name="done"/> is called when the animation ends.
    /// </summary>
    /// <returns>Whether an exit animation started; if not, the caller removes the node at once.</returns>
    internal bool TryBeginExit(Action<Node> done)
    {
        if (_extras?.Style is not { Exit: not null } || _host is not { } host || !host.IsShowing || _parent is null)
            return false;
        host.OnSubtreeRemoving(this, _parent);
        return StartExit(host, done);
    }

    /// <summary>
    /// <see cref="TryBeginExit"/> for a node without a parent, an overlay's root, once the host has taken focus, hover
    /// and capture out of it.
    /// </summary>
    internal bool TryBeginRootExit(Action<Node> done) =>
        _extras?.Style is { Exit: not null } && _host is { IsShowing: true } host && StartExit(host, done);

    private bool StartExit(WindowHost host, Action<Node> done)
    {
        NodeStyle style = _extras!.Style!;
        _flags |= NodeFlags.Exiting;
        host.ActiveSemantics?.OnPresenceChanged(this);
        if (!style.BeginExit(ThemeAt(), done))
        {
            _flags &= ~NodeFlags.Exiting;
            return false;
        }

        return true;
    }

    // ---- Hit testing ----

    /// <summary>
    /// Finds the deepest node under a point given in the parent's coordinates, searching children in
    /// reverse paint order and honouring visibility, clips and transforms as they are shown: a node is hit where it is
    /// drawn, and one its transform flattens is not hit.
    /// </summary>
    internal Node? HitTest(float x, float y)
    {
        if ((_flags & (NodeFlags.Hidden | NodeFlags.Exiting)) != 0)
            return null;

        float lx = x - _position.X;
        float ly = y - _position.Y;
        if (_extras?.Style is { Current.HasTransform: true } style)
        {
            if (!style.Current.MapIn(_size, keepZeroScale: true).TryInvert(out AffineTransform inverse))
                return null;
            Point local = inverse.Map(new Point(lx, ly));
            (lx, ly) = (local.X, local.Y);
        }

        bool inside = lx >= 0 && ly >= 0 && lx < _size.Width && ly < _size.Height;
        if (!inside && (_extras?.ClipsContent ?? false))
            return null;
        if (_extras?.ClipShape is { Shape: not null } clipState && !clipState.Contains(new Point(lx, ly), _size, IsRightToLeft))
            return null;

        if (_childCount > 0 && HitTestChildren(lx, ly) is { } hit)
            return hit;

        return inside && !IsFragment && HitsContent(lx, ly) ? this : null;
    }

    /// <summary>Finds the deepest child under a point in the node's own coordinates, in reverse paint order.</summary>
    protected internal virtual Node? HitTestChildren(float lx, float ly)
    {
        for (int i = _childCount - 1; i >= 0; i--)
        {
            if (_children![i].HitTest(lx, ly) is { } hit)
                return hit;
        }

        return null;
    }

    /// <summary>
    /// Whether a point inside the node's bounds, in its own coordinates, hits the node itself: a link that wraps over
    /// two lines covers only its text, and a layer that only draws is never hit. Children are tested regardless.
    /// </summary>
    protected internal virtual bool HitsContent(float x, float y) => true;

    /// <summary>Whether this node is <paramref name="node"/> or one of its ancestors.</summary>
    public bool IsAncestorOrSelf(Node? node)
    {
        for (; node is not null; node = node._parent)
        {
            if (node == this)
                return true;
        }

        return false;
    }
}
