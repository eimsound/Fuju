using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Theming;

namespace Fuju;

/// <summary>What a <see cref="ScrollBarPresenter"/> draws a scroll bar from. Positions are in the bar's own coordinates.</summary>
public readonly struct ScrollBarPaint
{
    /// <summary>The bar's size.</summary>
    public Size Size { get; init; }

    /// <summary>Whether the bar scrolls the vertical axis.</summary>
    public bool IsVertical { get; init; }

    /// <summary>Whether the bar is laid out right to left: a vertical one is then on the container's left edge, a horizontal one starts on the right.</summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>Whether the container is enabled.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>The part of the bar that is dragged: as thick as the bar, as long as the visible part of the content is in proportion.</summary>
    public Rect Thumb { get; init; }

    /// <summary>How visible the bar is, from 0 to 1, as it fades out.</summary>
    public float Visibility { get; init; }

    /// <summary>How far the track and the arrows have appeared, from 0 to 1 (<see cref="ScrollBarPresenter.FadeMotion"/>).</summary>
    public float TrackProgress { get; init; }

    /// <summary>How far the thumb has widened, from 0 to 1 (<see cref="ScrollBarPresenter.ExpandMotion"/>).</summary>
    public float ThumbProgress { get; init; }

    /// <summary>Whether the pointer is over the bar.</summary>
    public bool IsHovered { get; init; }

    /// <summary>Whether the thumb is being dragged.</summary>
    public bool IsDragging { get; init; }

    /// <summary>The arrow under the pointer: -1 for the one at the start, 1 for the one at the end, 0 for none.</summary>
    public int HoveredArrow { get; init; }

    /// <summary>The arrow being pressed: -1 for the one at the start, 1 for the one at the end, 0 for none.</summary>
    public int PressedArrow { get; init; }
}

/// <summary>
/// How scroll bars look: their size, the thumb, the track, the arrows, and when and how they expand and fade. The bar
/// keeps what it does: following the content, dragging, paging, repeating a held arrow, the system's "always show scroll
/// bars" setting and accessibility.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.ScrollBars"/>, overriding what differs. This class's own look is
/// the one of Windows 11 (see <see cref="ScrollBar"/>), in the colours of <see cref="ScrollBarColors"/>. A bar keeps the
/// presenter of the design it was made under. The properties are read during layout and painting and the paint methods run
/// in every frame that repaints the bar, so neither may allocate.
/// </remarks>
public class ScrollBarPresenter
{
    private const float ArrowGlyph = 8; // Source: ScrollBar_themeresources.xaml, ScrollBarButtonArrowIconFontSize.
    private const float ArrowPressedScale = 0.875f; // Source: ScrollBar_themeresources.xaml, ScrollBarButtonArrowScalePressed.

    /// <summary>
    /// The side of the box the official caret is drawn in, centred on the <see cref="ArrowGlyph"/> box: WinUI's
    /// CaretUpSolid8 and the others fill about 7 px of their 8 px em, the open set's 12 px carets 6 of their 12 units,
    /// so a 14 px box gives the official caret WinUI's footprint (the scroll bar's row of <c>Theming/FluentTokens.md</c>).
    /// </summary>
    private const float CaretBox = 14;

    private static readonly Motion s_fade = Motion.Milliseconds(83); // Source: ScrollBar_themeresources.xaml, ControlFasterAnimationDuration.
    private static readonly Motion s_expand = Motion.Milliseconds(167, Easing.FastOutSlowIn); // Source: ScrollBar_themeresources.xaml, ControlFastAnimationDuration with ControlFastOutSlowInKeySpline.

    /// <summary>The thickness of a bar across its axis, unless the bar sets its own (<see cref="ScrollBar.Thickness"/>). 12.</summary>
    public virtual float Thickness => ScrollBar.DefaultThickness;

    /// <summary>The space between a bar and the container's edges. 1.</summary>
    public virtual float EdgeMargin => ScrollBar.EdgeMargin;

    /// <summary>The length of each arrow along the bar, which the thumb's travel leaves free at both ends; zero for a bar without arrows. 12.</summary>
    public virtual float ArrowLength => 12;

    /// <summary>The shortest the thumb gets, unless the bar sets its own (<see cref="ScrollBar.MinimumThumbLength"/>). 30, as WinUI's.</summary>
    public virtual float MinimumThumbLength => 30;

    /// <summary>The thickness the thumb is drawn with while the bar is a thin indicator. 2.</summary>
    public virtual float CollapsedThumbThickness => 2;

    /// <summary>The thickness the thumb is drawn with once the bar has expanded. 6.</summary>
    public virtual float ExpandedThumbThickness => 6;

    /// <summary>The space between the drawn thumb and the bar's outer edge, and the ends of its part of the bar. 3.</summary>
    public virtual float ThumbMargin => 3; // Source: ScrollBar_themeresources.xaml, ScrollBarThumbStrokeThickness 6, half inside.

    /// <summary>How long after the last scrolling or pointer movement the bar hides. 2 s.</summary>
    public virtual TimeSpan HideDelay => TimeSpan.FromSeconds(2); // Source: ScrollBar_themeresources.xaml, the collapse BeginTime of 2 s.

    /// <summary>How long the pointer rests on the bar before it expands. 400 ms.</summary>
    public virtual TimeSpan ExpandDelay => TimeSpan.FromMilliseconds(400); // Source: ScrollBar_themeresources.xaml, the expand BeginTime.

    /// <summary>How long after the pointer has left the bar it contracts. 500 ms.</summary>
    public virtual TimeSpan ContractDelay => TimeSpan.FromMilliseconds(500); // Source: ScrollBar_themeresources.xaml, the contract BeginTime.

    /// <summary>How the bar fades out, and the track and the arrows in and out. 83 ms.</summary>
    public virtual Motion FadeMotion => s_fade;

    /// <summary>How the thumb widens and narrows. 167 ms.</summary>
    public virtual Motion ExpandMotion => s_expand;

    /// <summary>Draws the track, under the arrows and the thumb. Called while <see cref="ScrollBarPaint.TrackProgress"/> is above zero.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="theme">The bar's theme.</param>
    /// <param name="bar">The bar's state.</param>
    public virtual void PaintTrack(PaintContext context, Theme theme, in ScrollBarPaint bar)
    {
        float opacity = OpacityOf(bar) * bar.TrackProgress;
        Color track = theme.Get(bar.IsEnabled ? ScrollBarColors.Track : ScrollBarColors.TrackDisabled);
        Color stroke = theme.Variant == ThemeVariant.HighContrast ? theme.Get(bar.IsEnabled ? ScrollBarColors.TrackStroke : ScrollBarColors.TrackDisabled) : default;
        context.FillQuad(new Rect(0, 0, bar.Size.Width, bar.Size.Height), track.Faded(opacity), stroke.Faded(opacity),
            stroke.A > 0 ? new Edges(1) : default, new CornerRadii(6)); // In high contrast it has a 1 px outline.
    }

    /// <summary>
    /// Draws one arrow. Called for both while <see cref="ScrollBarPaint.TrackProgress"/> is above zero, unless
    /// <see cref="ArrowLength"/> is zero.
    /// </summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="theme">The bar's theme.</param>
    /// <param name="bar">The bar's state.</param>
    /// <param name="bounds">The arrow's part of the bar, already mirrored in right-to-left layout.</param>
    /// <param name="atEnd">Whether it is the arrow that scrolls towards the end.</param>
    public virtual void PaintArrow(PaintContext context, Theme theme, in ScrollBarPaint bar, Rect bounds, bool atEnd)
    {
        int arrow = atEnd ? 1 : -1;
        bool pressed = bar.IsEnabled && bar.PressedArrow == arrow;
        bool hovered = bar.IsEnabled && bar.HoveredArrow == arrow;
        Color color = theme.Get(!bar.IsEnabled ? ScrollBarColors.ArrowDisabled : pressed ? ScrollBarColors.ArrowPressed : hovered ? ScrollBarColors.ArrowPointerOver : ScrollBarColors.Arrow)
            .Faded(OpacityOf(bar) * bar.TrackProgress);

        // The glyph is at the arrow's inner end, 4 px from the bar's own (the template's padding).
        bool atOrigin = bar.IsVertical || !bar.IsRightToLeft ? !atEnd : atEnd;
        float x = bar.IsVertical ? bounds.X + ((bounds.Width - ArrowGlyph) / 2) : atOrigin ? bounds.Right - ArrowGlyph : bounds.X;
        float y = !bar.IsVertical ? bounds.Y + ((bounds.Height - ArrowGlyph) / 2) : atOrigin ? bounds.Bottom - ArrowGlyph : bounds.Y;
        VectorPath caret = bar.IsVertical ? (atEnd ? Glyphs.CaretDown : Glyphs.CaretUp) : atEnd ? Glyphs.CaretEnd : Glyphs.CaretStart;

        // Drawn as an icon CaretBox wide would be, scaled about its centre while pressed; the start and end carets are
        // mirrored in right-to-left layout, as WinUI's MirroredWhenRightToLeft.
        Rect box = caret.ViewBox;
        float boxSize = CaretBox * (pressed ? ArrowPressedScale : 1f);
        float scale = boxSize / box.Width;
        float inset = (ArrowGlyph - boxSize) / 2;
        var origin = new Point(x + inset - (box.X * scale), y + inset - (box.Y * scale));
        float axis = bar.IsRightToLeft && caret.MirroredWhenRightToLeft ? box.X + (box.Width / 2) : float.NaN;
        context.DrawPath(caret, origin, scale, color, default, axis, snap: true);
    }

    /// <summary>Draws the thumb, in <see cref="ThumbBounds"/> with round ends unless overridden.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="theme">The bar's theme.</param>
    /// <param name="bar">The bar's state.</param>
    public virtual void PaintThumb(PaintContext context, Theme theme, in ScrollBarPaint bar)
    {
        Rect bounds = ThumbBounds(bar);
        Color fill = theme.Get(bar.IsEnabled ? ScrollBarColors.Thumb : ScrollBarColors.ThumbDisabled).Faded(OpacityOf(bar));
        context.FillQuad(bounds, fill, default, default, new CornerRadii((bar.IsVertical ? bounds.Width : bounds.Height) / 2));
    }

    /// <summary>
    /// Where the thumb is drawn: as thick as <see cref="ScrollBarPaint.ThumbProgress"/> says between
    /// <see cref="CollapsedThumbThickness"/> and <see cref="ExpandedThumbThickness"/>, <see cref="ThumbMargin"/> in from
    /// the bar's outer edge (the container's end edge or its bottom).
    /// </summary>
    /// <param name="bar">The bar's state.</param>
    protected Rect ThumbBounds(in ScrollBarPaint bar)
    {
        float margin = ThumbMargin;
        float collapsed = CollapsedThumbThickness;
        float thickness = collapsed + ((ExpandedThumbThickness - collapsed) * bar.ThumbProgress);
        Rect thumb = bar.Thumb;
        if (bar.IsVertical)
        {
            float x = bar.IsRightToLeft ? margin : bar.Size.Width - margin - thickness;
            return new Rect(x, thumb.Y + margin, thickness, MathF.Max(0, thumb.Height - (2 * margin)));
        }

        return new Rect(thumb.X + margin, bar.Size.Height - margin - thickness, MathF.Max(0, thumb.Width - (2 * margin)), thickness);
    }

    /// <summary>How opaque the bar is: its visibility, halved while it is disabled.</summary>
    private static float OpacityOf(in ScrollBarPaint bar) => bar.IsEnabled ? bar.Visibility : bar.Visibility * 0.5f; // Source: ScrollBar_themeresources.xaml, the Disabled state's root opacity.
}
