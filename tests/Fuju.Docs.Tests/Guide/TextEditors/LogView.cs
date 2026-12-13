using Fuju;
using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Theming;
using Fuju.Typography;

namespace TextEditorsGuide;

/// <summary>A log of numbered lines, formatted when the layout reads one, into one buffer.</summary>
public sealed class NumberedLines(int count) : TextSource
{
    private const int Width = 12; // "Line 0000042"
    private readonly char[] _buffer = new char[Width];

    public override int ParagraphCount => count;

    public override int ParagraphStart(int paragraph) => paragraph * (Width + 1);

    public override int ParagraphOf(int index) => Math.Clamp(index / (Width + 1), 0, count - 1);

    public override ReadOnlySpan<char> ParagraphText(int paragraph)
    {
        "Line ".CopyTo(_buffer);
        paragraph.TryFormat(_buffer.AsSpan(5), out _, "D7");
        return _buffer;
    }

    public override int SeparatorLength(int paragraph) => paragraph < count - 1 ? 1 : 0;
}

// snippet: long
/// <summary>
/// A view of a long text: it scrolls as every scroller does, keeps its own position in double precision, and lays out
/// and paints only what is in view. A drag selects lines, and scrolls on while it is held beyond the top or bottom.
/// </summary>
public sealed class LogView : Scroller
{
    private readonly TextLayout _layout;
    private readonly EdgeScroller _edge;
    private double _top; // The first line of pixels in view, in layout coordinates.
    private Size _viewport;
    private int _anchor = -1, _focus = -1; // The selected lines, from where the drag began to where it is.

    public LogView(TextSource text)
        : base(ScrollAxes.Vertical)
    {
        _layout = new TextLayout(text);
        _layout.UseLazyShaping(); // Only the paragraphs in view, and those asked for, are shaped.
        _edge = new EdgeScroller(this, SelectTo); // Each frame it scrolls, the selection follows the edge.
        AddBars();
        this.Draggable(Drag, pointers: DragPointers.Mouse | DragPointers.Pen); // A finger pans.
    }

    public double Top => _top;

    public (int First, int Last) SelectedLines => (Math.Min(_anchor, _focus), Math.Max(_anchor, _focus));

    private void Drag(DragEventArgs e)
    {
        switch (e.Phase)
        {
            case DragPhase.Started:
                _anchor = _focus = LineAt(e.WindowPosition);
                InvalidatePaint();
                break;
            case DragPhase.Moved:
                SelectTo(_edge.Track(e.WindowPosition)); // The pointer, or the edge while beyond it.
                break;
            default:
                _edge.Stop();
                break;
        }
    }

    private void SelectTo(Point window)
    {
        _focus = LineAt(window);
        InvalidatePaint();
    }

    private int LineAt(Point window)
    {
        Point local = PointFromWindow(window);
        return _layout.ParagraphAtY(_top + FromOverscroll(local.X, local.Y).Y); // What a finger's pull moved is hit where it shows.
    }

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        _viewport = constraints.Constrain(new Size(constraints.MaxWidth, constraints.MaxHeight));
        FontId font = pass.TextSystem.ResolveFont(new FontDescriptor(Family: "monospace"));
        _layout.SetViewRange(_top, _top + _viewport.Height);
        _layout.Layout(pass.TextSystem, new TextLayoutOptions(font, 14) { MaxWidth = _viewport.Width, Wrapping = TextWrapping.Wrap });
        _layout.AlignWidth = _viewport.Width;
        _top = Math.Clamp(_top, 0, MaxTop);
        Record();
        LayoutBars(pass, _viewport);
        return _viewport;
    }

    protected override void PaintContent(PaintContext context)
    {
        // The paragraphs in view, painted relative to the view's top in double precision, and where a finger's pull past
        // the top or the bottom puts them on a system that shows one.
        PaintContext.TransformState pulled = PushOverscroll(context);
        int first = _layout.ParagraphAtY(_top);
        int last = _layout.ParagraphAtY(_top + _viewport.Height);
        int end = last + 1 < _layout.ParagraphCount ? _layout.ParagraphStart(last + 1) : _layout.Source.TotalLength;
        if (_anchor >= 0)
        {
            (int from, int to) = SelectedLines;
            int toEnd = to + 1 < _layout.ParagraphCount ? _layout.ParagraphStart(to + 1) : _layout.Source.TotalLength;
            _layout.PaintSelectionBackground(context, default, _layout.ParagraphStart(from), toEnd,
                context.Theme.Get(ThemeColors.SelectionBackground), _top);
        }

        _layout.Paint(context, default, context.Theme.Get(ThemeColors.Foreground), _layout.ParagraphStart(first), end, _top);
        context.PopTransform(pulled);
    }

    // The wheel, a glide, a finger and the arrow keys move the view by an amount, added to the exact position.
    protected override void ScrollByCore(float dx, float dy) => MoveTo(_top + dy);

    // A thumb dragged, Home and End move it to an offset.
    protected override void ScrollToCore(Point offset) => MoveTo(offset.Y);

    protected override bool CanScroll(bool vertical, bool forward) =>
        vertical && (forward ? _top < MaxTop - 0.01 : _top > 0.01);

    // The height is an estimate until every paragraph is shaped: glides end where CanScroll says.
    protected override bool KnowsExtents => false;

    protected override void RevealCore(Node descendant, ScrollAlignment alignment)
    {
        // The view draws its text; it has no nodes inside to reveal.
    }

    private double MaxTop => Math.Max(0, _layout.TotalHeight - _viewport.Height);

    private void MoveTo(double top)
    {
        top = Math.Clamp(top, 0, MaxTop);
        if (top == _top)
            return;
        _top = top;
        Record();
        InvalidateLayout(); // The paragraphs now in view are shaped in the next layout.
        InvalidatePaint();
    }

    // What the bars, the accessibility tree and ScrollOffset show: the nearest float, of a size that is an estimate
    // until every paragraph is shaped.
    private void Record() =>
        SetMetrics(new Point(0, (float)_top), _viewport, new Size(_viewport.Width, (float)_layout.TotalHeight));
}
// endsnippet: long
