using Fuju.Accessibility;
using Fuju.Editing;
using Fuju.Input;
using Fuju.Typography;

namespace Fuju;

// The text scrolls inside the box through a Scroller of the box's own (TextScroller), as an editor written outside
// the core scrolls its document: the wheel and its glide, the trackpad, a finger and its fling, the bars and a drag
// held beyond an edge are the base's. The box keeps where the text is, down the document in double precision, and
// tells the scroller; the editing keys and the caret move the view through the same ScrollTo.
public sealed partial class TextEditorNode
{
    private readonly TextScroller _view;
    private EdgeScroller? _edge;
    private Action<Point>? _edgeFollow;
    private float _scrollX; // From the left of the laid-out text, whatever the direction.
    private double _scrollY;
    private Point? _firstScroll; // Where to open at the first layout, from the start edge across.
    private bool _revealCaret;
    private bool _besideKept;

    /// <summary>The text area's vertical scroll bar; none for a single-line field.</summary>
    public ScrollBar? VerticalBar => _view.VerticalBar;

    /// <summary>The scroller the text is seen through, for tests.</summary>
    internal Scroller View => _view;

    /// <summary>The scroll offset of the text inside the viewport.</summary>
    internal Point ScrollOffset => new(_scrollX, (float)_scrollY);

    private float MaxScrollX => Math.Max(0, _editor.Layout.AlignWidth + CaretWidth - _contentSize.Width);

    private double MaxScrollY => _editor.IsMultiline ? Math.Max(0, _editor.Layout.TotalHeight - _contentSize.Height) : 0;

    /// <summary>Scrolls the text inside the box, in layout coordinates, as far as the text reaches.</summary>
    private void ScrollTo(float x, double y)
    {
        x = Math.Clamp(x, 0, MaxScrollX);
        y = Math.Clamp(y, 0, MaxScrollY);
        if (x == _scrollX && y == _scrollY)
            return;
        _scrollX = x;
        _scrollY = y;
        RecordScroll();
        InvalidateLayout(); // Places the chunks now in view, and shapes them in a lazily shaped text.
    }

    /// <summary>
    /// Tells the scroller what is shown: the nearest float of the offset (from the start edge across, as a scroller
    /// counts it), the text's view and the text's size, an estimate while a lazily shaped text is not all shaped.
    /// </summary>
    private void RecordScroll()
    {
        TextLayout layout = _editor.Layout;
        float maxX = MaxScrollX;
        var content = new Size(_contentSize.Width + maxX,
            _editor.IsMultiline ? (float)Math.Min(float.MaxValue, layout.TotalHeight) : _contentSize.Height);
        _view.Record(new Point(IsRightToLeft ? maxX - _scrollX : _scrollX, (float)_scrollY), _contentSize, content);
    }

    /// <summary>
    /// What puts the text back where it is scrolled to now. A long text's place is a paragraph and a distance into it, as
    /// its layout keeps it: the heights above are other ones at another width.
    /// </summary>
    private Action HoldPlace()
    {
        (float x, double y, bool reveal, Point? first) = (_scrollX, _scrollY, _revealCaret, _firstScroll);
        int anchor = -1;
        if (_editor.Layout is { IsLazy: true, ParagraphCount: > 0 } lazy)
        {
            anchor = lazy.ParagraphAtY(y);
            y -= lazy.ParagraphTop(anchor);
        }

        return () =>
        {
            double top = anchor < 0 ? y : _editor.Layout.ParagraphTop(anchor) + y;
            if (x == _scrollX && top == _scrollY && reveal == _revealCaret && first == _firstScroll)
                return;
            (_scrollX, _scrollY, _revealCaret, _firstScroll) = (x, top, reveal, first);
            InvalidateLayout();
        };
    }

    /// <summary>
    /// A drag that selects is at a point: while it is held beyond an edge the text can move past, the text scrolls on
    /// each frame and the selection follows what comes under the edge.
    /// </summary>
    /// <returns>Where to select to: the point, or the point just inside the edge while the text scrolls.</returns>
    private Point TrackEdge(Point window, Action<Point> follow)
    {
        _edgeFollow = follow;
        return (_edge ??= new EdgeScroller(_view, FollowEdge)).Track(window);
    }

    private void FollowEdge(Point window) => _edgeFollow?.Invoke(window);

    private void StopEdgeScrolling()
    {
        _edge?.Stop();
        _edgeFollow = null;
    }

    /// <summary>Whether the text scrolls on because a drag that selects is held beyond an edge, for tests.</summary>
    internal bool IsEdgeScrolling => _edge?.IsScrolling ?? false;

    /// <summary>
    /// The scroller between the box's frame and its text: it fills the frame inside the border, so that its bars are
    /// where WinUI's <c>TextBox</c> has its <c>ScrollViewer</c>'s, and holds the viewport that clips the text to the
    /// content box. It is no element of its own for assistive technologies (the box is the text input) and takes no
    /// focus: the keys are the box's.
    /// </summary>
    internal sealed class TextScroller : Scroller
    {
        private readonly TextEditorNode _owner;

        public TextScroller(TextEditorNode owner, ViewportNode viewport)
            : base(owner.IsMultiline ? ScrollAxes.Both : ScrollAxes.Horizontal)
        {
            _owner = owner;
            ClipsContent = false; // The viewport clips the text; the bars are in the padding around it.
            // As WinUI's TextBox shows no horizontal bar (ScrollViewer.HorizontalScrollBarVisibility is Hidden in its style).
            ScrollBarAxes = ScrollAxes.Vertical;
            AddChild(viewport);
            AddBars();
            NodeInput.Of(this).Focusability = Focusability.NotFocusable;
            Interaction.Tracker = owner; // A press on the text is the box's, asked before the scroller takes a finger's drag.
        }

        /// <inheritdoc/>
        protected internal override SemanticRole SemanticRoleHint => SemanticRole.None;

        /// <inheritdoc/>
        protected internal override void DescribeSemantics(SemanticsBuilder semantics)
        {
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            new(constraints.MaxWidth, constraints.MaxHeight); // The box the field gives it; the field places what is in it.

        /// <inheritdoc/>
        protected internal override Action HoldPlace() => _owner.HoldPlace();

        public void Record(Point offset, Size viewport, Size content) => SetMetrics(offset, viewport, content);

        /// <summary>The space a vertical bar beside the text takes, where the window's setting puts it there.</summary>
        public float BesideSpace() => BesideSpace(VerticalBar);

        /// <summary>Places the bars over the scroller's box; a disabled box shows none.</summary>
        public void PlaceBars(LayoutPass pass, Size box, bool besideVertical)
        {
            LayoutBars(pass, box, besideVertical);
            if (VerticalBar is { IsVisible: true } bar && !_owner.IsEffectivelyEnabled)
                bar.IsVisible = false;
        }

        /// <summary>Stops a glide or a fling: the caret takes the view elsewhere.</summary>
        public void StopGlide() => StopScrollAnimation();

        /// <inheritdoc/>
        private protected override bool AwaitsFirstLayout => !IsLaidOut;

        /// <inheritdoc/>
        protected override void ScrollByCore(float dx, float dy)
        {
            if (!IsLaidOut)
                _owner._firstScroll = (_owner._firstScroll ?? default).Offset(dx, dy);
            else
                _owner.ScrollTo(_owner._scrollX + (IsRightToLeft ? -dx : dx), _owner._scrollY + dy);
        }

        /// <inheritdoc/>
        protected override void ScrollToCore(Point offset)
        {
            if (!IsLaidOut)
            {
                _owner._firstScroll = offset;
                return;
            }

            // An axis that was not asked to move keeps its exact position: the offset recorded is its nearest float.
            Point recorded = CurrentOffsetUntracked;
            float x = offset.X == recorded.X ? _owner._scrollX : IsRightToLeft ? _owner.MaxScrollX - offset.X : offset.X;
            double y = offset.Y == recorded.Y ? _owner._scrollY : offset.Y;
            _owner.ScrollTo(x, y);
        }

        /// <inheritdoc/>
        protected override bool CanScroll(bool vertical, bool forward)
        {
            if (vertical)
                return forward ? _owner._scrollY < _owner.MaxScrollY - 0.01 : _owner._scrollY > 0.01;
            float max = _owner.MaxScrollX;
            float fromStart = IsRightToLeft ? max - _owner._scrollX : _owner._scrollX;
            return forward ? fromStart < max - 0.01f : fromStart > 0.01f;
        }

        /// <summary>A lazily shaped text's height is an estimate until every paragraph is shaped.</summary>
        protected override bool KnowsExtents => !_owner._editor.Layout.IsLazy;

        /// <inheritdoc/>
        protected override void RevealCore(Node descendant, ScrollAlignment alignment)
        {
            // The box brings its caret into view itself, in its layout; the chunks are never asked for. What is inside a
            // token is, when it takes the focus.
            _owner._inlineView?.Reveal(descendant);
        }
    }
}
