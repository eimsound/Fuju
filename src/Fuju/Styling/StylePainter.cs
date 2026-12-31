using Fuju.Graphics;
using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>
/// What a node inherits while its window paints: the theme in effect, the foreground colour and whether an
/// ancestor is disabled. One per window; nodes save and restore it around their subtrees, so no node stores it.
/// </summary>
internal sealed class PaintEnvironment
{
    private int _versions;
    private Theme _theme = Theme.Light;
    private Color _foreground;
    private bool _hasForeground;
    private int _disabledDepth;
    private bool _reducesTransparency;

    /// <summary>
    /// A number that changes whenever anything here changes, and comes back with what <see cref="Restore"/> brings back: what
    /// lets a paint context know what it computed from the environment still holds (ScenePaintTarget.NoteEntry).
    /// </summary>
    public int Version { get; private set; }

    public Theme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            Changed();
        }
    }

    public Color Foreground
    {
        get => _foreground;
        set
        {
            _foreground = value;
            Changed();
        }
    }

    public bool HasForeground
    {
        get => _hasForeground;
        set
        {
            _hasForeground = value;
            Changed();
        }
    }

    public int DisabledDepth
    {
        get => _disabledDepth;
        set
        {
            _disabledDepth = value;
            Changed();
        }
    }

    public bool ReducesTransparency
    {
        get => _reducesTransparency;
        set
        {
            if (_reducesTransparency == value)
                return;
            _reducesTransparency = value;
            Changed();
        }
    }

    public Saved Save() => new(_theme, _foreground, _hasForeground, _disabledDepth, _reducesTransparency, Version);

    public void Restore(in Saved saved)
    {
        _theme = saved.Theme;
        _foreground = saved.Foreground;
        _hasForeground = saved.HasForeground;
        _disabledDepth = saved.DisabledDepth;
        _reducesTransparency = saved.ReducesTransparency;
        if (saved.Version >= 0)
            Version = saved.Version;
        else
            Changed();
    }

    public void Reset(Theme theme, bool reducesTransparency = false)
    {
        _theme = theme;
        _foreground = default;
        _hasForeground = false;
        _disabledDepth = 0;
        _reducesTransparency = reducesTransparency;
        Changed();
    }

    private void Changed() => Version = ++_versions; // One window's, on its UI thread; fresh numbers never come back.

    /// <summary>What <see cref="Save"/> returns; one made otherwise (<paramref name="version"/> -1) restores as a change.</summary>
    internal readonly struct Saved(Theme theme, Color foreground, bool hasForeground, int disabledDepth, bool reducesTransparency = false, int version = -1)
    {
        public readonly Theme Theme = theme;
        public readonly Color Foreground = foreground;
        public readonly bool HasForeground = hasForeground;
        public readonly int DisabledDepth = disabledDepth;
        public readonly bool ReducesTransparency = reducesTransparency;
        public readonly int Version = version;
    }
}

/// <summary>Paints a node's resolved decoration: shadow, background, border and ring.</summary>
internal static class StylePainter
{
    /// <summary>
    /// Paints the node's elevation shadows, if any, with their alpha multiplied by <paramref name="fade"/>: one
    /// when they are inside the node's opacity layer, the node's opacity when they cannot be (a layer confined to
    /// the bounds, for a backdrop blur, would cut them off).
    /// </summary>
    public static void PaintShadows(PaintContext context, Size size, in ResolvedStyle r, float fade, CornerRadii radii)
    {
        if (!r.Shadow.IsVisible)
            return;
        var bounds = new Rect(0, 0, size.Width, size.Height);
        PaintShadow(context, bounds, radii, r.Shadow.Ambient, fade);
        PaintShadow(context, bounds, radii, r.Shadow.Directional, fade);
    }

    /// <summary>Returns whether <paramref name="r"/> has a visible border and outputs its resolved physical edge widths.</summary>
    public static bool HasVisibleBorder(in ResolvedStyle r, bool rightToLeft, out Edges widths)
    {
        widths = r.BorderWidths.Resolve(rightToLeft);
        Stroke border = r.Border;
        return (widths.Left > 0 || widths.Top > 0 || widths.Right > 0 || widths.Bottom > 0) &&
               (border.Main.A > 0 || (border.HasEdge && border.EdgeColor.A > 0));
    }

    /// <summary>Deflates <paramref name="bounds"/> and <paramref name="radii"/> by <paramref name="widths"/> for inside-border fills and clips.</summary>
    public static void DeflateInsideBorder(Rect bounds, Edges widths, CornerRadii radii, out Rect innerBounds, out CornerRadii innerRadii)
    {
        innerBounds = bounds.Deflate(widths);
        innerRadii = new CornerRadii(
            MathF.Max(0, radii.TopLeft - MathF.Max(widths.Left, widths.Top)),
            MathF.Max(0, radii.TopRight - MathF.Max(widths.Right, widths.Top)),
            MathF.Max(0, radii.BottomRight - MathF.Max(widths.Right, widths.Bottom)),
            MathF.Max(0, radii.BottomLeft - MathF.Max(widths.Left, widths.Bottom)));
    }

    /// <summary>Paints the background and the border, whose start and end widths follow <paramref name="rightToLeft"/>.</summary>
    public static void PaintDecoration(PaintContext context, Size size, in ResolvedStyle r, bool rightToLeft, CornerRadii radii)
    {
        if (!HasVisibleBorder(in r, rightToLeft, out Edges widths))
        {
            context.FillQuad(new Rect(0, 0, size.Width, size.Height), r.Background, default, default, radii);
            return;
        }

        if (r.InsideBorder)
        {
            // When fill and uniform border match, one quad avoids both double-blending and curved-corner AA seams.
            if (r.BorderStyle is null && !r.Border.HasEdge && r.Border.Main == r.Background &&
                widths.Left > 0 && widths.Top > 0 && widths.Right > 0 && widths.Bottom > 0)
            {
                context.FillQuad(new Rect(0, 0, size.Width, size.Height), r.Background, default, default, radii);
                return;
            }

            PaintBackground(context, size, in r, widths, radii);
            PaintBorder(context, size, in r, widths, radii);
        }
        else if (r.BorderStyle is not null)
        {
            PaintBackground(context, size, in r, widths, radii);
            PaintBorder(context, size, in r, widths, radii);
        }
        else
        {
            var bounds = new Rect(0, 0, size.Width, size.Height);
            Stroke border = r.Border;
            SplitStroke(size, widths, radii, border, out Edges mainWidths, out Edges edgeWidths);
            context.FillQuad(bounds, r.Background, border.Main, mainWidths, radii);
            if (edgeWidths != default)
                context.FillQuad(bounds, default, border.EdgeColor, edgeWidths, radii);
        }
    }

    /// <summary>Paints only the node's background fill, deflating inside the border when <see cref="ResolvedStyle.InsideBorder"/> is set.</summary>
    public static void PaintBackground(PaintContext context, Size size, in ResolvedStyle r, Edges widths, CornerRadii radii)
    {
        var bounds = new Rect(0, 0, size.Width, size.Height);
        if (r.InsideBorder)
        {
            DeflateInsideBorder(bounds, widths, radii, out Rect inner, out CornerRadii innerRadii);
            context.FillQuad(inner, r.Background, default, default, innerRadii);
        }
        else
        {
            context.FillQuad(bounds, r.Background, default, default, radii);
        }
    }

    /// <summary>Paints only the node's border, keeping circular/pill elevation strokes uniform so they do not form a crescent.</summary>
    public static void PaintBorder(PaintContext context, Size size, in ResolvedStyle r, Edges widths, CornerRadii radii)
    {
        var bounds = new Rect(0, 0, size.Width, size.Height);
        Stroke border = r.Border;
        SplitStroke(size, widths, radii, border, out Edges mainWidths, out Edges edgeWidths);
        BorderStyle style = r.BorderStyle ?? BorderStyle.Solid;
        context.DrawBorder(bounds, border.Main, mainWidths, radii, style);
        if (edgeWidths != default)
            context.DrawBorder(bounds, border.EdgeColor, edgeWidths, radii, style);
    }

    private static bool IsCircularShape(Size size, CornerRadii radii) =>
        radii.TopLeft + radii.BottomLeft >= size.Height - 1f &&
        radii.TopRight + radii.BottomRight >= size.Height - 1f;

    private static void SplitStroke(Size size, Edges widths, CornerRadii radii, in Stroke border, out Edges mainWidths, out Edges edgeWidths)
    {
        mainWidths = widths;
        edgeWidths = default;
        if (!border.HasEdge)
            return;

        // Splitting top/bottom into separate quads on a circular or pill shape makes quarter_ellipse_sdf draw a 180-degree crescent.
        if ((border.Edge == StrokeEdge.Bottom || border.Edge == StrokeEdge.Top) && IsCircularShape(size, radii))
            return;

        // The edge colour's side is drawn by a quad of its own, the other sides by another; neither overlaps.
        if (border.Edge == StrokeEdge.Top)
        {
            mainWidths = widths with { Top = 0 };
            edgeWidths = new Edges(0, widths.Top, 0, 0);
        }
        else
        {
            mainWidths = widths with { Bottom = 0 };
            edgeWidths = new Edges(0, 0, 0, widths.Bottom);
        }
    }

    /// <summary>The ring around a node, drawn above its content: an outer band and an inner one, outside the bounds.</summary>
    /// <remarks>Its alpha is multiplied by <paramref name="fade"/>, as for <see cref="PaintShadows"/>.</remarks>
    public static void PaintRing(PaintContext context, Size size, CornerRadii radii, in ResolvedRing ring, float fade)
    {
        if (ring.Outer.A > 0 && ring.OuterWidth > 0)
            Band(context, size, radii, ring.MarginX, ring.Margin, ring.OuterWidth, Fade(ring.Outer, fade));
        if (ring.Inner.A > 0 && ring.InnerWidth > 0)
            Band(context, size, radii, ring.MarginX - ring.OuterWidth, ring.Margin - ring.OuterWidth, ring.InnerWidth, Fade(ring.Inner, fade));
    }

    private static Color Fade(Color color, float fade) => fade >= 1 ? color : color.WithAlpha(color.A * fade);

    private static void Band(PaintContext context, Size size, CornerRadii radii, float outsetX, float outsetY, float width, Color color)
    {
        float outset = MathF.Min(outsetX, outsetY); // The corners grow with the nearer side.
        var outer = new CornerRadii(
            radii.TopLeft > 0 ? radii.TopLeft + outset : 0,
            radii.TopRight > 0 ? radii.TopRight + outset : 0,
            radii.BottomRight > 0 ? radii.BottomRight + outset : 0,
            radii.BottomLeft > 0 ? radii.BottomLeft + outset : 0);
        var bounds = new Rect(-outsetX, -outsetY, size.Width + 2 * outsetX, size.Height + 2 * outsetY);
        context.FillQuad(bounds, default, color, new Edges(width), outer);
    }

    /// <summary>
    /// A drop shadow of the node's rounded bounds, as the scene's shadow primitive draws it: a Gaussian blur of the
    /// shape, moved down, cut out under the node. As WinUI's theme shadow does, the shape that casts it is 1 px smaller on
    /// every side than the node (<c>roundedRectSizeSmaller</c>, <c>HWCompNodeWinRT.cpp</c> 1644-1649). WinUI's blur is a
    /// composition <c>DropShadow.BlurRadius</c>, whose Gaussian has a standard deviation of a third of it, as Windows
    /// renders composition drop shadows. <see cref="BoxShadow"/> takes a CSS blur, twice the deviation, so the blur passed on is two thirds of WinUI's.
    /// </summary>
    private static void PaintShadow(PaintContext context, Rect bounds, CornerRadii radii, in Theming.Shadow shadow, float fade)
    {
        if (!shadow.IsVisible)
            return;
        context.DrawShadow(bounds, radii, new BoxShadow(0, shadow.OffsetY, CssBlurOf(shadow.Blur), -1, Fade(shadow.Color, fade)));
    }

    /// <summary>The CSS blur (twice the standard deviation) of a composition blur radius (three times it).</summary>
    internal static float CssBlurOf(float compositionRadius) => compositionRadius * (2f / 3f);
}
