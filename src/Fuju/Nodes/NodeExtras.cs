using Fuju.Input;
using Fuju.Styling;

namespace Fuju;

/// <summary>
/// Per-node data most nodes do not use, allocated on first use. Leaf text nodes usually have none.
/// </summary>
internal sealed class NodeExtras
{
    public Insets Padding;

    /// <summary>Whether <see cref="Padding"/> was set by the node's own modifiers or shared style, not by a picked style.</summary>
    public bool OwnPadding;

    /// <summary>Whether <see cref="Padding"/> came from the style a tracked <c>.Style(() =&gt; ...)</c> picked.</summary>
    public bool VariantPadding;
    public float Width = float.NaN;
    public float Height = float.NaN;
    public float Grow;
    public LayoutExtras? Layout;
    public bool ClipsContent;

    /// <summary>Visual properties, theme override and transitions; see <see cref="NodeStyle"/>.</summary>
    public NodeStyle? Style;

    public Interaction? Interaction;

    /// <summary>See <see cref="Node.TestIdentifier"/>.</summary>
    public string? TestIdentifier;

    /// <summary>What the node is to the system in a custom title bar; see <c>.WindowDrag()</c> and <c>.WindowButton(...)</c>.</summary>
    public FrameHit FrameRegion;

    /// <summary>What the application said with the accessibility modifiers; see <see cref="Accessibility.NodeSemantics"/>.</summary>
    public Accessibility.NodeSemantics? Semantics;

    /// <summary>The node's element in the semantic tree, while an assistive technology is attached and the node is exposed.</summary>
    public Accessibility.SemanticRecord? SemanticRecord;

    /// <summary>See <see cref="Node.SemanticStandIn"/>.</summary>
    public Node? SemanticStandIn;

    /// <summary>The node whose <see cref="Node.SemanticStandIn"/> this node is, if any.</summary>
    public Node? StandsInFor;

    /// <summary>A fragment attached to the node (a popup it declares); see <see cref="Node.AttachFragment"/>.</summary>
    public Node? Attached;

    /// <summary>The values the node provides to its subtree, newest first; see <see cref="ContextKey{T}"/>.</summary>
    public Provision? Provisions;

    // Only a node providing the locale sets this fallback for text and direction.
    public UiLocale? Locale;

    /// <summary>What the node is to text selection (an area, an excluded subtree, a participant); see <see cref="SelectionMarker"/>.</summary>
    public SelectionMarker? Selection;

    /// <summary>The bitmaps the node drew the last time it was painted into a sink; see <see cref="Graphics.SinkImages"/>.</summary>
    public Graphics.SinkImages? SinkImages;

    /// <summary>
    /// For an overlay's root, the node it was shown from: the root inherits its theme, language, direction and provided
    /// values there instead of from the window; see <see cref="WindowHost.ShowOverlay(Node, bool, Node?)"/>.
    /// </summary>
    public Node? Origin;

    /// <summary>The theme <see cref="Origin"/> last gave, kept for when it leaves the tree before the overlay does.</summary>
    public Theming.Theme? OriginTheme;

    /// <summary>See <see cref="Node.InheritsTextFromOrigin"/>.</summary>
    public bool InheritsTextFromOrigin;

    /// <summary>Custom clip shape, reusable contour builder and dependency tracker for <see cref="Node.ClipShape"/>.</summary>
    public ClipShapeState? ClipShape;
}

/// <summary>Per-node state for <see cref="Node.ClipShape"/>: lazy path builder, cached outline for hit testing and reactive tracking.</summary>
internal sealed class ClipShapeState
{
    private Node? _node;
    private ClipTracker? _tracker;
    public IShape? Shape;
    public PathBuilder? Builder;
    public ShapeOutline LastOutline;
    public Size LastSize;
    public bool LastRtl;
    public bool HasLastOutline;

    public void Attach(Node node)
    {
        _node = node;
        if (Shape is not null)
            EnsureTracker(node);
    }

    public void Detach()
    {
        _tracker?.Dispose();
        _tracker = null;
        _node = null;
    }

    public void SetShape(Node node, IShape? shape)
    {
        Shape = shape;
        HasLastOutline = false;
        if (shape is null)
        {
            _tracker?.Dispose();
            _tracker = null;
        }
        else if (node.IsMounted)
        {
            _node ??= node;
            EnsureTracker(node);
        }
    }

    public ShapeOutline ResolveForPaint(Size size, bool rightToLeft)
    {
        if (Shape is not { } shape)
        {
            HasLastOutline = false;
            return LastOutline = ShapeOutline.Empty;
        }

        PathBuilder builder = (Builder ??= new PathBuilder()).Clear();
        ShapeOutline outline = _tracker is { IsDisposed: false } tracker
            ? tracker.Evaluate(shape, size, rightToLeft, builder)
            : shape.Outline(size, rightToLeft, builder);
        LastSize = size;
        LastRtl = rightToLeft;
        LastOutline = outline;
        HasLastOutline = true;
        return outline;
    }

    public bool Contains(Point point, Size size, bool rightToLeft)
    {
        if (Shape is not { } shape)
            return true;
        if (!HasLastOutline || LastSize != size || LastRtl != rightToLeft)
        {
            PathBuilder builder = (Builder ??= new PathBuilder()).Clear();
            LastOutline = shape.Outline(size, rightToLeft, builder);
            LastSize = size;
            LastRtl = rightToLeft;
            HasLastOutline = true;
        }

        return LastOutline.Contains(point, Builder);
    }

    private void EnsureTracker(Node node)
    {
        if (_tracker is { IsDisposed: false })
            return;
        if (node.Host is { } host)
            _tracker = host.RootScope.Run(() => new ClipTracker(node, this));
    }

    private void OnDependencyChanged()
    {
        HasLastOutline = false;
        _node?.InvalidatePaint();
    }

    private sealed class ClipTracker(Node node, ClipShapeState owner) : Computation
    {
        private bool _evaluating;
        private IShape _shape = null!;
        private Size _size;
        private bool _rtl;
        private PathBuilder _builder = null!;
        private ShapeOutline _result;

        public ShapeOutline Evaluate(IShape shape, Size size, bool rtl, PathBuilder builder)
        {
            _shape = shape;
            _size = size;
            _rtl = rtl;
            _builder = builder;
            _evaluating = true;
            try
            {
                Run();
                return _result;
            }
            finally
            {
                _evaluating = false;
                _shape = null!;
                _builder = null!;
            }
        }

        private protected override void Execute()
        {
            if (_evaluating)
            {
                _result = _shape.Outline(_size, _rtl, _builder);
            }
            else if (node.IsMounted)
            {
                owner.OnDependencyChanged();
            }
        }
    }
}

/// <summary>A node's input behaviour, state styles and current interaction state.</summary>
internal sealed class Interaction
{
    public Action? Click;

    /// <summary>The scope the node's handlers run in (see <see cref="Handlers"/>): the one current when this was created.</summary>
    public readonly Scope? HandlerScope = Scope.Current;

    /// <summary>
    /// Whether <c>Enter</c> clicks the node when it has focus; <c>Space</c> always does. WinUI's checkbox, radio
    /// button and toggle switch take only <c>Space</c>.
    /// </summary>
    public bool EnterClicks = true;

    // State layers (see NodeStyle for how they combine). The window and the input code repaint on a state change
    // only when the layer for that state exists.
    public Style? Hover;
    public Style? Pressed;
    public Style? Disabled;
    public Style? Focused;
    public Style? FocusVisible;
    public Style? DragOver;
    public bool IsHovered;
    public bool IsPressed;

    /// <summary>Pressed through the keyboard (<c>Space</c> or <c>Enter</c> held on a clickable node).</summary>
    public bool IsKeyPressed;

    /// <summary>The node has focus and its window has keyboard focus; drives the <c>Focused</c> style.</summary>
    public bool IsFocused;

    /// <summary><see cref="IsFocused"/>, and focus arrived by keyboard; drives the <c>FocusVisible</c> style.</summary>
    public bool IsFocusVisible;

    /// <summary>A compatible drag is over the node, which is its drop target; drives the <c>DragOver</c> style.</summary>
    public bool IsDragOver;

    /// <summary>Keyboard, scroll, focus and cursor behaviour, allocated on first use.</summary>
    public NodeInput? Input;

    /// <summary>A behaviour that follows the node into and out of its window (drag and drop), allocated on first use.</summary>
    public NodeBehavior? Behavior;

    /// <summary>
    /// The node whose interaction state this node's state styles follow instead of its own (see
    /// <c>.InteractionStateFrom(...)</c>): a part of a control, such as a checkbox's box, that shows the
    /// control's hover and press.
    /// </summary>
    public Node? StateSource;

    /// <summary>The nodes whose state styles follow this node's interaction state.</summary>
    public Node[]? Followers;

    public int FollowerCount;

    /// <summary>A behaviour that follows the pointer during a press that started on the node, such as dragging.</summary>
    public IPointerTracker? Tracker;

    /// <summary>
    /// What a control built on the node is, for accessibility and tests: the behaviour object a control's
    /// modifier attached (a checkable, a value range, a selection item). Set by the behaviour modifiers; a later one
    /// replaces an earlier one.
    /// </summary>
    public object? Semantics;

    /// <summary>
    /// What else describes the node beside <see cref="Semantics"/>: the popups attached to it (a tooltip, a flyout, a
    /// menu, a context menu), in the order they were attached. Each describes the node after <see cref="Semantics"/>,
    /// so a later one wins a value both set, and is asked for an action after it.
    /// </summary>
    public List<Accessibility.ISemanticBehaviour>? AttachedSemantics;

    /// <summary>
    /// An interaction state of <paramref name="node"/> changed: repaints the node if it has a style layer for that
    /// state, and every node that follows its state.
    /// </summary>
    public void OnStateChanged(Node node, Style? layer)
    {
        if (layer is not null || node.StyleDataOrNull?.Variant is { HasLayers: true })
            node.InvalidateOwnPaint();
        for (int i = 0; i < FollowerCount; i++)
            Followers![i].OnStateSourceChanged();
    }

    /// <summary>
    /// The pointer came over <paramref name="node"/> or left it: repaints what shows it and tells the application's
    /// handlers. Nothing if it is so already.
    /// </summary>
    public void SetHovered(Node node, bool hovered)
    {
        if (IsHovered == hovered)
            return;
        IsHovered = hovered;
        OnStateChanged(node, Hover);
        if (Input?.HoverChanged is { } handler)
            Handlers.Invoke(node, handler, hovered);
    }

    public void AddFollower(Node follower)
    {
        Followers ??= new Node[2];
        if (FollowerCount == Followers.Length)
            Array.Resize(ref Followers, FollowerCount * 2);
        Followers[FollowerCount++] = follower;
    }
}
