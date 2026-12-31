using System.Numerics;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// What a <see cref="CanvasNode"/>'s callback draws with: shapes, paths, strokes, text and images in the node's content
/// box, and the theme in effect at the node to resolve tokens with. Valid only during the callback.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates are logical pixels from the top-left corner of the content box (inside the node's padding), physical in
/// either layout direction (see <see cref="FromStart(float)"/>). Shapes are anti-aliased; rectangles snap to device
/// pixels as every node's do; paths and strokes are turned into triangles at the device scale and filled by the GPU
/// with four samples per pixel, as icons are (see <see cref="PaintContext"/>).
/// </para>
/// <para>
/// Colours are resolved by the caller: <see cref="Resolve(ColorToken)"/> reads a token from the theme in effect here, so
/// <c>c.StrokePolyline(points, c.Resolve(FluentColors.AccentFillColorDefault), 2)</c> follows light, dark, high contrast
/// and the accent colour. See <see cref="CanvasNode"/> for when the callback runs.
/// </para>
/// </remarks>
public sealed class CanvasContext
{
    private readonly CanvasNode _node;
    private readonly List<PathBuilder> _paths = [];
    private readonly Dictionary<TextKey, CanvasText> _texts = [];
    private readonly List<TextKey> _stale = [];
    private PaintContext? _context;
    private WindowHost? _host;
    private int _pathsUsed;
    private uint _clips; // One bit per open clip, innermost lowest: whether PushClip pushed one (it does not when the clip is empty).
    private int _clipDepth;
    private int _emptyClips;
    private int _layers;
    private float _x;
    private float _y;
    private uint _paint;
    private bool _textResolved;
    private TextInheritance _text;
    private FontId _font;

    internal CanvasContext(CanvasNode node)
    {
        _node = node;
    }

    /// <summary>The size of the content box drawn in, in logical pixels.</summary>
    public Size Size { get; private set; }

    /// <summary>Device pixels per logical pixel where the canvas is drawn now (the window's scale, times any paint-time scale).</summary>
    public float Scale => Context.Scale;

    /// <summary>Whether the node lays out right to left; see <see cref="FromStart(float)"/>.</summary>
    public bool IsRightToLeft => _node.IsRightToLeft;

    /// <summary>Whether the node or an ancestor is disabled, for a drawing that dims itself as controls do.</summary>
    public bool IsDisabled => Environment.DisabledDepth > 0;

    /// <summary>
    /// Whether translucent surfaces in the window fall back to solid fills: follows
    /// <see cref="Theming.AppTheme.ReducesTransparency"/> and the system's setting.
    /// </summary>
    public bool ReducesTransparency => Context.ReducesTransparency;

    /// <summary>The theme in effect at the node: the window's theme with every <c>.Theme(...)</c> above the node applied.</summary>
    public Theme Theme => Environment.Theme;

    /// <summary>
    /// The foreground the node inherits (<c>.Foreground(...)</c>, a state style above it), else the theme's primary text
    /// colour: what text and icons here would be drawn in.
    /// </summary>
    public Color Foreground
    {
        get
        {
            PaintEnvironment environment = Environment;
            return environment.HasForeground ? environment.Foreground : environment.Theme.Get(ThemeColors.Foreground);
        }
    }

    private PaintContext Context => _context ?? throw new InvalidOperationException("A canvas context is valid only while its callback runs.");

    private PaintEnvironment Environment => (_host ?? throw new InvalidOperationException("A canvas context is valid only while its callback runs.")).PaintEnvironment;

    /// <summary>A colour token's value in the theme in effect at the node.</summary>
    public Color Resolve(ColorToken token) => Environment.Theme.Get(token);

    /// <summary>A metric token's value in the theme in effect at the node, in logical pixels.</summary>
    public float Resolve(MetricToken token) => Environment.Theme.Get(token);

    /// <summary>
    /// The physical x of a point <paramref name="distance"/> logical pixels from the content box's start edge: the left
    /// edge in left-to-right layout, the right edge in right-to-left layout. A drawing that places its x coordinates
    /// with it mirrors with the layout.
    /// </summary>
    public float FromStart(float distance) => IsRightToLeft ? Size.Width - distance : distance;

    // ---- Shapes ----

    /// <summary>Fills a rectangle with one colour.</summary>
    public void FillRect(Rect bounds, Color color)
    {
        if (_emptyClips == 0)
            Context.FillQuad(bounds, color, default, default, default);
    }

    /// <summary>Fills a rectangle with rounded corners.</summary>
    public void FillRoundedRect(Rect bounds, CornerRadii cornerRadii, Color color)
    {
        if (_emptyClips == 0)
            Context.FillQuad(bounds, color, default, default, cornerRadii);
    }

    /// <summary>
    /// Fills a rectangle with a brush: a colour or a gradient, in the canvas's logical pixels like the rectangle. A stroked
    /// brush (<see cref="PaintBrush.Stroked"/>) strokes the rectangle's outline instead, as a gradient border.
    /// </summary>
    public void FillRect(Rect bounds, in PaintBrush brush)
    {
        if (_emptyClips == 0)
            Context.FillRect(bounds, in brush);
    }

    /// <summary>Fills a rectangle with rounded corners with a brush; see <see cref="FillRect(Rect, in PaintBrush)"/>.</summary>
    public void FillRoundedRect(Rect bounds, CornerRadii cornerRadii, in PaintBrush brush)
    {
        if (_emptyClips == 0)
            Context.FillRect(bounds, cornerRadii, in brush);
    }

    /// <summary>
    /// Fills a rectangle, rounded or not, and draws a border of one width inside it, as a node's background and border
    /// are drawn. Either colour may be transparent.
    /// </summary>
    public void DrawRect(Rect bounds, Color fill, Color border, float borderWidth, CornerRadii cornerRadii = default)
    {
        if (_emptyClips == 0)
            Context.FillQuad(bounds, fill, border, new Edges(borderWidth, borderWidth, borderWidth, borderWidth), cornerRadii);
    }

    /// <summary>
    /// Draws a straight line of a width centred on the segment. A horizontal or vertical line with butt ends is a
    /// rectangle snapped to device pixels (a crisp grid line); any other is a stroke.
    /// </summary>
    public void DrawLine(Point from, Point to, Color color, float width = 1, StrokeCap cap = StrokeCap.Butt)
    {
        if (_emptyClips > 0 || !(width > 0) || color.A <= 0)
            return;
        if (cap == StrokeCap.Butt && (from.X == to.X || from.Y == to.Y))
        {
            float half = width / 2;
            Rect bounds = from.Y == to.Y
                ? new Rect(MathF.Min(from.X, to.X), from.Y - half, MathF.Abs(to.X - from.X), width)
                : new Rect(from.X - half, MathF.Min(from.Y, to.Y), width, MathF.Abs(to.Y - from.Y));
            Context.FillQuad(bounds, color, default, default, default);
            return;
        }

        PathBuilder path = NewPath().MoveTo(from.X, from.Y).LineTo(to.X, to.Y);
        Context.StrokePath(path, default, 1, color, width, StrokeJoin.Miter, cap);
    }

    /// <summary>Strokes the open line through a sequence of points, as a line chart draws its series.</summary>
    public void StrokePolyline(ReadOnlySpan<Point> points, Color color, float width = 1, StrokeJoin join = StrokeJoin.Round, StrokeCap cap = StrokeCap.Round)
    {
        if (_emptyClips > 0 || points.Length < 2 || !(width > 0) || color.A <= 0)
            return;
        PathBuilder path = NewPath().MoveTo(points[0].X, points[0].Y);
        for (int i = 1; i < points.Length; i++)
            path.LineTo(points[i].X, points[i].Y);
        Context.StrokePath(path, default, 1, color, width, join, cap);
    }

    /// <summary>Fills a circle.</summary>
    public void FillCircle(Point center, float radius, Color color)
    {
        if (_emptyClips > 0 || !(radius > 0) || color.A <= 0)
            return;
        Context.FillPath(NewPath().AddCircle(center, radius), default, 1, color);
    }

    // ---- Paths ----

    /// <summary>
    /// An empty path builder of this canvas, for one shape drawn in this run of the callback: build it, then fill or
    /// stroke it here. The canvas keeps its builders between runs (a replayed frame draws from their rasterised shapes),
    /// so the callback allocates nothing once they exist; never keep one for later.
    /// </summary>
    public PathBuilder NewPath()
    {
        _ = Context;
        PathBuilder path;
        if (_pathsUsed < _paths.Count)
        {
            path = _paths[_pathsUsed].Clear();
        }
        else
        {
            path = new PathBuilder();
            _paths.Add(path);
        }

        _pathsUsed++;
        return path;
    }

    /// <summary>Fills a path whose point (0, 0) is at <paramref name="origin"/>, scaled by <paramref name="scale"/> logical pixels per unit.</summary>
    /// <remarks>A <see cref="VectorPath"/> is rasterised once per size and kept in the window's atlas, so a fixed shape is cheapest as one.</remarks>
    public void FillPath(VectorPath path, Color color, Point origin = default, float scale = 1)
    {
        if (_emptyClips == 0)
            Context.FillPath(path, origin, scale, color);
    }

    /// <summary>
    /// Strokes a path whose point (0, 0) is at <paramref name="origin"/>; the width and the <paramref name="dash"/> lengths are
    /// in the path's units, or with <paramref name="nonScaling"/> in logical pixels whatever scales the path (SVG's
    /// <c>non-scaling-stroke</c>; see <see cref="PaintContext.StrokePath(VectorPath, Point, float, Color, float, StrokeJoin, StrokeCap, float, DashPattern, bool)"/>).
    /// </summary>
    public void StrokePath(VectorPath path, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt,
        Point origin = default, float scale = 1, DashPattern? dash = null, bool nonScaling = false)
    {
        if (_emptyClips == 0)
            Context.StrokePath(path, origin, scale, color, width, join, cap, 4, dash, nonScaling);
    }

    /// <summary>Fills a shape built in a builder from <see cref="NewPath"/>, in logical pixels.</summary>
    public void FillPath(PathBuilder path, Color color)
    {
        CheckOwn(path);
        if (_emptyClips == 0)
            Context.FillPath(path, default, 1, color);
    }

    /// <summary>
    /// Strokes a shape built in a builder from <see cref="NewPath"/>, in logical pixels; <paramref name="dash"/> cuts the stroke
    /// into dashes, and <paramref name="nonScaling"/> keeps the width and the dashes in the window's logical pixels under a
    /// transform that scales the canvas.
    /// </summary>
    public void StrokePath(PathBuilder path, Color color, float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, DashPattern? dash = null,
        bool nonScaling = false)
    {
        CheckOwn(path);
        if (_emptyClips == 0)
            Context.StrokePath(path, default, 1, color, width, join, cap, 4, dash, nonScaling);
    }

    private void CheckOwn(PathBuilder path)
    {
        ArgumentNullException.ThrowIfNull(path);

        // A builder's rasterised shape lives in atlas space that its next paint redraws, so a builder from elsewhere
        // (shared with another node, or drawn twice in one run) would change what earlier recorded frames show.
        for (int i = 0; i < _pathsUsed; i++)
        {
            if (ReferenceEquals(_paths[i], path))
                return;
        }

        throw new ArgumentException("Draw a canvas's shapes with builders from its NewPath(), one per shape.", nameof(path));
    }

    // ---- Text ----

    /// <summary>
    /// Draws one line of text with its top-left corner at <paramref name="origin"/>, in the font the node inherits
    /// (its family; the size and weight given here when they are set). The text is shaped with the window's text
    /// system, in the node's direction, and kept while the callback keeps drawing it.
    /// </summary>
    /// <param name="text">The text; line breaks are not honoured.</param>
    /// <param name="origin">Where the top-left corner of the line's box goes.</param>
    /// <param name="color">The colour.</param>
    /// <param name="fontSize">The size in logical pixels; zero for the inherited one (the theme's body size by default).</param>
    /// <param name="weight">The weight, from 100 to 900; zero for the inherited one.</param>
    /// <returns>The size of the line's box, as <see cref="MeasureText"/> returns it.</returns>
    public Size DrawText(string text, Point origin, Color color, float fontSize = 0, int weight = 0)
    {
        CanvasText shaped = Shape(text, fontSize, weight);
        TextLayout layout = shaped.Layout;
        if (_emptyClips == 0 && color.A > 0 && text.Length > 0)
            TextPainter.Paint(Context, layout, origin, color, default, -1, -1, default, -1, -1, -1, 0);
        return new Size(layout.Width, layout.Height);
    }

    /// <summary>
    /// Draws one line of text as <see cref="DrawText"/> does, with its baseline at <paramref name="origin"/>'s y instead
    /// of its box's top there: for texts of different sizes on one line, and labels on an axis or a ruled line.
    /// </summary>
    /// <param name="text">The text; line breaks are not honoured.</param>
    /// <param name="origin">The left end of the line's baseline.</param>
    /// <param name="color">The colour.</param>
    /// <param name="fontSize">The size in logical pixels; zero for the inherited one.</param>
    /// <param name="weight">The weight, from 100 to 900; zero for the inherited one.</param>
    /// <returns>The size of the line's box, as <see cref="MeasureText"/> returns it; <see cref="MeasureTextLine"/> says how
    /// much of it is above the baseline.</returns>
    public Size DrawTextOnBaseline(string text, Point origin, Color color, float fontSize = 0, int weight = 0) =>
        DrawText(text, new Point(origin.X, origin.Y - MeasureTextLine(text, fontSize, weight).Baseline), color, fontSize, weight);

    /// <summary>
    /// Where the baseline of a line of text and the middle of its letters are, down from the top of the box
    /// <see cref="MeasureText"/> measures: to centre something beside the letters, or the letters in something.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="fontSize">The size in logical pixels; zero for the inherited one.</param>
    /// <param name="weight">The weight; zero for the inherited one.</param>
    public TextLine MeasureTextLine(string text, float fontSize = 0, int weight = 0)
    {
        CanvasText shaped = Shape(text, fontSize, weight);
        float baseline = shaped.Layout.Paragraph(0).LineAt(0).Baseline;
        return new TextLine(baseline, baseline - ParagraphLayout.MiddleAboveBaseline(_host!.TextSystem, shaped.Font, shaped.Size));
    }

    /// <summary>The size of the box a line of text would take, for aligning it at its end or centre before drawing it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="fontSize">The size in logical pixels; zero for the inherited one.</param>
    /// <param name="weight">The weight; zero for the inherited one.</param>
    public Size MeasureText(string text, float fontSize = 0, int weight = 0)
    {
        TextLayout layout = Shape(text, fontSize, weight).Layout;
        return new Size(layout.Width, layout.Height);
    }

    private CanvasText Shape(string text, float fontSize, int weight)
    {
        ArgumentNullException.ThrowIfNull(text);
        WindowHost host = _host ?? throw new InvalidOperationException("A canvas context is valid only while its callback runs.");
        ITextSystem textSystem = host.TextSystem;
        if (!_textResolved)
        {
            // What the node inherits, as text inside it would; resolved once per run.
            Theme theme = Environment.Theme;
            var inherited = default(TextInheritance);
            inherited.Collect(_node, theme);
            _text = inherited;
            _font = FontFallback.Resolve(textSystem, inherited.Family, inherited.Weight, inherited.Italic, inherited.Variations, inherited.OpticalSizing);
            _textResolved = true;
        }

        float size = fontSize > 0 ? fontSize : _text.Size > 0 ? _text.Size : TextNode.DefaultFontSize;
        FontId font = weight > 0 && weight != _text.Weight
            ? FontFallback.Resolve(textSystem, _text.Family, weight, _text.Italic, _text.Variations, _text.OpticalSizing)
            : _font;
        var key = new TextKey(text, size, font);
        if (!_texts.TryGetValue(key, out CanvasText? shaped))
        {
            shaped = new CanvasText(text, font, size);
            _texts.Add(key, shaped);
        }

        shaped.Paint = _paint;
        var parameters = new TextLayoutParams
        {
            Direction = TextDirection.Auto,
            RightToLeft = _node.IsRightToLeft,
            DefaultFont = font,
            DefaultSize = size,
            DefaultFeatures = _text.Features,
            DefaultLetterSpacing = _text.LetterSpacing * size,
            SpacingTrim = _text.SpacingTrim,
            Lines = new LineOptions { MaxWidth = float.PositiveInfinity, LineHeight = float.NaN, TabWidth = float.NaN },
        };
        TextLayout layout = shaped.Layout;
        layout.Layout(textSystem, parameters);
        layout.AlignWidth = layout.Width;
        return shaped;
    }

    // ---- Images, clips and layers ----

    /// <summary>Draws a bitmap scaled into a rectangle, optionally rounded and translucent.</summary>
    public void DrawImage(Bitmap bitmap, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1)
    {
        if (_emptyClips == 0)
            Context.DrawImage(bitmap, bounds, cornerRadii, opacity);
    }

    /// <summary>Draws a recording where <paramref name="transform"/> maps it (see <see cref="PaintContext.DrawRecording"/>).</summary>
    public void DrawRecording(PaintRecording recording, in AffineTransform transform, float opacity = 1)
    {
        if (_emptyClips == 0)
            Context.DrawRecording(recording, in transform, opacity);
    }

    /// <summary>Draws an external GPU texture scaled into a rectangle, optionally rounded, translucent and turned.</summary>
    /// <param name="texture">The external GPU texture owned by this window.</param>
    /// <param name="bounds">Where to draw it in the node's local coordinates.</param>
    /// <param name="cornerRadii">Optional rounded corners for <paramref name="bounds"/>.</param>
    /// <param name="opacity">Opacity multiplier from 0 to 1.</param>
    /// <param name="nearest">Whether to sample the nearest texel instead of linear filtering.</param>
    /// <param name="orientation">How the texture is turned or mirrored to fill <paramref name="bounds"/>.</param>
    public void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1, bool nearest = false,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        if (_emptyClips == 0)
            Context.DrawExternalTexture(texture, bounds, cornerRadii, opacity, nearest, orientation);
    }

    /// <summary>Draws the last frame written to a video texture, scaled into a rectangle, optionally rounded, translucent and turned.</summary>
    /// <param name="texture">The video texture of this window.</param>
    /// <param name="bounds">Where to draw it in the node's local coordinates.</param>
    /// <param name="cornerRadii">Optional rounded corners for <paramref name="bounds"/>.</param>
    /// <param name="opacity">Opacity multiplier from 0 to 1.</param>
    /// <param name="orientation">How the frame is turned or mirrored to fill <paramref name="bounds"/>.</param>
    public void DrawVideoTexture(VideoTexture texture, Rect bounds, CornerRadii cornerRadii = default, float opacity = 1,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        if (_emptyClips == 0)
            Context.DrawVideoTexture(texture, bounds, cornerRadii, opacity, orientation);
    }

    /// <summary>Draws part of the last frame written to a video texture into a rectangle, tinted, optionally rounded and turned.</summary>
    /// <param name="texture">The video texture of this window.</param>
    /// <param name="source">The part of the frame to draw, in its pixels.</param>
    /// <param name="bounds">Where to draw it in the node's local coordinates.</param>
    /// <param name="cornerRadii">Optional rounded corners for <paramref name="bounds"/>.</param>
    /// <param name="tint">Tint and alpha multiplier.</param>
    /// <param name="orientation">
    /// How <paramref name="source"/> is turned or mirrored to fill <paramref name="bounds"/>.
    /// <see cref="ImageOrientations.Fit"/> gives the source and bounds that fill a box.
    /// </param>
    public void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        if (_emptyClips == 0)
            Context.DrawVideoTexture(texture, source, bounds, cornerRadii, tint, orientation);
    }

    /// <summary>Draws part of an external GPU texture scaled into a rectangle, tinted, optionally rounded and turned.</summary>
    /// <param name="texture">The external GPU texture owned by this window.</param>
    /// <param name="source">The sub-rectangle to sample from the texture, in texels.</param>
    /// <param name="bounds">Where to draw it in the node's local coordinates.</param>
    /// <param name="cornerRadii">Optional rounded corners for <paramref name="bounds"/>.</param>
    /// <param name="tint">Tint and alpha multiplier.</param>
    /// <param name="nearest">Whether to sample the nearest texel instead of filtering.</param>
    /// <param name="orientation">
    /// How <paramref name="source"/> is turned or mirrored to fill <paramref name="bounds"/>.
    /// <see cref="ImageOrientations.Fit"/> gives the source and bounds that fill a box.
    /// </param>
    public void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest = false,
        ImageOrientation orientation = ImageOrientation.Normal)
    {
        if (_emptyClips == 0)
            Context.DrawExternalTexture(texture, source, bounds, cornerRadii, tint, nearest, orientation);
    }

    /// <summary>
    /// Confines what is drawn until the matching <see cref="PopClip"/> to a rectangle, rounded or not, inside the current
    /// clip. Clips the callback leaves open are closed after it.
    /// </summary>
    /// <exception cref="InvalidOperationException">More than 32 clips would be open.</exception>
    public void PushClip(Rect bounds, CornerRadii cornerRadii = default)
    {
        if (TryEnterClip())
            PushClipResult(Context.PushClip(bounds, cornerRadii));
    }

    /// <summary>
    /// Confines what is drawn until the matching <see cref="PopClip"/> to a <see cref="VectorPath"/> whose point (0, 0)
    /// is at <paramref name="origin"/>, scaled by <paramref name="scale"/> logical pixels per unit.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">More than 32 clips would be open.</exception>
    public void PushClip(VectorPath path, Point origin = default, float scale = 1)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (TryEnterClip())
            PushClipResult(Context.PushClip(path, origin, scale));
    }

    /// <summary>
    /// Confines what is drawn until the matching <see cref="PopClip"/> to a shape built in a builder from <see cref="NewPath"/>,
    /// in logical pixels.
    /// </summary>
    /// <exception cref="InvalidOperationException">More than 32 clips would be open.</exception>
    public void PushClip(PathBuilder path)
    {
        CheckOwn(path);
        if (TryEnterClip())
            PushClipResult(Context.PushClip(path, default, 1));
    }

    /// <summary>
    /// Confines what is drawn until the matching <see cref="PopClip"/> to an <see cref="IShape"/> sized to the content box.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="shape"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">More than 32 clips would be open.</exception>
    public void PushClip(IShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (TryEnterClip())
            PushClipResult(Context.PushClip(shape, Size, IsRightToLeft));
    }

    /// <summary>
    /// Confines what is drawn until the matching <see cref="PopClip"/> to an <see cref="IShape"/> resolved within <paramref name="bounds"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="shape"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">More than 32 clips would be open.</exception>
    public void PushClip(IShape shape, Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (!TryEnterClip())
            return;
        Context.Translate(bounds.X, bounds.Y);
        bool pushed;
        try
        {
            pushed = Context.PushClip(shape, bounds.Size, IsRightToLeft);
        }
        finally
        {
            Context.Translate(-bounds.X, -bounds.Y);
        }

        PushClipResult(pushed);
    }

    private bool TryEnterClip()
    {
        if (_clipDepth == 32)
            throw new InvalidOperationException("A canvas keeps at most 32 clips open.");
        _clipDepth++;
        if (_emptyClips == 0)
            return true;
        _emptyClips++;
        _clips <<= 1;
        return false;
    }

    private void PushClipResult(bool pushed)
    {
        if (pushed)
        {
            _clips = (_clips << 1) | 1;
        }
        else
        {
            _emptyClips = 1;
            _clips <<= 1;
        }
    }

    /// <summary>Ends the innermost clip started by <see cref="PushClip(Rect, CornerRadii)"/> or its overloads.</summary>
    public void PopClip()
    {
        if (_clipDepth == 0)
            throw new InvalidOperationException("No clip is open.");
        _clipDepth--;
        if (_emptyClips > 0)
            _emptyClips--;
        else if ((_clips & 1) != 0)
            Context.PopClip();
        _clips >>= 1;
    }

    /// <summary>Returns whether the active renderer supports executing <paramref name="shader"/>.</summary>
    public bool Supports(EffectShader shader) => Context.Supports(shader);

    /// <summary>
    /// Starts a group drawn offscreen and composited at an opacity until the matching <see cref="PopLayer"/>, so that its
    /// overlapping shapes do not show through one another. Layers the callback leaves open are closed after it.
    /// </summary>
    public void PushLayer(float opacity)
    {
        Context.PushLayer(opacity);
        _layers++;
    }

    /// <summary>Starts a shaped layer confined to a rounded rectangle and composited at <paramref name="opacity"/>.</summary>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity = 1)
    {
        Context.PushLayer(bounds, cornerRadii, opacity);
        _layers++;
    }

    /// <summary>
    /// Starts a layer confined to a rectangle whose contents are combined with what is drawn behind it by
    /// <paramref name="mode"/>; <see cref="BlendMode.Normal"/> where the renderer cannot blend.
    /// </summary>
    public void PushLayer(Rect bounds, BlendMode mode, float opacity = 1)
    {
        Context.PushLayer(bounds, mode, opacity);
        _layers++;
    }

    /// <summary>
    /// Starts a layer confined to a rounded rectangle whose contents are combined with what is drawn behind it by
    /// <paramref name="mode"/>; <see cref="BlendMode.Normal"/> where the renderer cannot blend.
    /// </summary>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity = 1)
    {
        Context.PushLayer(bounds, cornerRadii, mode, opacity);
        _layers++;
    }

    /// <summary>
    /// Starts a layer confined to a rectangle whose contents are composited with what is drawn behind it by
    /// <paramref name="op"/>, replacing it inside the rectangle; a plain layer where the renderer cannot.
    /// </summary>
    public void PushLayer(Rect bounds, LayerOperator op, float opacity = 1)
    {
        Context.PushLayer(bounds, op, opacity);
        _layers++;
    }

    /// <summary>
    /// Starts a layer confined to a rounded rectangle whose contents are composited with what is drawn behind it by
    /// <paramref name="op"/>, replacing it inside the shape; a plain layer where the renderer cannot.
    /// </summary>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity = 1)
    {
        Context.PushLayer(bounds, cornerRadii, op, opacity);
        _layers++;
    }

    /// <summary>Starts a shaped layer executing one 2D effect pass until the matching <see cref="PopLayer"/>.</summary>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, EffectPass pass,
        ReadOnlySpan<Vector4> parameters = default, float opacity = 1)
    {
        Context.PushLayer(bounds, cornerRadii, pass, parameters, opacity);
        _layers++;
    }

    /// <summary>Starts a shaped layer executing a 2D effect chain until the matching <see cref="PopLayer"/>.</summary>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters = default, float opacity = 1)
    {
        Context.PushLayer(bounds, cornerRadii, passes, parameters, opacity);
        _layers++;
    }

    /// <summary>Ends the innermost group started by <see cref="PushLayer(float)"/> or its overloads.</summary>
    public void PopLayer()
    {
        if (_layers == 0)
            throw new InvalidOperationException("No layer is open.");
        _layers--;
        Context.PopLayer();
    }

    // ---- Run ----

    internal void Begin(PaintContext context, WindowHost host, Size size, float x, float y)
    {
        _context = context;
        _host = host;
        Size = size;
        _pathsUsed = 0;
        _clips = 0;
        _clipDepth = 0;
        _emptyClips = 0;
        _layers = 0;
        _textResolved = false;
        _paint++;
        context.Translate(x, y);
        _x = x;
        _y = y;
    }

    internal void End()
    {
        PaintContext context = _context!;
        while (_clipDepth > 0)
            PopClip();
        while (_layers > 0)
            PopLayer();
        context.Translate(-_x, -_y);
        _context = null;
        _host = null;

        // Text the run did not draw is let go.
        foreach (KeyValuePair<TextKey, CanvasText> entry in _texts)
        {
            if (entry.Value.Paint != _paint)
                _stale.Add(entry.Key);
        }

        for (int i = 0; i < _stale.Count; i++)
            _texts.Remove(_stale[i]);
        _stale.Clear();
    }

    /// <summary>The node left its window: its shaped text goes (the text system may differ in the next one).</summary>
    internal void Release() => _texts.Clear();

    private readonly struct TextKey(string text, float size, FontId font) : IEquatable<TextKey>
    {
        public readonly string Text = text;
        public readonly float Size = size;
        public readonly FontId Font = font;

        public bool Equals(TextKey other) => Size.Equals(other.Size) && Font == other.Font && string.Equals(Text, other.Text, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is TextKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(string.GetHashCode(Text, StringComparison.Ordinal), Size, Font);
    }

    private sealed class CanvasText
    {
        public readonly TextLayout Layout;
        public readonly FontId Font;
        public readonly float Size;
        public uint Paint;

        public CanvasText(string text, FontId font, float size)
        {
            Font = font;
            Size = size;
            var source = new StringTextSource();
            source.SetText(text);
            Layout = new TextLayout(source);
        }
    }
}
