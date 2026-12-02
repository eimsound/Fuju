using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// The node that stands for a <see cref="HyperlinkSpan"/> inside its text node: it sits over the link's text, takes focus,
/// hover and clicks, and draws the link's glyphs in the colour of its state. Only the link repaints when its state
/// changes.
/// </summary>
/// <remarks>
/// Its bounds are those of all the link's text; hit testing is confined to the rectangles of its lines, so a link
/// wrapped over two lines is not hit between them.
/// </remarks>
internal sealed partial class HyperlinkNode : Node
{
    private static Style? s_style;
    private readonly TextNode _owner;
    private Rect[] _rects = [];
    private int _rectCount;

    public HyperlinkNode(TextNode owner, HyperlinkSpan span)
    {
        _owner = owner;
        HyperlinkSpan = span;
        this.Style(HyperlinkStyle);
        this.Clickable(span.OnClick);
    }

    public HyperlinkSpan HyperlinkSpan { get; }

    /// <summary>
    /// The span's style index in the owner's layout: it stays the span's while the span is in the node, wherever spans
    /// are added or removed around it, so the node keeps its focus and hover state across edits.
    /// </summary>
    public int StyleIndex => HyperlinkSpan.StyleId;

    /// <summary>The link's line rectangles, relative to this node.</summary>
    public ReadOnlySpan<Rect> Rects => new(_rects, 0, _rectCount);

    /// <summary>
    /// A link, after WinUI.s hyperlink: <see cref="ThemeColors.Link"/> at rest, <see cref="ThemeColors.LinkPointerOver"/> under
    /// the pointer, <see cref="ThemeColors.LinkPressed"/> pressed, <see cref="ThemeColors.LinkDisabled"/> disabled; the pointing hand;
    /// the focus visual when focused by keyboard.
    /// </summary>
    internal static Style HyperlinkStyle => s_style ??= BuildStyle();

    private static Style BuildStyle()
    {
        Style style = new Style()
            .Foreground(ThemeColors.Link)
            .CornerRadius(4) // Source: the focus visual of WinUI's Hyperlink follows ControlCornerRadius, 4.
            .Cursor(CursorShape.PointingHand)
            .Hover(static s => s.Foreground(ThemeColors.LinkPointerOver))
            .Pressed(static s => s.Foreground(ThemeColors.LinkPressed))
            .Disabled(static s => s.Foreground(ThemeColors.LinkDisabled))
            .FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }

    /// <summary>Records the line rectangles (relative to the owner's content) and the node's origin among them.</summary>
    public void SetRects(ReadOnlySpan<Rect> rects, Point origin)
    {
        bool changed = rects.Length != _rectCount;
        if (_rects.Length < rects.Length)
            _rects = new Rect[rects.Length];
        for (int i = 0; i < rects.Length; i++)
        {
            Rect r = rects[i].Offset(-origin.X, -origin.Y);
            changed |= !r.Equals(_rects[i]);
            _rects[i] = r;
        }

        _rectCount = rects.Length;
        if (changed)
            InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override bool HitsContent(float x, float y)
    {
        for (int i = 0; i < _rectCount; i++)
        {
            if (_rects[i].Contains(new Point(x, y)))
                return true;
        }

        return false;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Constrain(default);

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        Color color = environment.HasForeground ? environment.Foreground : environment.Theme.Get(ThemeColors.Link);
        // WinUI's CHyperlink::UpdateUnderline (Hyperlink.cpp 669): with HyperlinkUnderlineVisible False
        // (Hyperlink_themeresources.xaml 20) the underline is not drawn under the pointer or pressed, except in high contrast.
        bool noUnderline = InteractionState is { IsHovered: true } or { IsPressed: true } && environment.Theme.Variant != ThemeVariant.HighContrast;
        _owner.PaintGlyphs(context, new Point(-Position.X, -Position.Y), linkStyles: true, only: StyleIndex, color: color, noUnderline: noUnderline);
    }
}
