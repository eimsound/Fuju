using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// How a selection indicator (<c>UI.SelectionIndicator(...)</c>) looks and moves: the bar's size and colour, and the
/// motion of its two ends. The core keeps what it does: finding the selected item, following it through layout and
/// scrolling, the slide itself, and reduced motion.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.SelectionIndicator"/>; a control with an indicator of its own
/// measurements passes one to the factory. This class's own look is plain: a 3 px bar in
/// <see cref="ThemeColors.Accent"/> with no motion.
/// </remarks>
public class SelectionIndicatorPresenter
{
    /// <summary>The bar's extent across the axis the items follow each other along, in logical pixels.</summary>
    public virtual float Thickness => 3; // Ours: thin enough to sit in an item's padding.

    /// <summary>The bar's length along that axis, centred on the item.</summary>
    /// <param name="itemLength">The item's extent along the axis.</param>
    public virtual float Length(float itemLength) => 16; // Ours: about a line of text.

    /// <summary>The bar's corner radius; half its thickness by default.</summary>
    public virtual float CornerRadius => Thickness / 2;

    /// <summary>The bar's colour.</summary>
    /// <param name="isEnabled">Whether the selected item is enabled.</param>
    public virtual ColorToken Color(bool isEnabled) => isEnabled ? ThemeColors.Accent : ThemeColors.AccentDisabled;

    /// <summary>
    /// Whether the bar slides from the item selected before to the new one. With <see langword="false"/> it appears at
    /// the new item, growing from a quarter of its length and fading in.
    /// </summary>
    public virtual bool Slides => true;

    /// <summary>The motion of the end that goes ahead: the lower one while the bar moves down.</summary>
    /// <param name="theme">The theme where the indicator is.</param>
    public virtual Motion LeadingMotion(Theme theme) => default;

    /// <summary>The motion of the end that follows. A slower one than <see cref="LeadingMotion"/> stretches the bar as it goes.</summary>
    /// <param name="theme">The theme where the indicator is.</param>
    public virtual Motion TrailingMotion(Theme theme) => LeadingMotion(theme);
}

/// <summary>
/// Content with a bar on its selected item that slides to the next one selected: made by
/// <see cref="UI.SelectionIndicator(Node, Orientation, SelectionIndicatorPresenter?)"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Which item.</b> The first node in the content, in tree order, that is <c>.Selectable(...)</c> and selected; or the
/// node the function given to the factory returns. Both are tracked. Nothing inside a selectable node, or inside another
/// indicator, is searched.
/// </para>
/// <para>
/// <b>Where.</b> Along the start edge of the item when items follow each other vertically (the right one in
/// right-to-left layout), along its bottom edge when they do horizontally. The bar follows the item through layout and
/// scrolling without being asked to, and is clipped to the scrolling container the item is in.
/// </para>
/// <para>
/// <b>When it slides.</b> When another item is selected, from where the bar is, even part of the way through a slide.
/// Between two scrolling containers, or into one from outside, it starts from the nearest edge of the one it leaves and
/// is not clipped to either on the way. The item it leaves may be gone (removed, or scrolled out of a lazy <c>List</c>):
/// it starts from where that item was, or from the edge it was scrolled past.
/// </para>
/// <para>
/// <b>When it does not.</b> It appears in place the first time, after a time with nothing selected, and when the selected
/// item was not there to show it (a row of a lazy <c>List</c> that is scrolled to later, or built again as it is
/// scrolled back). While the selected item is not in the tree or not visible, no bar is shown. It also jumps while the
/// window is not showing and under reduced motion (<see cref="AnimationClock.ReducesMotion"/>), and when the layout
/// direction changes.
/// </para>
/// <para>
/// The bar takes no part in layout, input or accessibility: the content is measured with the node's own constraints and
/// gives it its size.
/// </para>
/// </remarks>
public sealed class SelectionIndicatorNode : Layout
{
    private static readonly WindowExtensionSlot<Followers> s_followers = new();

    private readonly Func<Node?>? _item;
    private readonly bool _vertical;
    private readonly SelectionIndicatorPresenter? _presenter;
    private readonly CanvasNode _canvas;

    // How far the start and the end of the bar are on their way.
    private readonly Animated<float> _startProgress = Animated.Create(1f);
    private readonly Animated<float> _endProgress = Animated.Create(1f);
    private Finder? _finder;

    // The item the bar is on and its rectangle, in the canvas's coordinates, with the scrolling container around it.
    private Node? _shown;
    private bool _shownEnabled;
    private Rect _itemRect;
    private Rect _clip;
    private Scroller? _scroller;
    private Point _scrollOffset;
    private bool _pulled;

    // Where a running slide started, and the container that place scrolls with.
    private float _fromStart;
    private float _fromEnd;
    private Scroller? _fromScroller;
    private Point _fromOffset;
    private bool _crossing;

    private bool _synced;
    private bool _placed;
    private bool _wasRightToLeft;

    internal SelectionIndicatorNode(Node content, Func<Node?>? item, Orientation orientation, SelectionIndicatorPresenter? presenter)
    {
        _item = item;
        _vertical = orientation == Orientation.Vertical;
        _presenter = presenter;
        _canvas = new CanvasNode(Draw);
        AddChild(content);
        AddChild(_canvas);
    }

    /// <summary>The content the bar is drawn over.</summary>
    public Node Content => Children[0];

    /// <summary>The item the bar is on, as of the last layout, or <see langword="null"/> while none shows it.</summary>
    public Node? Item => _shown;

    private SelectionIndicatorPresenter Look => _presenter ?? AppTheme.Design.SelectionIndicator;

    private bool IsMoving => _startProgress.IsRunning || _endProgress.IsRunning;

    /// <inheritdoc/>
    protected override void OnMount()
    {
        _finder = Host!.RootScope.Run(() => new Finder(this));
        Host.GetOrCreateExtension(s_followers, static () => new Followers()).Nodes.Add(this);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Host?.GetExtension(s_followers)?.Nodes.Remove(this);
        _finder?.Dispose();
        _finder = null;
        _shown = null;
        _scroller = _fromScroller = null;
        _synced = _placed = false;
        Rest();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size size = default;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _canvas)
                child.Measure(Constraints.Tight(default));
            else
                size = child.Measure(constraints);
            child.Place(0, 0);
        }

        return size;
    }

    /// <summary>The window has laid out: puts the bar on the selected item, wherever that is now.</summary>
    private void Follow(bool contentMoved)
    {
        bool chosen = _finder is { Changed: true };
        bool pulled = _scroller is { IsOverscrolled: true };
        if (!contentMoved && !chosen && !pulled && !_pulled && (_shown is null || _shown.IsEffectivelyEnabled == _shownEnabled))
            return;

        Node? item = _finder?.Find();
        bool turned = _wasRightToLeft != IsRightToLeft;
        _wasRightToLeft = IsRightToLeft;
        if (item is null || !TryGetRect(item, out Rect rect))
        {
            if (_shown is not null)
                Hide(forget: item is null && _shown.IsMounted);
            _synced = true;
            return;
        }

        bool another = item != _shown;
        bool moves = another && _synced && (_shown is not null || chosen) && !turned && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion;
        Scroller? scroller = FindScroller(item);
        float start = 0, end = 0;
        Scroller? fromScroller = null;
        if (moves && Look.Slides)
        {
            moves = _placed;
            if (moves)
                (start, end, fromScroller) = Leave(scroller);
        }

        _shown = item;
        _shownEnabled = item.IsEffectivelyEnabled;
        _scroller = scroller;
        _scrollOffset = scroller?.CurrentOffsetUntracked ?? default;
        _pulled = scroller is { IsOverscrolled: true };
        _itemRect = rect;
        _clip = scroller is not null && TryGetRect(scroller, out Rect view) ? view : new Rect(-_canvas.Position.X, -_canvas.Position.Y, Size.Width, Size.Height);
        _synced = _placed = true;
        _canvas.Invalidate();

        if (moves)
            Move(start, end, fromScroller);
        else if (another || turned || WindowHost is not { Clock.ReducesMotion: false })
            Rest();
    }

    /// <summary>Where the bar is as it leaves its item, and the container that place scrolls with.</summary>
    private (float Start, float End, Scroller? Scroller) Leave(Scroller? to)
    {
        Scroller? from = _scroller;
        bool there = _shown is not null && TryGetRect(_shown, out _itemRect);
        (float start, float end) = Range();
        if (from is not { IsMounted: true } || !TryGetRect(from, out Rect view))
            return (start, end, null);

        (float viewStart, float viewEnd) = Along(view);
        float length = end - start;
        if (!there)
        {
            // Gone with its place: it left with what scrolled since, past an edge if that took it out of view.
            start += ScrolledSince(from, _scrollOffset);
            start = Math.Clamp(start, viewStart - length, MathF.Max(viewStart - length, viewEnd));
        }

        if (from != to)
        {
            length = Look.Length(ItemLength);
            start = Math.Clamp(start, viewStart, MathF.Max(viewStart, viewEnd - length));
        }

        return from != to || !there ? (start, start + length, from) : (start, end, from);
    }

    private void Move(float start, float end, Scroller? from)
    {
        SelectionIndicatorPresenter look = Look;
        (float targetStart, float targetEnd) = Target();
        if (!look.Slides)
        {
            // Source: CommunityToolkit SegmentedItem.xaml, PART_Pill: 4 px wide, scaled four times as it is selected.
            float grown = (targetEnd - targetStart) / 8;
            float centre = (targetStart + targetEnd) / 2;
            (start, end, from) = (centre - grown, centre + grown, _scroller);
        }

        Motion leading = look.LeadingMotion(EffectiveTheme);
        Motion trailing = look.TrailingMotion(EffectiveTheme);
        if ((leading.Duration <= TimeSpan.Zero && trailing.Duration <= TimeSpan.Zero) ||
            (look.Slides && MathF.Abs(targetStart - start) < 0.5f && MathF.Abs(targetEnd - end) < 0.5f))
        {
            Rest();
            return;
        }

        _fromStart = start;
        _fromEnd = end;
        _fromScroller = from;
        _fromOffset = from?.CurrentOffsetUntracked ?? default;
        _crossing = from != _scroller;
        bool forward = targetStart > start;
        _startProgress.SnapTo(0);
        _endProgress.SnapTo(0);
        _ = _startProgress.AnimateTo(1, forward ? trailing : leading);
        _ = _endProgress.AnimateTo(1, forward ? leading : trailing);
    }

    private void Hide(bool forget)
    {
        if (forget)
        {
            _placed = false;
        }
        else if (IsMoving)
        {
            // Leaves from where it was seen last.
            (float start, float end) = Range();
            _itemRect = _vertical
                ? new Rect(_itemRect.X, start, _itemRect.Width, end - start)
                : new Rect(start, _itemRect.Y, end - start, _itemRect.Height);
        }

        _shown = null;
        _pulled = false;
        Rest();
        _canvas.Invalidate();
    }

    private void Rest()
    {
        _crossing = false;
        _fromScroller = null;
        _startProgress.SnapTo(1);
        _endProgress.SnapTo(1);
    }

    private float ItemLength => _vertical ? _itemRect.Height : _itemRect.Width;

    private (float Start, float End) Along(in Rect rect) => _vertical ? (rect.Y, rect.Bottom) : (rect.X, rect.Right);

    /// <summary>The bar at rest on its item.</summary>
    private (float Start, float End) Target()
    {
        (float start, float end) = Along(_itemRect);
        float length = Look.Length(end - start);
        start += (end - start - length) * 0.5f;
        return (start, start + length);
    }

    /// <summary>The bar now.</summary>
    private (float Start, float End) Range()
    {
        (float targetStart, float targetEnd) = Target();
        float p = _startProgress.Value, q = _endProgress.Value;
        if (!IsMoving)
            return (targetStart, targetEnd);
        float shift = _fromScroller is { IsMounted: true } from ? ScrolledSince(from, _fromOffset) : 0;
        float start = _fromStart + shift;
        float end = _fromEnd + shift;
        start += (targetStart - start) * p;
        end += (targetEnd - end) * q;
        return (MathF.Min(start, end), MathF.Max(start, end));
    }

    /// <summary>How far the content of a container moved in the canvas's coordinates since it was scrolled to an offset.</summary>
    private float ScrolledSince(Scroller scroller, Point offset)
    {
        Point now = scroller.CurrentOffsetUntracked;
        if (_vertical)
            return offset.Y - now.Y;
        return IsRightToLeft ? now.X - offset.X : offset.X - now.X;
    }

    private void Draw(CanvasContext canvas)
    {
        // Read whether or not it moves, so that its first step is seen.
        float progress = _endProgress.Value;
        (float start, float end) = Range();
        if (_shown is null)
            return;
        SelectionIndicatorPresenter look = Look;
        float thickness = MathF.Min(look.Thickness, _vertical ? _itemRect.Width : _itemRect.Height);
        float length = MathF.Max(thickness, end - start);
        Rect bar = _vertical
            ? new Rect(IsRightToLeft ? _itemRect.Right - thickness : _itemRect.X, start, thickness, length)
            : new Rect(start, _itemRect.Bottom - thickness, length, thickness);
        Color color = canvas.Resolve(look.Color(_shownEnabled));
        if (!look.Slides && IsMoving)
            color = color.WithAlpha(color.A * progress);
        canvas.PushClip(_crossing && IsMoving ? new Rect(-_canvas.Position.X, -_canvas.Position.Y, Size.Width, Size.Height) : _clip);
        canvas.FillRoundedRect(bar, new CornerRadii(look.CornerRadius), color);
        canvas.PopClip();
    }

    private Scroller? FindScroller(Node node)
    {
        for (Node? n = node.Parent; n is not null && n != this; n = n.Parent)
        {
            if (n is Scroller scroller)
                return scroller;
        }

        return null;
    }

    /// <summary>A node's rectangle in the canvas's coordinates, if it is shown inside this node.</summary>
    private bool TryGetRect(Node node, out Rect rect)
    {
        rect = default;
        Node? n = node;
        for (; n is not null && n != this; n = n.Parent)
        {
            if (!n.IsMounted || !n.IsVisible || n.IsExiting)
                return false;
        }

        if (n is null)
            return false;
        rect = node.SettledBoundsIn(this);
        if (node is not Scroller && FindScroller(node) is { IsOverscrolled: true } pulled)
        {
            // Where the pull shows it: the map is in the container's own coordinates.
            Rect box = pulled.SettledBoundsIn(this);
            rect = pulled.OverscrollMap.MapBounds(new Rect(rect.X - box.X, rect.Y - box.Y, rect.Width, rect.Height));
            rect = new Rect(rect.X + box.X, rect.Y + box.Y, rect.Width, rect.Height);
        }

        Point origin = _canvas.Position;
        rect = new Rect(rect.X - origin.X, rect.Y - origin.Y, rect.Width, rect.Height);
        return true;
    }

    private static Node? FindSelected(Node node)
    {
        foreach (Node child in node.Children)
        {
            if (!child.IsVisible || child.IsExiting || child is SelectionIndicatorNode)
                continue;
            if (child.InteractionState?.Semantics is SelectableBehaviour item)
            {
                if (item.IsSelected)
                    return child;
                continue;
            }

            if (FindSelected(child) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>
    /// Finds the selected item, tracking what decides it. A change of that runs it outside <see cref="Find"/>: it notes
    /// that another item may be selected and has the window lay out and paint, after which the indicator looks again.
    /// </summary>
    private sealed class Finder(SelectionIndicatorNode owner) : Computation
    {
        private bool _finding;
        private Node? _found;

        public bool Changed { get; private set; } = true;

        public Node? Find()
        {
            _finding = true;
            try
            {
                Run();
                Changed = false;
                return _found;
            }
            finally
            {
                _finding = false;
                _found = null;
            }
        }

        private protected override void Execute()
        {
            if (_finding)
            {
                _found = owner._item is { } item ? item() : FindSelected(owner);
                return;
            }

            Changed = true;
            owner._canvas.Invalidate();
        }
    }

    /// <summary>The indicators of a window, which follow their items once it has laid out.</summary>
    private sealed class Followers : WindowExtension
    {
        public readonly List<SelectionIndicatorNode> Nodes = [];

        public override void OnAfterLayout()
        {
            for (int i = 0; i < Nodes.Count; i++)
                Nodes[i].Follow(Nodes[i].Host is { HasContentMoved: true });
        }
    }
}

public static partial class UI
{
    /// <summary>
    /// Shows a bar on the selected item of <paramref name="content"/> that slides to the next one selected: what marks the
    /// current page in a sidebar or the current tab in a strip. The items are those made <c>.Selectable(...)</c>, in any
    /// container: a <c>Column</c>, <c>For</c>, a <c>ScrollView</c>, a lazy <c>List</c>, or several of them.
    /// </summary>
    /// <example>
    /// <code>SelectionIndicator(List(() =&gt; Folders, f =&gt; f.Id, f =&gt; FolderRow(f).Selectable(() =&gt; Current == f.Id, () =&gt; Current = f.Id))).Grow()</code>
    /// </example>
    /// <param name="content">The content with the items; it gives the node its size.</param>
    /// <param name="orientation">
    /// The axis the items follow each other along: vertical puts the bar at the item's start edge, horizontal at its bottom.
    /// </param>
    /// <param name="presenter">The bar's look and motion; <see langword="null"/> for the design's (<see cref="Design.SelectionIndicator"/>).</param>
    /// <remarks>See <see cref="SelectionIndicatorNode"/> for what it does while items scroll, come and go.</remarks>
    public static SelectionIndicatorNode SelectionIndicator(Node content, Orientation orientation = Orientation.Vertical, SelectionIndicatorPresenter? presenter = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new SelectionIndicatorNode(content, null, orientation, presenter);
    }

    /// <summary>
    /// As <see cref="SelectionIndicator(Node, Orientation, SelectionIndicatorPresenter?)"/>, on the item
    /// <paramref name="item"/> returns: for items that are not <c>.Selectable(...)</c>, or when the bar shows another node
    /// than the selected one (its closed parent, say).
    /// </summary>
    /// <param name="content">The content with the items; it gives the node its size.</param>
    /// <param name="item">
    /// The node inside <paramref name="content"/> to show the bar on, or <see langword="null"/> for none. Tracked, and
    /// called after a layout too, so it may read which nodes are in the tree.
    /// </param>
    /// <param name="orientation">The axis the items follow each other along.</param>
    /// <param name="presenter">The bar's look and motion; <see langword="null"/> for the design's.</param>
    public static SelectionIndicatorNode SelectionIndicator(Node content, Func<Node?> item, Orientation orientation = Orientation.Vertical, SelectionIndicatorPresenter? presenter = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(item);
        return new SelectionIndicatorNode(content, item, orientation, presenter);
    }
}
