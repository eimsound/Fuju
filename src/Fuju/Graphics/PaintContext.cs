using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Styling;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// What nodes paint through, in logical pixels relative to their own top-left corner. It checks what it is given and
/// hands every command to what its window paints into: a <see cref="Scene"/> a renderer draws, or an
/// <see cref="IPaintSink"/>. Nothing a node paints depends on which.
/// </summary>
/// <remarks>
/// <para>
/// In a window a renderer draws, the accumulated translation, the logical-to-device scale and the current clip are
/// applied, what is painted is snapped to device pixels and appended to the scene in back-to-front order. Pixel snapping:
/// </para>
/// <list type="bullet">
/// <item>
/// Translations accumulate unrounded in logical pixels; rounding happens only when a primitive is
/// emitted, so it never compounds down the tree. Layout puts every node's position on the device pixel grid
/// (<see cref="PixelGrid"/>), so a node's origin is a whole device pixel; a translation within float error of a
/// whole number of device pixels is taken as that number, so that float error never flips a rounding.
/// </item>
/// <item>
/// A rectangle's left and right edges, and its top and bottom edges, are each rounded to the nearest
/// device pixel (halves round up). Two rectangles that share an edge in logical pixels therefore share
/// it in device pixels, with no gap and no overlap, and a rectangle's device size never depends on
/// anything but its own edges. Clip rectangles are snapped the same way.
/// </item>
/// <item>
/// Border widths are rounded to whole device pixels, with any non-zero width at least one pixel.
/// Corner radii are scaled but not rounded.
/// </item>
/// <item>
/// A glyph's baseline is rounded to the nearest device pixel. Its horizontal origin is split into a
/// whole device pixel and one of <see cref="GlyphAtlas.SubpixelSteps"/> subpixel positions (rounded to
/// the nearest), which selects the rasterisation; the sprite itself is placed on whole pixels.
/// </item>
/// </list>
/// <para>
/// <b>Retained paint.</b> Each node's paint is recorded as a range of the scene's record. A node whose
/// subtree is not marked as needing paint does not run its paint code: its range from the previous
/// frame is replayed into the new scene, through draw-order assignment, moved by a whole number of
/// device pixels if the node moved by that much. The rules are on <see cref="Node"/>.
/// </para>
/// </remarks>
public sealed class PaintContext
{
    private readonly PaintTarget _target;
    private PathBuilder? _shapePath;
    private PathBuilder? _brushRect;
    private BorderDasher? _borderDasher;
    private PathBuilder? _borderPath;
    private bool _reducesTransparency;

    /// <summary>Creates a context that paints into <paramref name="target"/>.</summary>
    internal PaintContext(PaintTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _target = target;
    }

    /// <summary>What this context paints into.</summary>
    internal PaintTarget Target => _target;

    /// <summary>
    /// Returns whether this context's renderer supports compiling and executing <paramref name="shader"/>.
    /// When <see langword="false"/>, layers using the shader fall back to built-in passes or omit it.
    /// </summary>
    public bool Supports(EffectShader shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        return _target.Supports(shader);
    }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale => _target.Scale;

    /// <summary>The current translation: where the painting node's top-left corner is, in logical window coordinates.</summary>
    public Point Origin => new(_target.X, _target.Y);

    /// <summary>The number of nodes whose paint code ran in the last frame.</summary>
    internal int PaintedNodes => _target.PaintedNodes;

    /// <summary>The number of nodes whose previous paint was replayed in the last frame (descendants of those not counted).</summary>
    internal int ReplayedNodes => _target.ReplayedNodes;

    /// <summary>The number of operations replayed in the last frame.</summary>
    internal int ReplayedOps => _target.ReplayedOps;

    /// <summary>The number of nodes whose range was left out of the last frame because nothing of it could be seen.</summary>
    internal int DroppedNodes => _target.DroppedNodes;

    /// <summary>The number of nodes the last patched frame painted again in place.</summary>
    internal int PatchedNodes => _target.PatchedNodes;

    /// <summary>Why the last frame that could have been patched was not, for tests and diagnostics; null if it was.</summary>
    internal string? PatchRefusal => _target.PatchRefusal;

    /// <summary>
    /// What nodes inherit while they paint (the window's <see cref="PaintEnvironment"/>); none for a context that paints on
    /// its own (a drag image).
    /// </summary>
    internal PaintEnvironment? Environment { get; set; }

    /// <summary>
    /// The theme in effect at the node being painted: the window's theme with every <c>.Theme(...)</c> above the node
    /// applied. A context that paints on its own (a drag image) has the application's light theme.
    /// </summary>
    public Theming.Theme Theme => Environment?.Theme ?? Theming.AppTheme.Light;

    /// <summary>
    /// The colour text and icons take at the node being painted when they set none: the foreground a node above set, else
    /// <see cref="Theming.ThemeColors.Foreground"/>.
    /// </summary>
    public Color Foreground => Environment is { HasForeground: true } environment ? environment.Foreground : Theme.Get(Theming.ThemeColors.Foreground);

    /// <summary>Whether the node being painted is disabled, itself or through an ancestor.</summary>
    public bool IsDisabled => Environment is { DisabledDepth: > 0 };

    /// <summary>
    /// Whether translucent surfaces in the window being painted fall back to solid fills: follows
    /// <see cref="Theming.AppTheme.ReducesTransparency"/> and the system's setting.
    /// </summary>
    public bool ReducesTransparency => Environment?.ReducesTransparency ?? _reducesTransparency;

    internal void SetReducesTransparency(bool value) => _reducesTransparency = value;

    /// <summary>
    /// Whether the target draws the text that glyph runs stand for, so that painting gives the source characters with
    /// them; a target that draws the glyphs themselves is spared finding them.
    /// </summary>
    internal bool ReadsText => _target.ReadsText;

    /// <summary>
    /// Whether what the target holds now draws <paramref name="bitmap"/>, so that a change of the bitmap's pixels alone
    /// needs a frame.
    /// </summary>
    internal bool Shows(Bitmap bitmap) => _target.Shows(bitmap);

    /// <summary>A node unmounted from the window dropped the bitmaps it drew.</summary>
    internal void OnImagesReleased(Node node) => _target.OnImagesReleased(node);

    /// <summary>The window closed: the target keeps no bitmap for any node.</summary>
    internal void ForgetImages() => _target.ForgetImages();

    /// <summary>
    /// Fills a rectangle with optional border and rounded corners. Nothing is emitted if both the fill
    /// and the border are invisible.
    /// </summary>
    /// <param name="bounds">The rectangle, relative to the painting node.</param>
    /// <param name="background">The fill colour.</param>
    /// <param name="borderColor">The border colour.</param>
    /// <param name="borderWidths">The border width on each side, drawn inside the rectangle.</param>
    /// <param name="cornerRadii">The corner radii.</param>
    public void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)
    {
        bool hasBorder = borderColor.A > 0 &&
            (borderWidths.Left > 0 || borderWidths.Top > 0 || borderWidths.Right > 0 || borderWidths.Bottom > 0);
        if (background.A <= 0 && !hasBorder)
            return;

        _target.FillQuad(bounds, background, hasBorder ? borderColor : default, hasBorder ? borderWidths : default, cornerRadii);
    }

    /// <summary>Fills a rectangle with one colour.</summary>
    public void FillRect(Rect bounds, Color color) => FillQuad(bounds, color, default, default, default);

    /// <summary>Fills a rectangle with a brush: a colour, or a gradient laid over the rectangle.</summary>
    /// <param name="bounds">The rectangle, relative to the painting node.</param>
    /// <param name="brush">The brush; its coordinates are in the same logical units as <paramref name="bounds"/>.</param>
    /// <remarks>See <see cref="FillRect(Rect, CornerRadii, in PaintBrush)"/>.</remarks>
    public void FillRect(Rect bounds, in PaintBrush brush) => FillRect(bounds, default, in brush);

    /// <summary>
    /// Fills a rectangle with rounded corners with a brush: a colour, or a linear, radial, focal radial or sweep gradient.
    /// A stroked brush (<see cref="PaintBrush.Stroked"/>) strokes the rectangle's outline instead, centred on its edge: a
    /// gradient border.
    /// </summary>
    /// <param name="bounds">The rectangle, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii.</param>
    /// <param name="brush">
    /// The brush; its points and radii are in the same logical units as <paramref name="bounds"/>, so a gradient across the
    /// rectangle from its left edge to its right is <c>LinearGradient(new Point(bounds.X, 0), new Point(bounds.Right, 0), ...)</c>.
    /// </param>
    /// <remarks>
    /// A solid, unstroked brush is drawn as <see cref="FillQuad"/> draws a colour, snapped to device pixels. A gradient is
    /// drawn as a path, anti-aliased, and not snapped. Nothing is allocated once the context's buffers have grown.
    /// </remarks>
    public void FillRect(Rect bounds, CornerRadii cornerRadii, in PaintBrush brush)
    {
        if (brush.Kind == PaintBrushKind.Solid && !brush.IsStroke && !(brush.Blur > 0))
        {
            FillQuad(bounds, brush.Color.WithAlpha(brush.Color.A * brush.Opacity), default, default, cornerRadii);
            return;
        }

        if (!(bounds.Width > 0) || !(bounds.Height > 0) || !(brush.Opacity > 0))
            return;
        PathBuilder path = (_brushRect ??= new PathBuilder()).Clear();
        AddRoundedRect(path, bounds, cornerRadii.Clamp(bounds.Width, bounds.Height));
        DrawPath(path, default, 1, in brush);
    }

    // A rounded rectangle as a closed path of lines and quarter-ellipse cubics.
    private static void AddRoundedRect(PathBuilder path, Rect r, CornerRadii radii)
    {
        const float K = 0.5522847f; // The cubic control distance, as a fraction of the radius, that approximates a quarter circle.
        float l = r.X, t = r.Y, rt = r.X + r.Width, b = r.Y + r.Height;
        float tl = radii.TopLeft, tr = radii.TopRight, br = radii.BottomRight, bl = radii.BottomLeft;
        path.MoveTo(l + tl, t).LineTo(rt - tr, t);
        if (tr > 0)
            path.CubicTo(rt - tr + tr * K, t, rt, t + tr - tr * K, rt, t + tr);
        path.LineTo(rt, b - br);
        if (br > 0)
            path.CubicTo(rt, b - br + br * K, rt - br + br * K, b, rt - br, b);
        path.LineTo(l + bl, b);
        if (bl > 0)
            path.CubicTo(l + bl - bl * K, b, l, b - bl + bl * K, l, b - bl);
        path.LineTo(l, t + tl);
        if (tl > 0)
            path.CubicTo(l, t + tl - tl * K, l + tl - tl * K, t, l + tl, t);
        path.Close();
    }

    /// <summary>
    /// Fills a rectangle with one colour, emitting it even fully transparent: for something that shows and hides from frame to
    /// frame (a caret), whose paint then keeps its shape and is patched in place (ScenePaintTarget.Patch.cs).
    /// </summary>
    public void FillRectKeepingPlace(Rect bounds, Color color)
    {
        _target.FillQuad(bounds, color, default, default, default);
    }

    /// <summary>Draws a shaped line of text.</summary>
    /// <param name="line">The shaped line.</param>
    /// <param name="baselineOrigin">Where the line's origin on the baseline goes, relative to the painting node.</param>
    /// <param name="fontSize">The size the line was shaped at, in logical pixels.</param>
    /// <param name="color">The text colour.</param>
    public void DrawGlyphs(ShapedLine line, Point baselineOrigin, float fontSize, Color color)
    {
        ArgumentNullException.ThrowIfNull(line);
        DrawGlyphs(line.Glyphs, baselineOrigin, fontSize, color);
    }

    /// <summary>Draws positioned glyphs, as <see cref="DrawGlyphs(ShapedLine, Point, float, Color)"/> does a line's.</summary>
    /// <param name="glyphs">The glyphs, positioned relative to <paramref name="baselineOrigin"/>.</param>
    /// <param name="baselineOrigin">Where their origin falls, on the baseline, relative to the painting node.</param>
    /// <param name="fontSize">The font size they were shaped at, in logical pixels.</param>
    /// <param name="color">The colour.</param>
    /// <remarks>
    /// Colour glyphs (emoji) are drawn in their own colours at full opacity, ordered with the other glyphs, as the
    /// platforms' text stacks draw them: <paramref name="color"/> reaches only the parts drawn in "the text colour", and
    /// its alpha not at all, except that a fully transparent colour draws nothing. See
    /// <see cref="ITextSystem.RasterizeColorGlyph"/>.
    /// </remarks>
    public void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color) =>
        DrawGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs: true);

    /// <summary>
    /// Draws positioned glyphs and strokes their outlines, under their fill or over it as <paramref name="stroke"/> says:
    /// a text halo or an outlined title. A transparent <paramref name="color"/> draws the stroke alone.
    /// </summary>
    /// <param name="glyphs">The glyphs, positioned relative to <paramref name="baselineOrigin"/>.</param>
    /// <param name="baselineOrigin">Where their origin falls, on the baseline, relative to the painting node.</param>
    /// <param name="fontSize">The font size they were shaped at, in logical pixels.</param>
    /// <param name="color">The fill's colour.</param>
    /// <param name="stroke">The stroke; a colour token resolves in <see cref="Theme"/>.</param>
    /// <remarks>
    /// The stroke follows each glyph's outline (<see cref="ITextSystem.AppendGlyphOutline"/>) where the fill is drawn.
    /// A glyph without an outline (a colour glyph, or one of a system the text system cannot outline) is filled only.
    /// </remarks>
    public void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, in TextStroke stroke) =>
        DrawGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs: true, opacity: 1, default, 0, float.NaN, isRightToLeft: false,
            stroke: stroke.ResolvedIn(Theme));

    /// <summary>Draws positioned glyphs filled with a brush: a colour, or a gradient across the text.</summary>
    /// <param name="glyphs">The glyphs, positioned relative to <paramref name="baselineOrigin"/>.</param>
    /// <param name="baselineOrigin">Where their origin falls, on the baseline, relative to the painting node.</param>
    /// <param name="fontSize">The font size they were shaped at, in logical pixels.</param>
    /// <param name="brush">
    /// The brush; its points and radii are in the same logical units as <paramref name="baselineOrigin"/>. A stroked brush
    /// (<see cref="PaintBrush.Stroked"/>) is used as its fill.
    /// </param>
    /// <remarks>
    /// <para>
    /// A solid brush draws as <see cref="DrawGlyphs(ReadOnlySpan{ShapedGlyph}, Point, float, Color)"/> does, with its colour
    /// at its opacity. A gradient is shown wherever the glyphs cover, with their anti-aliasing, by drawing them in a
    /// layer and filling the layer's rectangle with the gradient where they are (<see cref="LayerOperator.SourceIn"/>). A
    /// colour glyph (emoji) is tinted by the gradient as well.
    /// </para>
    /// <para>
    /// Where the renderer cannot run layer operators (see <see cref="Supports(EffectShader)"/>; WebGL 2), the glyphs are
    /// drawn in the gradient's first stop's colour. A paint sink (<see cref="IPaintSink"/>) receives the brush with the run
    /// (<see cref="PaintGlyphRun.HasBrush"/>), and a sink that cannot paint it does the same.
    /// </para>
    /// </remarks>
    public void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush)
    {
        if (brush.Kind == PaintBrushKind.Solid)
        {
            DrawGlyphs(glyphs, baselineOrigin, fontSize, brush.Color.WithAlpha(brush.Color.A * brush.Opacity));
            return;
        }

        if (glyphs.IsEmpty || !(brush.Opacity > 0) || brush.Stops.IsEmpty)
            return;
        Color first = brush.Stops[0].Color;
        first = first.WithAlpha(first.A * brush.Opacity);
        if (_target.TryDrawGradientGlyphs(new PaintGlyphRun(glyphs, default, 0, baselineOrigin, fontSize, float.NaN, first, 1,
            isRightToLeft: false, drawsColorGlyphs: true, brush: in brush, hasBrush: true)))
        {
            return;
        }

        // The run's ink lies within a generous box about its glyphs: a tall mark above the line or a descender below it.
        float minX = float.MaxValue, maxX = float.MinValue;
        foreach (ref readonly ShapedGlyph glyph in glyphs)
        {
            minX = MathF.Min(minX, glyph.X);
            maxX = MathF.Max(maxX, glyph.X);
        }

        var bounds = new Rect(baselineOrigin.X + minX - fontSize - 1, baselineOrigin.Y - fontSize * 1.5f - 1,
            maxX - minX + fontSize * 2 + 2, fontSize * 2.25f + 2);
        PushLayer(bounds, default(CornerRadii), 1);
        DrawGlyphs(glyphs, baselineOrigin, fontSize, Color.White);
        PushLayer(bounds, LayerOperator.SourceIn);
        FillRect(bounds, in brush);
        PopLayer();
        PopLayer();
    }

    /// <summary>Draws positioned glyphs, with or without the colour glyphs among them.</summary>
    /// <param name="glyphs">The glyphs, positioned relative to <paramref name="baselineOrigin"/>.</param>
    /// <param name="baselineOrigin">Where their origin falls, on the baseline, relative to the painting node.</param>
    /// <param name="fontSize">The font size they were shaped at, in logical pixels.</param>
    /// <param name="color">The colour.</param>
    /// <param name="colorGlyphs">Whether to draw colour glyphs; false for a pass that redraws text in another colour over itself.</param>
    internal void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs) =>
        DrawGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs, opacity: 1);

    /// <summary>
    /// Draws positioned glyphs at an opacity that reaches every glyph, the colour glyphs among them through their tint,
    /// as the node's opacity does; the text colour's own alpha still does not reach colour glyphs. For text effects.
    /// </summary>
    /// <param name="glyphs">The glyphs, positioned relative to <paramref name="baselineOrigin"/>.</param>
    /// <param name="baselineOrigin">Where their origin falls, on the baseline, relative to the painting node.</param>
    /// <param name="fontSize">The font size they were shaped at, in logical pixels.</param>
    /// <param name="color">The colour.</param>
    /// <param name="colorGlyphs">Whether to draw colour glyphs.</param>
    /// <param name="opacity">The opacity, from 0 to 1.</param>
    internal void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity) =>
        DrawGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs, opacity, default, 0, float.NaN, isRightToLeft: false);

    internal void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity,
        ReadOnlySpan<char> text, int textStart, float advance, bool isRightToLeft, FontFeatures? features = null, in TextStroke stroke = default)
    {
        bool stroked = stroke.IsVisible && stroke.Color.A > 0;
        if (glyphs.IsEmpty || (color.A <= 0 && !stroked) || opacity <= 0)
            return;
        _target.DrawGlyphs(new PaintGlyphRun(glyphs, text, textStart, baselineOrigin, fontSize, advance, color, opacity, isRightToLeft, colorGlyphs,
            features, stroked ? stroke : default));
    }

    /// <summary>Draws the shadow of a rounded box, as CSS <c>box-shadow</c> does.</summary>
    /// <param name="bounds">The box that casts the shadow, relative to the painting node.</param>
    /// <param name="cornerRadii">The box's corner radii.</param>
    /// <param name="shadow">The shadow.</param>
    /// <remarks>
    /// Paint a drop shadow before the box it belongs to: it is cut out where the box is, and shares the
    /// box's draw order. Paint an inset shadow after the box's background.
    /// </remarks>
    public void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)
    {
        if (shadow.Color.A <= 0)
            return;
        _target.DrawShadow(bounds, cornerRadii, in shadow);
    }

    /// <summary>Draws a straight or wavy line, such as an underline, a strikethrough or a spelling squiggle.</summary>
    /// <param name="x">The left end of the line, relative to the painting node.</param>
    /// <param name="y">The top of a straight line, or the centre of a wavy one, relative to the painting node.</param>
    /// <param name="width">The length of the line.</param>
    /// <param name="thickness">The line's thickness; at least one device pixel.</param>
    /// <param name="color">The colour.</param>
    /// <param name="wavy">
    /// Whether the line is wavy. A wavy line swings by its thickness either side of its centre, with a
    /// period of six times its thickness (both in device pixels, the thickness at least one).
    /// </param>
    public void DrawUnderline(float x, float y, float width, float thickness, Color color, bool wavy = false)
    {
        if (color.A <= 0 || width <= 0)
            return;
        _target.DrawUnderline(new Rect(x, y, width, thickness), color, wavy);
    }

    /// <summary>Draws a bitmap scaled to a rectangle.</summary>
    /// <param name="bitmap">The bitmap; uploaded to this window's renderer on first use.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>; the edge is anti-aliased.</param>
    /// <param name="opacity">The opacity, from 0 to 1.</param>
    /// <param name="nearest">Whether to sample the nearest pixel instead of filtering (pixel art).</param>
    /// <exception cref="ObjectDisposedException">The bitmap has been disposed.</exception>
    public void DrawImage(Bitmap bitmap, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1, bool nearest = false)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        DrawImage(bitmap, new Rect(0, 0, bitmap.Width, bitmap.Height), bounds, cornerRadii, new Color(1, 1, 1, opacity), nearest);
    }

    /// <summary>Draws part of a bitmap scaled to a rectangle, multiplied by a tint.</summary>
    /// <param name="bitmap">The bitmap; uploaded to this window's renderer on first use.</param>
    /// <param name="source">The part of the bitmap to draw, in its pixels.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>; the edge is anti-aliased.</param>
    /// <param name="tint">Multiplies every pixel; white draws the bitmap as it is, and its alpha is the opacity.</param>
    /// <param name="nearest">Whether to sample the nearest pixel instead of filtering (pixel art).</param>
    /// <exception cref="ObjectDisposedException">The bitmap has been disposed.</exception>
    public void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (tint.A > 0)
            _target.DrawImage(bitmap, source, bounds, cornerRadii, tint, nearest);
    }

    /// <summary>Draws an external zero-copy GPU texture scaled into a rectangle, optionally rounded, translucent and turned.</summary>
    /// <param name="texture">The external texture bound to this window's renderer.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>.</param>
    /// <param name="opacity">Opacity multiplier from 0 to 1.</param>
    /// <param name="nearest">Whether to sample the nearest texel instead of filtering.</param>
    /// <param name="orientation">How the texture is turned or mirrored to fill <paramref name="bounds"/>.</param>
    /// <remarks>A window that paints into an <see cref="IPaintSink"/> has no external or video textures (creating one throws <see cref="NotSupportedException"/>), and this draws nothing there.</remarks>
    public void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1, bool nearest = false,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if (texture.TryGetDrawable(out _, out int width, out int height))
            DrawExternalTexture(texture, new Rect(0, 0, width, height), bounds, cornerRadii, new Color(1, 1, 1, Math.Clamp(opacity, 0f, 1f)), nearest, orientation);
    }

    /// <summary>Draws part of an external zero-copy GPU texture into a rectangle, tinted, optionally rounded and turned.</summary>
    /// <param name="texture">The external texture bound to this window's renderer.</param>
    /// <param name="source">The sub-rectangle to sample, in texels.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>.</param>
    /// <param name="tint">Tint and alpha multiplier.</param>
    /// <param name="nearest">Whether to sample the nearest texel instead of filtering.</param>
    /// <param name="orientation">
    /// How <paramref name="source"/> is turned or mirrored to fill <paramref name="bounds"/>: under a quarter turn its rows
    /// fill the bounds' columns. <see cref="ImageOrientations.Fit"/> gives the source and bounds that fill a box.
    /// </param>
    /// <remarks>A window that paints into an <see cref="IPaintSink"/> has no external or video textures (creating one throws <see cref="NotSupportedException"/>), and this draws nothing there.</remarks>
    public void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if (tint.A > 0 && source.Width > 0 && source.Height > 0)
            _target.DrawExternalTexture(texture, source, bounds, cornerRadii, tint, nearest, orientation);
    }

    /// <summary>Draws the last frame written to a video texture, scaled into a rectangle, optionally rounded, translucent and turned.</summary>
    /// <param name="texture">The video texture of this window.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>.</param>
    /// <param name="opacity">Opacity multiplier from 0 to 1.</param>
    /// <param name="orientation">How the frame is turned or mirrored to fill <paramref name="bounds"/>.</param>
    /// <remarks>A window that paints into an <see cref="IPaintSink"/> has no external or video textures (creating one throws <see cref="NotSupportedException"/>), and this draws nothing there.</remarks>
    public void DrawVideoTexture(VideoTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        ArgumentNullException.ThrowIfNull(texture);
        DrawVideoTexture(texture, new Rect(0, 0, texture.Width, texture.Height), bounds, cornerRadii,
            new Color(1, 1, 1, Math.Clamp(opacity, 0f, 1f)), orientation);
    }

    /// <summary>Draws part of the last frame written to a video texture into a rectangle, tinted, optionally rounded and turned.</summary>
    /// <param name="texture">The video texture of this window.</param>
    /// <param name="source">The part of the frame to draw, in its pixels.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>.</param>
    /// <param name="tint">Tint and alpha multiplier.</param>
    /// <param name="orientation">
    /// How <paramref name="source"/> is turned or mirrored to fill <paramref name="bounds"/>: under a quarter turn its rows
    /// fill the bounds' columns. <see cref="ImageOrientations.Fit"/> gives the source and bounds that fill a box.
    /// </param>
    /// <remarks>A window that paints into an <see cref="IPaintSink"/> has no external or video textures (creating one throws <see cref="NotSupportedException"/>), and this draws nothing there.</remarks>
    public void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if (tint.A > 0 && source.Width > 0 && source.Height > 0)
            _target.DrawVideoTexture(texture, source, bounds, cornerRadii, tint, orientation);
    }

    /// <summary>Fills a path with one colour, under the path's <see cref="VectorPath.FillRule"/>.</summary>
    /// <param name="path">The path.</param>
    /// <param name="origin">Where the path's point (0, 0) goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <param name="color">The colour.</param>
    /// <remarks>
    /// The path's curves are flattened at the device scale (including a paint-time scale) and each contour becomes a fan
    /// of triangles, kept with the path for the next paint at the same scale; the renderer fills them with four samples
    /// per pixel, wherever a transform shows them (see <see cref="PathFill"/>). See <see cref="VectorPath"/>.
    /// </remarks>
    public void FillPath(VectorPath path, Point origin, float scale, Color color)
    {
        ArgumentNullException.ThrowIfNull(path);
        FillPath(path, origin, scale, color, float.NaN, snap: false);
    }

    /// <summary>Strokes a path with one colour, as SVG's <c>stroke</c> does.</summary>
    /// <param name="path">The path.</param>
    /// <param name="origin">Where the path's point (0, 0) goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <param name="color">The colour.</param>
    /// <param name="width">
    /// The stroke's width, centred on the path: in path units, so that it scales with the path, or with
    /// <paramref name="nonScaling"/> in logical pixels.
    /// </param>
    /// <param name="join">The shape of corners; SVG's default is <see cref="StrokeJoin.Miter"/>.</param>
    /// <param name="cap">The shape of open ends; SVG's default is <see cref="StrokeCap.Butt"/>.</param>
    /// <param name="miterLimit">The largest ratio of a miter's length to the stroke width before it is bevelled, as SVG's <c>stroke-miterlimit</c>; at least one.</param>
    /// <param name="dash">The dashes to cut the stroke into, in the width's units, or <see langword="null"/> for a solid stroke.</param>
    /// <param name="nonScaling">
    /// Whether the width and the dashes are in the window's logical pixels whatever scales the path (<paramref name="scale"/>,
    /// <see cref="PushTransform(in AffineTransform)"/> and the other transforms painted), as SVG's
    /// <c>vector-effect: non-scaling-stroke</c> strokes: a line one pixel wide stays so as the path is zoomed.
    /// </param>
    /// <remarks>
    /// <para>
    /// The stroke is turned into a fill outline on the CPU and drawn as <see cref="FillPath(VectorPath, Point, float, Color)"/>
    /// draws a path; the outline is always filled with the non-zero rule.
    /// </para>
    /// <para>
    /// A solid stroke with <paramref name="nonScaling"/> keeps its outline with the path as a point of the path and an
    /// offset for each vertex, so that painted at another scale or width its triangles are moved, not stroked again: a zoom
    /// that changes <paramref name="scale"/> and the width every frame strokes the path once. It is stroked again when the
    /// width grows past twice the one it was stroked at, above the scale it was stroked at when the path has curves (whose
    /// chords would show), and where the scale shrinks so far against the width that a gentle turn its outline runs through
    /// would fold. A dashed one is cut again at every scale, its dashes being in pixels. Under a transform shown otherwise than it was painted
    /// (<see cref="PushTransform(float, float, float, float, float, float, float, float)"/>), the stroke scales with the
    /// difference until it is painted again.
    /// </para>
    /// </remarks>
    public void StrokePath(VectorPath path, Point origin, float scale, Color color, float width,
        StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4, DashPattern? dash = null, bool nonScaling = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(width > 0))
            return;
        Stroke(new PaintPath(path, origin, scale, stroked: true),
            PaintBrush.SolidStroke(color, width, join, cap, MathF.Max(1, miterLimit), dash, nonScaling));
    }

    /// <summary>
    /// Fills the shape a builder holds now, as <see cref="FillPath(VectorPath, Point, float, Color)"/> fills a path, without
    /// creating a <see cref="VectorPath"/>: for a shape rebuilt every frame, such as a progress ring's arc.
    /// </summary>
    /// <param name="path">The builder; what <see cref="PathBuilder.ToPath"/> would return is filled.</param>
    /// <param name="origin">Where the path's point (0, 0) goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <param name="color">The colour.</param>
    /// <remarks>
    /// The shape is flattened and triangulated at every call, into memory the paint context reuses, so a shape that
    /// changes every frame allocates nothing once the buffers have grown. A shape that does not change from frame to
    /// frame is cheaper as a <see cref="VectorPath"/>, whose triangles are kept.
    /// </remarks>
    public void FillPath(PathBuilder path, Point origin, float scale, Color color)
    {
        ArgumentNullException.ThrowIfNull(path);
        Fill(new PaintPath(path, origin, scale), color);
    }

    /// <summary>
    /// Strokes the shape a builder holds now, as <see cref="StrokePath(VectorPath, Point, float, Color, float, StrokeJoin, StrokeCap, float, DashPattern, bool)"/>
    /// strokes a path, without creating a <see cref="VectorPath"/>; see <see cref="FillPath(PathBuilder, Point, float, Color)"/>.
    /// </summary>
    /// <param name="path">The builder.</param>
    /// <param name="origin">Where the path's point (0, 0) goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <param name="color">The colour.</param>
    /// <param name="width">The stroke's width, in path units, or with <paramref name="nonScaling"/> in logical pixels.</param>
    /// <param name="join">The shape of corners.</param>
    /// <param name="cap">The shape of open ends.</param>
    /// <param name="miterLimit">The miter limit; at least one.</param>
    /// <param name="dash">The dashes to cut the stroke into, in the width's units, or <see langword="null"/> for a solid stroke.</param>
    /// <param name="nonScaling">Whether the width and the dashes are in logical pixels whatever scales the path, as SVG's <c>non-scaling-stroke</c>.</param>
    public void StrokePath(PathBuilder path, Point origin, float scale, Color color, float width,
        StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4, DashPattern? dash = null, bool nonScaling = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(width > 0))
            return;
        Stroke(new PaintPath(path, origin, scale, stroked: true),
            PaintBrush.SolidStroke(color, width, join, cap, MathF.Max(1, miterLimit), dash, nonScaling));
    }

    /// <summary>
    /// Fills what a builder holds, as <see cref="FillPath(PathBuilder, Point, float, Color)"/> does; with
    /// <paramref name="snap"/>, the origin is rounded to a whole device pixel, as an icon's is, which keeps a shape designed
    /// on a pixel grid sharp.
    /// </summary>
    public void FillPath(PathBuilder path, Point origin, float scale, Color color, bool snap) =>
        Fill(new PaintPath(path, origin, scale, snap: snap), color);

    /// <summary>
    /// Fills a path, as <see cref="FillPath(VectorPath, Point, float, Color)"/> does; with <paramref name="snap"/>, the
    /// origin is rounded to a whole device pixel, as an icon's is.
    /// </summary>
    public void FillPath(VectorPath path, Point origin, float scale, Color color, bool snap) =>
        FillPath(path, origin, scale, color, float.NaN, snap);

    /// <summary>
    /// Fills a path with x first mirrored about the vertical line <paramref name="mirrorAxis"/> (in path units; NaN for not
    /// mirrored), as <see cref="FillPath(VectorPath, Point, float, Color, bool)"/> fills one: an icon in a right-to-left layout.
    /// </summary>
    internal void FillPath(VectorPath path, Point origin, float scale, Color color, float mirrorAxis, bool snap)
    {
        if (path.ColorData is { } colorPath)
        {
            colorPath.Draw(this, path, origin, scale, color, mirrorAxis, snap);
            return;
        }

        var whole = new PaintPath(path, origin, scale, mirrorAxis, snap: snap);
        if (!path.HasLayers)
        {
            Fill(in whole, color);
            return;
        }

        if (color.A <= 0 || !CanDraw(in whole) || _target.TryDrawLayers(in whole, PaintBrush.SolidFill(color)))
            return;
        for (int i = 0; i < path.LayerCount; i++)
        {
            path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
            if (!verbs.IsEmpty)
                _target.DrawPath(whole.Part(verbs, coordinates, path.FillRule), PaintBrush.SolidFill(color, alpha / 255f));
        }
    }

    /// <summary>
    /// Fills what a builder holds with bounds that hold <paramref name="extent"/> (in the builder's coordinates) whatever
    /// the shape: a shape that changes inside it every frame (a progress ring's arc) keeps its bounds, so that its frames
    /// are patched in place (ScenePaintTarget.Patch.cs).
    /// </summary>
    public void FillPath(PathBuilder path, Point origin, float scale, Color color, Rect extent) =>
        Fill(new PaintPath(path, origin, scale, extent: extent), color);

    private static bool CanDraw(in PaintPath path) => !path.Commands.IsEmpty && path.Scale > 0 && float.IsFinite(path.Scale);

    private void Fill(in PaintPath path, Color color)
    {
        if (color.A > 0 && CanDraw(in path))
            _target.DrawPath(in path, PaintBrush.SolidFill(color));
    }

    /// <summary>Strokes a path with a brush whose stroke has a width; an application that never comes here links no stroker.</summary>
    private void Stroke(in PaintPath path, in PaintBrush brush)
    {
        if (brush.Kind == PaintBrushKind.Solid && brush.Color.A <= 0 || !CanDraw(in path))
            return;
        _target.EnsureStroker();
        _target.DrawPath(in path, in brush);
    }

    /// <summary>
    /// Fills or strokes the shape a builder holds now with a brush: a colour, a linear, radial, focal radial or sweep gradient or a picture (<see cref="PaintBrush.Image(TextureId, Size, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>) in the builder's
    /// coordinates, filling the shape or laid along a stroke (<see cref="PaintBrush.Stroked"/>). Nothing is kept from call to
    /// call, the stops included, so a shape and a gradient that both change every frame (an animation's) allocate nothing once
    /// the paint context's buffers have grown.
    /// </summary>
    /// <param name="path">The builder; what <see cref="PathBuilder.ToPath"/> would return is painted.</param>
    /// <param name="origin">Where the path's point (0, 0) goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit, the gradient's included.</param>
    /// <param name="brush">How it is painted.</param>
    public void DrawPath(PathBuilder path, Point origin, float scale, in PaintBrush brush)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (brush.IsStroke && !(brush.StrokeWidth > 0))
            return;
        var painted = new PaintPath(path, origin, scale, stroked: brush.IsStroke);
        if (brush.Kind != PaintBrushKind.Solid)
        {
            if (!(brush.Opacity > 0))
                return;
            if (brush.IsStroke)
                Stroke(in painted, in brush);
            else if (CanDraw(in painted))
                _target.DrawPath(in painted, in brush);
            return;
        }

        Color color = brush.Color.WithAlpha(brush.Color.A * brush.Opacity);
        if (brush.IsStroke)
        {
            PaintBrush stroke = PaintBrush.SolidStroke(color, brush.StrokeWidth, brush.StrokeJoin, brush.StrokeCap, brush.MiterLimit, brush.Dash, brush.IsNonScaling);
            Stroke(in painted, brush.Blur > 0 ? stroke.Blurred(brush.Blur) : stroke);
        }
        else if (!(brush.Blur > 0))
        {
            Fill(in painted, color);
        }
        else if (color.A > 0 && CanDraw(in painted))
        {
            _target.DrawPath(in painted, PaintBrush.SolidFill(color).Blurred(brush.Blur));
        }
    }

    /// <summary>
    /// Paints a colour path with the paints of its shapes, at <paramref name="alpha"/>. Only <see cref="ColorPath.Draw"/> calls
    /// this, so that an application without colour paths does not link them.
    /// </summary>
    internal void DrawColorPath(in PaintPath path, ColorPath colors, float alpha)
    {
        if (_target.TryDrawColorPath(in path, colors, alpha))
            return;
        for (int i = 0; i < colors.Shapes.Length; i++)
        {
            ColorPath.ColorShape shape = colors.Shapes[i];
            colors.GetShape(path.Source!, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
            if (verbs.IsEmpty)
                continue;
            PaintPath part = path.Part(verbs, coordinates, shape.FillRule);
            foreach (VectorPaint paint in shape.Paints)
                _target.DrawPath(in part, paint.ToBrush(alpha));
        }
    }

    /// <summary>
    /// Starts a layer: what is painted until <see cref="PopLayer"/> is drawn offscreen and composited
    /// back as one, at <paramref name="opacity"/>. Overlapping content inside it does not show through
    /// itself, unlike content that is each made translucent on its own.
    /// </summary>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    public void PushLayer(float opacity = 1)
    {
        _target.PushLayer(new PaintLayer(hasBounds: false, default, default, opacity, default, default));
    }

    /// <summary>
    /// Starts a layer confined to a rounded rectangle and composites it at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased.</param>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity = 1)
    {
        _target.PushLayer(new PaintLayer(hasBounds: true, bounds, cornerRadii, opacity, default, default));
    }

    /// <summary>
    /// Starts a layer confined to a rectangle whose contents are combined with what is already drawn behind it by
    /// <paramref name="mode"/> and composited at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="mode">How the layer is blended with the backdrop. <see cref="BlendMode.Normal"/> is a plain layer.</param>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    /// <remarks>
    /// Where the renderer cannot run the blend (see <see cref="Supports(EffectShader)"/>; WebGL 2 and any renderer
    /// without effect shaders), the layer is drawn as <see cref="BlendMode.Normal"/>.
    /// </remarks>
    public void PushLayer(Rect bounds, BlendMode mode, float opacity = 1) =>
        PushLayer(bounds, default(CornerRadii), mode, opacity);

    /// <summary>
    /// Starts a layer confined to a rounded rectangle whose contents are combined with what is already drawn behind it
    /// by <paramref name="mode"/> and composited at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased.</param>
    /// <param name="mode">How the layer is blended with the backdrop. <see cref="BlendMode.Normal"/> is a plain layer.</param>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    /// <remarks>
    /// Where the renderer cannot run the blend (see <see cref="Supports(EffectShader)"/>; WebGL 2 and any renderer
    /// without effect shaders), the layer is drawn as <see cref="BlendMode.Normal"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined blend mode.</exception>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity = 1)
    {
        if (!BlendModes.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode), (int)mode, "The blend mode is not defined.");
        if (mode == BlendMode.Normal)
        {
            PushLayer(bounds, cornerRadii, opacity);
            return;
        }

        if (_target.TryPushCombinedLayer(new PaintLayer(hasBounds: true, bounds, cornerRadii, opacity, default, default, mode)))
            return;
        if (mode == BlendMode.PlusLighter)
            PushLayer(bounds, cornerRadii, LayerOperator.Plus, opacity);
        else if (SceneRendering.IsSupported && _target.Supports(BlendModes.Shader)) // A sink takes the layer whole: without scenes, the shader is not linked.
            PushLayer(bounds, cornerRadii, BlendModes.Passes, BlendModes.Parameters.AsSpan((int)mode, 1), opacity);
        else
            PushLayer(bounds, cornerRadii, opacity);
    }

    /// <summary>
    /// Starts a layer confined to a rectangle whose contents are composited with what is already drawn behind it by
    /// <paramref name="op"/>, replacing it inside the rectangle, at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="op">How the layer and what is behind it are combined; see <see cref="LayerOperator"/> for track mattes and masks.</param>
    /// <param name="opacity">How far the result replaces the backdrop, from 0 (not at all) to 1.</param>
    /// <remarks>
    /// Where the renderer cannot run the operator (see <see cref="Supports(EffectShader)"/>; WebGL 2 and any renderer
    /// without effect shaders), the layer is drawn as a plain layer: its content over what is behind it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="op"/> is not a defined operator.</exception>
    public void PushLayer(Rect bounds, LayerOperator op, float opacity = 1) =>
        PushLayer(bounds, default(CornerRadii), op, opacity);

    /// <summary>
    /// Starts a layer confined to a rounded rectangle whose contents are composited with what is already drawn behind
    /// it by <paramref name="op"/>, replacing it inside the shape, at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased, and the backdrop shows through the edge pixels in proportion.</param>
    /// <param name="op">How the layer and what is behind it are combined; see <see cref="LayerOperator"/> for track mattes and masks.</param>
    /// <param name="opacity">How far the result replaces the backdrop, from 0 (not at all) to 1.</param>
    /// <remarks>
    /// Where the renderer cannot run the operator (see <see cref="Supports(EffectShader)"/>; WebGL 2 and any renderer
    /// without effect shaders), the layer is drawn as a plain layer: its content over what is behind it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="op"/> is not a defined operator.</exception>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity = 1)
    {
        if (!LayerOperators.IsDefined(op))
            throw new ArgumentOutOfRangeException(nameof(op), (int)op, "The layer operator is not defined.");

        if (_target.TryPushCombinedLayer(new PaintLayer(hasBounds: true, bounds, cornerRadii, opacity, default, default, BlendMode.Normal, op)))
            return;
        if (SceneRendering.IsSupported && _target.Supports(LayerOperators.Shader)) // As for a blend mode.
            PushLayer(bounds, cornerRadii, LayerOperators.Passes, LayerOperators.Parameters.AsSpan((int)op, 1), opacity);
        else
            PushLayer(bounds, cornerRadii, opacity);
    }

    /// <summary>Starts a layer with a single 2D effect pass confined to a rounded rectangle.</summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased.</param>
    /// <param name="pass">The effect pass to execute.</param>
    /// <param name="parameters">The packed <see cref="Vector4"/> parameters referenced by shader passes.</param>
    /// <param name="opacity">The opacity of the final composited output, from 0 to 1.</param>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, EffectPass pass,
        ReadOnlySpan<Vector4> parameters = default, float opacity = 1) =>
        PushLayer(bounds, cornerRadii, MemoryMarshal.CreateReadOnlySpan(ref pass, 1), parameters, opacity);

    /// <summary>Starts a layer with a multi-pass 2D effect chain confined to a rounded rectangle.</summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased.</param>
    /// <param name="passes">The ordered sequence of passes (1 to <see cref="EffectPass.MaxPasses"/>).</param>
    /// <param name="parameters">The packed <see cref="Vector4"/> parameters referenced by shader passes.</param>
    /// <param name="opacity">The opacity of the final composited output, from 0 to 1.</param>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters = default, float opacity = 1)
    {
        if (passes.IsEmpty || passes.Length > EffectPass.MaxPasses)
            throw new ArgumentException("Effect chains require between 1 and EffectPass.MaxPasses passes.", nameof(passes));
        EffectPass.ValidateChain(passes, parameters);
        _target.PushLayer(new PaintLayer(hasBounds: true, bounds, cornerRadii, opacity, passes, parameters));
    }

    /// <summary>
    /// Ends the innermost open layer, started by <see cref="PushLayer(float)"/> or
    /// <see cref="PushLayer(Rect, CornerRadii, float)"/>, and composites it.
    /// </summary>
    /// <exception cref="InvalidOperationException">No layer is open.</exception>
    public void PopLayer()
    {
        if (_target.LayerDepth == 0)
            throw new InvalidOperationException("No layer is open.");
        _target.PopLayer();
    }

    /// <summary>Moves the origin by an amount in logical pixels.</summary>
    internal void Translate(float dx, float dy) => _target.Translate(dx, dy);

    /// <summary>
    /// Applies a paint-time transform to what follows, for styling: a translation, then a uniform scale about a
    /// pivot, both in the current node's logical coordinates. Undo with <see cref="PopTransform"/>. Opacity is not
    /// part of it: it is a layer (<see cref="PushLayer(float)"/>).
    /// </summary>
    /// <remarks>
    /// Rotation needs a transform in the primitives themselves and is not supported here.
    /// </remarks>
    public TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY, bool subpixel = false)
    {
        return _target.PushTransform(TransformPair.Settled(translateX, translateY, scale, new Point(pivotX, pivotY), subpixel));
    }

    /// <summary>
    /// Applies a transform that is painted at one value and shown at another, for a translation or scale that animates:
    /// what follows is painted (laid out, snapped, rasterised) with <paramref name="translateX"/>,
    /// <paramref name="translateY"/> and <paramref name="scale"/>, as <see cref="PushTransform(float, float, float, float, float, bool)"/>
    /// does, and drawn by the renderer moved and scaled to the shown values. The scene records it as a transform of the next
    /// node's range, so that what that range painted replays under any shown value without being painted again. The pivot
    /// is in the current node's logical coordinates. Undo with <see cref="PopTransform"/>, after the node's range ends.
    /// </summary>
    /// <remarks>
    /// A shown scale of zero shows nothing; the caller should not paint then. The painted scale must not be zero.
    /// </remarks>
    public TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY,
        float shownTranslateX, float shownTranslateY, float shownScale)
    {
        return _target.PushTransform(TransformPair.Shifting(translateX, translateY, scale, new Point(pivotX, pivotY), shownTranslateX, shownTranslateY, shownScale));
    }

    /// <summary>
    /// Applies an affine transform to what follows: a point <c>p</c> of the current node's logical coordinates is drawn
    /// where <paramref name="transform"/> maps it. Undo with <see cref="PopTransform"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A translation with a positive uniform scale is applied as <see cref="PushTransform(float, float, float, float, float, bool)"/>
    /// applies it: painted at its value, snapped. Any other map (a rotation, a skew, a mirror, an uneven scale) is a
    /// transform of the scene's, which the renderer draws through: what follows is painted upright at the scale it is shown
    /// at (twice that under a map that turns rectangles off the axes, so that glyph masks are sampled two to one when they
    /// are drawn turned) and drawn transformed, anti-aliased in the target's pixels. Text under such a map is not
    /// resampled: its mono glyphs are filled from their outlines (colour glyphs stay sprites).
    /// </para>
    /// <para>A map that cannot be undone (a zero scale) shows nothing; the caller should not paint then.</para>
    /// </remarks>
    public TransformState PushTransform(in AffineTransform transform) => PushTransform(transform, transform);

    /// <summary>
    /// Applies an affine transform that is painted at one value and shown at another, for a transform that animates: what
    /// follows is painted as <see cref="PushTransform(in AffineTransform)"/> paints it under <paramref name="painted"/>
    /// and drawn by the renderer through <paramref name="shown"/>, so that what a node's range painted replays under any
    /// shown value without being painted again. Undo with <see cref="PopTransform"/>, after the node's range ends.
    /// </summary>
    /// <remarks>Both maps are of the current node's logical coordinates.</remarks>
    public TransformState PushTransform(in AffineTransform painted, in AffineTransform shown) =>
        _target.PushTransform(TransformPair.Of(painted, shown));

    /// <summary>
    /// The scale what is drawn through a map is painted at, upright: the map's largest scale, twice that when the map turns
    /// or skews what it draws (its pixels are then resampled, and twice as many keep it sharp).
    /// </summary>
    internal static float PaintedScaleOf(in AffineTransform painted) => painted.MaxScale * (painted.IsRectilinear ? 1 : 2);

    /// <summary>Restores the transform saved by <see cref="PushTransform(float, float, float, float, float, bool)"/>.</summary>
    public void PopTransform(in TransformState saved)
    {
        _target.PopTransform(in saved);
    }

    /// <summary>Enables or disables subpixel quad emission without integer snapping, returning the previous flag.</summary>
    public bool PushSubpixel(bool subpixel)
    {
        return _target.PushSubpixel(subpixel);
    }

    /// <summary>Restores the subpixel emission flag returned by <see cref="PushSubpixel"/>.</summary>
    public void PopSubpixel(bool previous)
    {
        _target.PopSubpixel(previous);
    }

    /// <summary>
    /// Translates vertically so that <paramref name="logicalHeight"/>'s logical centre aligns with the snapped
    /// vertical centre of a rectangle of that height snapped to device pixels at the current origin, and optionally enables
    /// subpixel quad emission. Undo with <see cref="PopTransform"/>.
    /// </summary>
    public TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel)
    {
        return _target.PushAlignedVerticalCenter(logicalHeight, subpixel);
    }

    /// <summary>The state <see cref="PushTransform(float, float, float, float, float, bool)"/> replaces, which <see cref="PopTransform"/> puts back.</summary>
    public readonly struct TransformState
    {
        internal readonly float X;
        internal readonly float Y;
        internal readonly float K;
        internal readonly float Ix;
        internal readonly float Fx;
        internal readonly float Iy;
        internal readonly float Fy;
        internal readonly bool Subpixel;
        internal readonly ClipState Clip;
        internal readonly DrawTransform Transform;
        internal readonly bool Pushed;

        internal TransformState(float x, float y, float k, float ix, float fx, float iy, float fy, bool subpixel)
        {
            X = x;
            Y = y;
            K = k;
            Ix = ix;
            Fx = fx;
            Iy = iy;
            Fy = fy;
            Subpixel = subpixel;
        }

        internal TransformState(float x, float y, float k, float ix, float fx, float iy, float fy, bool subpixel, ClipState clip, DrawTransform transform, bool pushed)
            : this(x, y, k, ix, fx, iy, fy, subpixel)
        {
            Clip = clip;
            Transform = transform;
            Pushed = pushed;
        }

        /// <summary>This state, putting back as well what a scene transform pushed since replaced.</summary>
        internal TransformState With(ClipState clip, DrawTransform transform) =>
            new(X, Y, K, Ix, Fx, Iy, Fy, Subpixel, clip, transform, pushed: true);
    }

    /// <summary>
    /// Confines what follows to a rectangle, intersected with the current clip.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> if the intersection is empty, in which case nothing was pushed and the
    /// caller should skip what it would have clipped.
    /// </returns>
    public bool PushClip(Rect bounds, CornerRadii cornerRadii)
    {
        return _target.PushClip(bounds, cornerRadii);
    }

    /// <summary>
    /// Confines what follows to an arbitrary <see cref="VectorPath"/>, intersected with the current clip.
    /// </summary>
    /// <param name="path">The clip path.</param>
    /// <param name="origin">Where the path's point <c>(0, 0)</c> goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <returns>
    /// <see langword="false"/> if the path is empty or misses the current clip, in which case nothing was pushed and
    /// the caller should skip what it would have clipped.
    /// </returns>
    public bool PushClip(VectorPath path, Point origin = default, float scale = 1) =>
        PushClip(path, origin, scale, snap: false);

    /// <summary>
    /// Confines what follows to an arbitrary <see cref="VectorPath"/>, optionally snapping its origin to a whole device pixel.
    /// </summary>
    public bool PushClip(VectorPath path, Point origin, float scale, bool snap)
    {
        ArgumentNullException.ThrowIfNull(path);
        return PushClipPath(path, origin, scale, float.NaN, snap);
    }

    /// <summary>
    /// Confines what follows to what a <see cref="PathBuilder"/> holds now, intersected with the current clip, without
    /// creating a <see cref="VectorPath"/>: for a clip path rebuilt every frame.
    /// </summary>
    /// <param name="path">The builder.</param>
    /// <param name="origin">Where the path's point <c>(0, 0)</c> goes, relative to the painting node.</param>
    /// <param name="scale">Logical pixels per path unit.</param>
    /// <returns>
    /// <see langword="false"/> if the path is empty or misses the current clip, in which case nothing was pushed and
    /// the caller should skip what it would have clipped.
    /// </returns>
    public bool PushClip(PathBuilder path, Point origin = default, float scale = 1) =>
        PushClip(path, origin, scale, snap: false);

    /// <summary>
    /// Confines what follows to what a <see cref="PathBuilder"/> holds now, optionally snapping its origin to a whole device pixel.
    /// </summary>
    public bool PushClip(PathBuilder path, Point origin, float scale, bool snap)
    {
        ArgumentNullException.ThrowIfNull(path);
        return PushClip(new PaintPath(path, origin, scale, snap: snap));
    }

    /// <summary>
    /// Confines what follows to a resolved <see cref="IShape"/> for <paramref name="size"/>, intersected with the current clip.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> if the shape is empty or misses the current clip, in which case nothing was pushed and
    /// the caller should skip what it would have clipped.
    /// </returns>
    public bool PushClip(IShape shape, Size size, bool rightToLeft = false)
    {
        ArgumentNullException.ThrowIfNull(shape);
        PathBuilder builder = (_shapePath ??= new PathBuilder()).Clear();
        ShapeOutline outline = shape.Outline(size, rightToLeft, builder);
        return PushClipOutline(in outline, builder);
    }

    internal bool PushClipOutline(in ShapeOutline outline, PathBuilder? builder, bool snap = false)
    {
        switch (outline.Kind)
        {
            case ShapeOutlineKind.RoundedRect:
                return PushClip(outline.Bounds, outline.CornerRadii);
            case ShapeOutlineKind.VectorPath:
                return outline.Path is { } path && PushClipPath(path, outline.Origin, outline.Scale, outline.MirrorAxis, snap);
            case ShapeOutlineKind.PathBuilder:
                return builder is not null && PushClip(new PaintPath(builder, outline.Origin, outline.Scale, snap: snap));
            default:
                return MarkClipVanished();
        }
    }

    private bool PushClipPath(VectorPath path, Point origin, float scale, float mirrorAxis, bool snap)
    {
        // A path of several layers or colours clips to the union of those that show.
        VectorPath? layers = path.HasLayers || path.IsColor ? path : null;
        if (layers is not null && PaintPath.CountLayers(layers) == 0)
            return MarkClipVanished();
        return PushClip(new PaintPath(layers is null ? path : null, path.Commands, path.Coordinates, path.FillRule, origin, scale, mirrorAxis, layers, snap));
    }

    private bool PushClip(in PaintPath path) => CanDraw(in path) ? _target.PushClip(in path) : MarkClipVanished();

    private bool MarkClipVanished()
    {
        _target.NoteClipVanished();
        return false;
    }

    /// <summary>Ends what the last <see cref="PushClip(Rect, CornerRadii)"/> or path clip overload that returned <see langword="true"/> confined.</summary>
    public void PopClip()
    {
        if (_target.ClipDepth == 0)
            throw new InvalidOperationException("No clip is open.");
        _target.PopClip();
    }

    /// <summary>Places a platform native text field in the current node's paint order when painting into a sink.</summary>
    internal void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(field);
        _target.PlaceTextField(field, bounds);
    }

    // ---- Nodes: what Node.PaintTree brackets each node with; see PaintTarget ----

    /// <inheritdoc cref="PaintTarget.EnterNode"/>
    internal NodeEntry EnterNode(Node node, Point position) => _target.EnterNode(node, position);

    /// <inheritdoc cref="PaintTarget.TransformNode"/>
    internal void TransformNode(ref NodeEntry entry, in TransformPair transform) => _target.TransformNode(ref entry, in transform);

    /// <inheritdoc cref="PaintTarget.RetainNode"/>
    internal bool RetainNode(Node node) => _target.RetainNode(node);

    /// <inheritdoc cref="PaintTarget.BeginNode"/>
    internal void BeginNode(Node node, bool anew) => _target.BeginNode(node, anew);

    /// <inheritdoc cref="PaintTarget.EndNode"/>
    internal void EndNode() => _target.EndNode();

    /// <inheritdoc cref="PaintTarget.LeaveNode"/>
    internal void LeaveNode(in NodeEntry entry) => _target.LeaveNode(in entry);

    // ---- Borders ----

    /// <summary>
    /// Draws the border <see cref="FillQuad"/> draws inside a rectangle, cut into the dashes of <paramref name="style"/>: one
    /// path that holds a contour for each dash, snapped to device pixels as the quad is where the target snaps.
    /// </summary>
    internal void DrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style)
    {
        if (style.IsSolid)
        {
            FillQuad(bounds, default, color, widths, cornerRadii);
            return;
        }

        if (color.A <= 0 || _target.TryDrawBorder(bounds, color, widths, cornerRadii, style))
            return;
        PathBuilder path = (_borderPath ??= new PathBuilder()).Clear();
        if ((_borderDasher ??= new BorderDasher()).Append(path, new Size(bounds.Width, bounds.Height), widths,
            cornerRadii.Clamp(bounds.Width, bounds.Height), style, 1, Scale))
        {
            Fill(new PaintPath(path, new Point(bounds.X, bounds.Y), 1), color);
        }
        else
        {
            FillQuad(bounds, default, color, widths, cornerRadii);
        }
    }

    // ---- Glyphs that each have a transform of their own: text laid along a road, a ring or a river ----

    /// <summary>
    /// Draws glyphs that each have a transform of their own, such as the letters of a street name laid along a bend:
    /// <c>transforms[i]</c> carries glyph <c>i</c> from its own space to the painting node's.
    /// </summary>
    /// <param name="glyphs">The glyphs. Only their font, glyph, and vertical offset (<see cref="ShapedGlyph.Y"/>) are used.</param>
    /// <param name="transforms">
    /// One transform per glyph, at least as many as <paramref name="glyphs"/>. A glyph's own space has its origin on the baseline
    /// at the pen position and its y axis down, in the font size's logical pixels, so <c>transforms[i]</c> maps that origin to where
    /// the glyph's pen goes, relative to the painting node. The glyph's horizontal position (<see cref="ShapedGlyph.X"/>) is
    /// ignored, because the transform places the glyph; its vertical offset (a superscript's) is kept, applied in the glyph's own
    /// space before the transform, so the glyph keeps standing off the baseline in the direction the transform turns it to.
    /// A glyph whose transform is not finite is left out.
    /// </param>
    /// <param name="fontSize">The font size the glyphs were shaped at, in logical pixels.</param>
    /// <param name="color">The colour.</param>
    /// <exception cref="ArgumentException"><paramref name="transforms"/> holds fewer transforms than there are glyphs.</exception>
    /// <remarks>
    /// <para>
    /// A glyph whose transform, with the one the painting node is under, is a uniform scale and a translation is drawn from the
    /// atlas, rasterised at the scale it ends up at, as <see cref="DrawGlyphs(ReadOnlySpan{ShapedGlyph}, Point, float, Color)"/>
    /// draws it. Any other (a turn, a skew, a mirror) is filled from its outline: the outline's triangles are made once for the
    /// font, glyph, size and scale and kept (as for text under a turn), and each frame only their points are moved by the glyph's
    /// transform, which keeps every triangle valid, so hundreds of turned glyphs cost no tessellation and no allocation once warm.
    /// The triangles' size is that of the transform's scale, to a sixteenth, so a glyph enlarged by a transform stays smooth.
    /// </para>
    /// <para>
    /// A glyph with no outline (a colour glyph such as an emoji, or a glyph of a text system that cannot outline) that is turned is
    /// drawn from the atlas under the glyph's own pushed transform, one glyph at a time, which is slower and, for a mono glyph of
    /// such a system, resamples the mask. A paint sink (<see cref="IPaintSink"/>) receives one glyph run per glyph, between
    /// a push and a pop of that glyph's transform, so a recording shows the transforms as it shows any others.
    /// </para>
    /// </remarks>
    public void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, ReadOnlySpan<AffineTransform> transforms, float fontSize, Color color)
    {
        if (transforms.Length < glyphs.Length)
            throw new ArgumentException("There must be a transform for every glyph.", nameof(transforms));
        if (glyphs.IsEmpty || color.A <= 0 || _target.TryDrawGlyphs(glyphs, transforms, fontSize, color))
            return;
        for (int i = 0; i < glyphs.Length; i++)
        {
            if (transforms[i].IsFinite)
                _target.DrawGlyph(in glyphs[i], in transforms[i], fontSize, color);
        }
    }

    // ---- Text strokes across runs ----

    /// <summary>
    /// Whether a node that draws several runs strokes them itself, run after run into one path
    /// (<see cref="AddGlyphOutlines"/>, <see cref="StrokeGlyphOutlines"/>), so that the strokes of neighbouring runs
    /// are one shape and all lie under, or over, the fill of every run: not into a sink, which takes each run with its stroke.
    /// </summary>
    internal bool StrokesGlyphsAcrossRuns => _target.StrokesGlyphsAcrossRuns;

    /// <summary>Adds the outlines of a run's glyphs to the path <see cref="StrokeGlyphOutlines"/> strokes.</summary>
    internal void AddGlyphOutlines(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize) =>
        _target.AddGlyphOutlines(glyphs, baselineOrigin, fontSize);

    /// <summary>Strokes the outlines added since the last call as one path, and empties it.</summary>
    internal void StrokeGlyphOutlines(in TextStroke stroke, float opacity) => _target.StrokeGlyphOutlines(in stroke, opacity);

    // ---- Recordings ----

    /// <summary>
    /// Draws a recording where <paramref name="transform"/> maps it: a point <c>p</c> of the recording's coordinates is
    /// drawn where the transform maps it from the current node's logical coordinates, as if the delegate had been run
    /// under <see cref="PushTransform(in AffineTransform)"/>. Scene contexts copy what the recording kept instead of running
    /// it (see <see cref="PaintRecording"/>).
    /// </summary>
    /// <param name="recording">The recording.</param>
    /// <param name="transform">The map from the recording's coordinates to the current node's.</param>
    /// <param name="opacity">From 0 to 1; below 1 the recording is drawn through a layer of that opacity.</param>
    public void DrawRecording(PaintRecording recording, in AffineTransform transform, float opacity = 1)
    {
        ArgumentNullException.ThrowIfNull(recording);
        if (!transform.IsInvertible || !(opacity > 0))
            return;
        opacity = MathF.Min(opacity, 1);
        bool layer = opacity < 1;
        if (layer)
            PushLayer(opacity);
        if (!_target.TryDrawRecording(this, recording, in transform))
        {
            TransformState saved = PushTransform(in transform);
            recording.Paint(this);
            PopTransform(in saved);
        }

        if (layer)
            PopLayer();
    }
}

/// <summary>A box shadow, as in CSS <c>box-shadow</c>. Lengths are in logical pixels.</summary>
public readonly struct BoxShadow : IEquatable<BoxShadow>
{
    /// <summary>Describes a shadow.</summary>
    /// <param name="OffsetX">How far the shadow is moved right.</param>
    /// <param name="OffsetY">How far the shadow is moved down.</param>
    /// <param name="Blur">The blur radius, as in CSS: the Gaussian's standard deviation is half of it.</param>
    /// <param name="Spread">How much the shape grows (shrinks, for an inset shadow) before it is blurred.</param>
    /// <param name="Color">The colour.</param>
    /// <param name="Inset">Whether the shadow is drawn inside the box instead of outside it.</param>
    public BoxShadow(float OffsetX, float OffsetY, float Blur, float Spread, Color Color, bool Inset = false)
    {
        this.OffsetX = OffsetX;
        this.OffsetY = OffsetY;
        this.Blur = Blur;
        this.Spread = Spread;
        this.Color = Color;
        this.Inset = Inset;
    }

    /// <summary>How far the shadow is moved right.</summary>
    public float OffsetX { get; init; }

    /// <summary>How far the shadow is moved down.</summary>
    public float OffsetY { get; init; }

    /// <summary>The blur radius, as in CSS: the Gaussian's standard deviation is half of it.</summary>
    public float Blur { get; init; }

    /// <summary>How much the shape grows (shrinks, for an inset shadow) before it is blurred.</summary>
    public float Spread { get; init; }

    /// <summary>The colour.</summary>
    public Color Color { get; init; }

    /// <summary>Whether the shadow is drawn inside the box instead of outside it.</summary>
    public bool Inset { get; init; }

    /// <inheritdoc/>
    public bool Equals(BoxShadow other) =>
        OffsetX.Equals(other.OffsetX) && OffsetY.Equals(other.OffsetY) && Blur.Equals(other.Blur) &&
        Spread.Equals(other.Spread) && Color == other.Color && Inset == other.Inset;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BoxShadow other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(OffsetX, OffsetY, Blur, Spread, Color, Inset);

    /// <summary>Whether two shadows are equal.</summary>
    public static bool operator ==(BoxShadow left, BoxShadow right) => left.Equals(right);

    /// <summary>Whether two shadows differ.</summary>
    public static bool operator !=(BoxShadow left, BoxShadow right) => !left.Equals(right);
}
