using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// Turns a node tree into scene primitives. Nodes paint through it in logical pixels relative to their
/// own top-left corner; it applies the accumulated translation, the logical-to-device scale and the
/// current clip, snaps to device pixels and appends to the <see cref="Scene"/> in back-to-front order.
/// </summary>
/// <remarks>
/// <para>Pixel snapping:</para>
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
public sealed partial class PaintContext
{
    internal struct ClipState
    {
        public Rect Bounds;
        public uint Index;
        public bool HasLayer;
    }

    /// <summary>A node being painted afresh, as its children see it.</summary>
    private struct Frame
    {
        // The node's range in the previous frame's record, or -1 if it has none there; the version of that
        // recording; and the whole device pixels of the node's origin when it was recorded.
        public int OldStart;
        public ulong OldVersion;
        public float OldIx;
        public float OldIy;

        // Where its new range starts, the version of the new recording, and the whole pixels of its origin now.
        public int NewStart;
        public ulong NewVersion;
        public float NewIx;
        public float NewIy;

        // The count of incomplete ranges when it started.
        public int Incomplete;

        // The count of clips pushed when it started.
        public int ClipPushes;

        // The node, while its range is painted.
        public Node? Node;
    }

    private int _clipPushes;

    // The transform from the coordinates being painted in to the target's pixels: the identity but under a transform of the
    // scene's (PushTransform: one shown other than it is painted, or one that is not a scale and a translation).
    // _clip.Bounds is in the coordinates painted in, and the clip entry _clip.Index carries this transform. How many such
    // transforms are open.
    private DrawTransform _transform = DrawTransform.Identity;
    private int _transformDepth;
    private bool _patchTransform;

    private static readonly Rect Unbounded = new(-1e9f, -1e9f, 2e9f, 2e9f);

    private readonly GlyphAtlas? _atlas;

    // Turns paths into triangles, and strokes into outlines (created by the first stroke, so that an application that
    // only fills paths links no stroker).
    private PathTriangulator? _triangulator;
    private IPathStroker? _stroker;
    private PathBuilder? _shapePath;
    private PathBuilder? _brushRect;
    private ClipState[] _clips = new ClipState[8];
    private int _clipDepth;
    private ClipState _clip;
    private float _x;
    private float _y;
    private float _k = 1; // Paint-time scale of the current node's coordinates (styling transforms).

    // The current origin in device pixels, as a whole number of pixels and a fraction in [0, 1). Each translation adds
    // its whole and fractional parts separately, so that a node's fraction depends only on its parents' fractions and the
    // positions down to it: when a node moves by whole device pixels, every fraction in its subtree stays the same bit for
    // bit; everything it paints is computed from those and its own coordinates (LocalX and the like), so it paints exactly
    // what it painted before, moved by whole pixels. That is what lets its range be replayed, moved.
    // Painting into a sink, _ix and _iy are instead the origin in logical pixels relative to the node being painted into
    // the sink, summed from the positions below that node only, so that a node sends the same coordinates wherever it is
    // in the window; _fx and _fy are unused.
    private float _ix;
    private float _fx;
    private float _iy;
    private float _fy;
    private bool _subpixel;
    private Scene _scene = null!;
    private Scene? _previous;
    private int _layerDepth;

    private Frame[] _frames = new Frame[32];
    private int _frameDepth;
    private ulong _versions;
    private int _incomplete;
    private Scene? _lastScene;
    private float _lastScale;
    private PixelSize _lastSurface;
    private ulong _lastFrameVersion;
    private bool _surfaceChanged;
    private bool _reducesTransparency;
    private bool _lastReducesTransparency;

    private readonly ImageAtlas? _images;
    private readonly IRenderer? _renderer;
    private readonly IPaintSink? _sink;
    private readonly WindowHost? _sinkHost;
    private bool _sinkReuse;
    private bool _sinkFrameEnded;
    private SinkEnclosing[] _nodeOrigins = []; // What encloses each node being painted into a sink; allocated for a sink.
    private int _nodeOriginDepth;

    internal PaintContext(GlyphAtlas atlas, ImageAtlas? images = null, IRenderer? renderer = null)
    {
        if (!SceneRendering.IsSupported)
            throw new NotSupportedException("Scene rendering is disabled (FujuSceneRendering=false).");
        _atlas = atlas;
        _images = images;
        _renderer = renderer;
    }

    internal PaintContext(IPaintSink sink, WindowHost? sinkHost = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        _sinkHost = sinkHost;
        _nodeOrigins = new SinkEnclosing[16];
        _versions = SinkVersions;
    }

    /// <summary>
    /// Returns whether this context's renderer supports compiling and executing <paramref name="shader"/>.
    /// When <see langword="false"/>, layers using the shader fall back to built-in passes or omit it.
    /// </summary>
    public bool Supports(EffectShader shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        return _sink is { } sink ? sink.SupportsEffect(shader) : _renderer?.SupportsEffect(shader) ?? false;
    }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale { get; private set; } = 1;

    /// <summary>The current translation: where the painting node's top-left corner is, in logical window coordinates.</summary>
    public Point Origin => new(_x, _y);

    /// <summary>The current clip in device pixels; very large when nothing clips.</summary>
    internal Rect ClipBounds => _clip.Bounds;

    /// <summary>The number of nodes whose paint code ran in the last frame.</summary>
    internal int PaintedNodes { get; private set; }

    /// <summary>The number of nodes whose previous paint was replayed in the last frame (descendants of those not counted).</summary>
    internal int ReplayedNodes { get; private set; }

    /// <summary>The number of operations replayed in the last frame.</summary>
    internal int ReplayedOps { get; private set; }

    /// <summary>Paints a tree into a scene, which must be open, painting every node afresh.</summary>
    internal void Paint(Node root, Scene scene, float scale) => Paint(root, null, scene, null, scale, reuse: false);

    /// <inheritdoc cref="Paint(Node, WindowLayers?, Scene, Scene?, float, bool)"/>
    internal void Paint(Node root, Scene scene, Scene? previous, float scale, bool reuse) => Paint(root, null, scene, previous, scale, reuse);

    /// <summary>
    /// Paints a tree into a scene, which must be open. With <paramref name="reuse"/>, nodes that need no
    /// paint replay their ranges from <paramref name="previous"/>, which must be the scene this context
    /// painted last, at the same scale. A window's overlays, if any, are painted after the tree, as its last siblings.
    /// </summary>
    internal void Paint(Node root, WindowLayers? layers, Scene scene, Scene? previous, float scale, bool reuse)
    {
        if (!SceneRendering.IsSupported)
            return;
        _scene = scene;
        Scale = scale;
        _x = _y = 0;
        _ix = _fx = _iy = _fy = 0;
        _k = 1;
        _subpixel = false;
        _clipDepth = 0;
        _layerDepth = 0;
        _transform = DrawTransform.Identity;
        _transformDepth = 0;
        _clip = new ClipState { Bounds = Unbounded, Index = 0 };
        _incomplete = 0;
        StateChanged();
        PaintedNodes = ReplayedNodes = ReplayedOps = DroppedNodes = PatchedNodes = 0;
        _stamp++;

        bool reducesTransparency = ReducesTransparency;
        bool valid = reuse && previous is not null && ReferenceEquals(previous, _lastScene) && scale == _lastScale &&
            reducesTransparency == _lastReducesTransparency && _lastFrameVersion != 0;
        _surfaceChanged = valid && Surface != _lastSurface;
        _previous = valid ? previous : null;
        ulong frameVersion = ++_versions;
        _frames[0] = new Frame
        {
            OldStart = valid ? 0 : -1,
            OldVersion = _lastFrameVersion,
            NewStart = scene.OpCount,
            NewVersion = frameVersion,
        };
        _frameDepth = 1;
        _atlas!.BeginFrame(scene, previous);
        _images?.BeginFrame(scene, previous);
        _lastScene = null;
        try
        {
            root.PaintTree(this);
            layers?.Paint(this);
        }
        finally
        {
            _scene = null!;
            _previous = null;
        }

        _lastScene = scene;
        _lastScale = scale;
        _lastSurface = Surface;
        _lastReducesTransparency = reducesTransparency;
        _lastFrameVersion = frameVersion;
    }

    /// <summary>Paints a tree into this context's <see cref="IPaintSink"/>.</summary>
    internal void Paint(Node root, WindowLayers? layers, Size size, float scale, Color clear, bool reuse)
    {
        IPaintSink sink = _sink ?? throw new InvalidOperationException("This paint context has no sink.");
        Scale = scale;
        _x = _y = 0;
        _ix = _fx = _iy = _fy = 0;
        _k = 1;
        _subpixel = false;
        _clipDepth = 0;
        _layerDepth = 0;
        _nodeOriginDepth = 0;
        PaintedNodes = ReplayedNodes = ReplayedOps = DroppedNodes = PatchedNodes = 0;

        bool reducesTransparency = ReducesTransparency;
        // A frame that did not end (painting threw) left the sink with part of a frame, and the nodes it reached with
        // their dirty flags cleared: the next frame paints everything.
        bool effectiveReuse = reuse && _sinkFrameEnded && scale == _lastScale && reducesTransparency == _lastReducesTransparency;
        _sinkReuse = effectiveReuse;
        _sinkFrameEnded = false;
        BeginSinkFrame(full: !effectiveReuse);
        sink.BeginFrame(new PaintFrame(size, scale, clear, !effectiveReuse));
        try
        {
            root.PaintTree(this);
            layers?.Paint(this);
            _sinkHost?.OnAfterSinkPaint();
            sink.EndFrame();
            _sinkFrameEnded = true;
            EndSinkFrame();
        }
        finally
        {
            _sinkReuse = false;
            Array.Clear(_nodeOrigins, 0, _nodeOriginDepth);
            _sinkNode = null;
            _nodeOriginDepth = 0;
            _clipDepth = 0;
            _layerDepth = 0;
        }

        _lastScale = scale;
        _lastReducesTransparency = reducesTransparency;
    }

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

        if (_sink is { } sink)
        {
            sink.FillQuad(
                bounds.Offset(_ix, _iy),
                background,
                hasBorder ? borderColor : default,
                hasBorder ? borderWidths : default,
                cornerRadii);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        float s = Scale * _k;
        Rect quadBounds = _subpixel ? TransformRect(bounds) : SnapRect(bounds);
        _scene.Add(new Quad
        {
            Clip = _clip.Index,
            Bounds = quadBounds,
            Background = background,
            BorderColor = hasBorder ? borderColor : default,
            BorderWidths = hasBorder
                ? (_subpixel
                    ? new Edges(borderWidths.Left * s, borderWidths.Top * s, borderWidths.Right * s, borderWidths.Bottom * s)
                    : new Edges(SnapWidth(borderWidths.Left * s), SnapWidth(borderWidths.Top * s), SnapWidth(borderWidths.Right * s), SnapWidth(borderWidths.Bottom * s)))
                : default,
            CornerRadii = cornerRadii.Scale(s).Clamp(quadBounds.Width, quadBounds.Height),
        });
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
    /// frame (a caret), whose paint then keeps its shape and is patched in place (PaintContext.Patch.cs).
    /// </summary>
    public void FillRectKeepingPlace(Rect bounds, Color color)
    {
        if (_sink is { } sink)
        {
            sink.FillQuad(bounds.Offset(_ix, _iy), color, default, default, default);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        _scene.Add(new Quad
        {
            Clip = _clip.Index,
            Bounds = _subpixel ? TransformRect(bounds) : SnapRect(bounds),
            Background = color,
        });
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
        if (_sink is { } sink)
        {
            var run = new PaintGlyphRun(glyphs, default, 0, new Point(baselineOrigin.X + _ix, baselineOrigin.Y + _iy), fontSize,
                float.NaN, first, 1, isRightToLeft: false, drawsColorGlyphs: true, brush: brush, hasBrush: true);
            sink.DrawGlyphs(in run);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;
        if (!Supports(LayerOperators.Shader))
        {
            DrawGlyphs(glyphs, baselineOrigin, fontSize, first);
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
        if ((color.A <= 0 && !stroked) || opacity <= 0)
            return;
        if (_sink is { } sink)
        {
            if (glyphs.IsEmpty)
                return;
            var run = new PaintGlyphRun(
                glyphs,
                text,
                textStart,
                new Point(baselineOrigin.X + _ix, baselineOrigin.Y + _iy),
                fontSize,
                advance,
                color,
                opacity,
                isRightToLeft,
                colorGlyphs,
                features,
                stroked ? stroke : default);
            sink.DrawGlyphs(in run);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;
        if (stroked)
        {
            if (!stroke.OverFill)
                StrokeGlyphs(glyphs, baselineOrigin, fontSize, stroke, opacity);
            if (color.A > 0)
                FillGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs, opacity);
            if (stroke.OverFill)
                StrokeGlyphs(glyphs, baselineOrigin, fontSize, stroke, opacity);
            return;
        }

        FillGlyphs(glyphs, baselineOrigin, fontSize, color, colorGlyphs, opacity);
    }

    /// <summary>Draws glyphs from the atlas (the scene's part of <see cref="DrawGlyphs(ReadOnlySpan{ShapedGlyph}, Point, float, Color)"/>).</summary>
    private void FillGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity)
    {
        Color mono = opacity >= 1 ? color : color.WithAlpha(color.A * opacity);

        float s = Scale * _k;
        float originX = LocalX(baselineOrigin.X * s);
        float originY = LocalY(baselineOrigin.Y * s);
        bool outlines = DrawsGlyphsAsOutlines;
        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly ShapedGlyph glyph = ref glyphs[i];
            float gx = originX + glyph.X * s;
            float pixel = MathF.Floor(gx);
            int subpixel = (int)MathF.Floor((gx - pixel) * GlyphAtlas.SubpixelSteps + 0.5f);
            if (subpixel == GlyphAtlas.SubpixelSteps)
            {
                pixel += 1;
                subpixel = 0;
            }

            if (outlines && FillGlyphOutline(glyph, fontSize, s, _ix + pixel + ((float)subpixel / GlyphAtlas.SubpixelSteps), _iy + Snap(originY + glyph.Y * s), mono))
                continue;

            pixel += _ix;
            float baseline = _iy + Snap(originY + glyph.Y * s);
            GlyphEntry entry = _atlas!.Get(glyph.Font, glyph.Glyph, fontSize, s, subpixel);
            if (entry.Width == 0)
            {
                if (entry.IsColor && colorGlyphs && ColorGlyphSupport.IsSupported)
                    DrawColorGlyph(glyph, gx + _ix, baseline, fontSize, s, color, opacity);
                continue;
            }

            _scene.Add(new MonoSprite
            {
                Clip = _clip.Index,
                Texture = entry.Texture,
                Bounds = new Rect(pixel + entry.Left, baseline + entry.Top, entry.Width, entry.Height),
                Color = mono,
                Source = entry.Source,
            });
        }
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
        if (_sink is { } sink)
        {
            sink.DrawShadow(bounds.Offset(_ix, _iy), cornerRadii, in shadow);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        float s = Scale * _k;
        Rect box = SnapRect(bounds);
        CornerRadii radii = cornerRadii.Scale(s).Clamp(box.Width, box.Height);
        float spread = shadow.Spread * s;
        if (shadow.Inset)
            spread = -spread;
        // The shape is offset from the box (on whole pixels) by multiples of 1/256 pixel, which whole pixels can be added to
        // exactly: a shadow replayed moved by whole pixels is then the very shadow painted there.
        Rect shape = new(
            box.X + Quantize(shadow.OffsetX * s - spread),
            box.Y + Quantize(shadow.OffsetY * s - spread),
            MathF.Max(0, box.Width + 2 * spread),
            MathF.Max(0, box.Height + 2 * spread));
        if (!shadow.Inset && shape.IsEmpty)
            return;

        CornerRadii shapeRadii = new CornerRadii(Spread(radii.TopLeft, spread), Spread(radii.TopRight, spread), Spread(radii.BottomRight, spread), Spread(radii.BottomLeft, spread))
            .Clamp(shape.Width, shape.Height);
        _scene.Add(new ShadowPrimitive
        {
            Clip = _clip.Index,
            Inset = shadow.Inset ? 1u : 0u,
            Bounds = box,
            CornerRadii = radii,
            ShapeBounds = shape,
            ShapeRadii = shapeRadii,
            Color = shadow.Color,
            Sigma = MathF.Max(0, shadow.Blur) * s * 0.5f,
        });

        static float Spread(float radius, float spread) => radius > 0 ? MathF.Max(0, radius + spread) : 0;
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
        if (_sink is { } sink)
        {
            sink.DrawUnderline(new Rect(x + _ix, y + _iy, width, thickness), color, wavy);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        float s = Scale * _k;
        float left = _ix + Snap(LocalX(x * s));
        float right = _ix + Snap(LocalX((x + width) * s));
        if (right <= left)
            return;
        float t = SnapWidth(thickness * s);
        if (!wavy)
        {
            float top = _iy + Snap(LocalY(y * s));
            _scene.Add(new Underline
            {
                Clip = _clip.Index,
                Bounds = new Rect(left, top, right - left, t),
                Color = color,
                Thickness = t,
            });
            return;
        }

        // Centred on a pixel centre for an odd thickness, on a pixel edge for an even one, so that the wave's
        // crests land on whole pixels.
        float centre = _iy + MathF.Floor(LocalY(y * s)) + (t % 2 == 1 ? 0.5f : 0);
        float amplitude = t;
        float half = amplitude + t * 0.5f + 1;
        _scene.Add(new Underline
        {
            Clip = _clip.Index,
            Wavy = 1,
            Bounds = new Rect(left, centre - half, right - left, 2 * half),
            Color = color,
            Thickness = t,
            Amplitude = amplitude,
            Wavelength = 6 * t,
        });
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
        if (_sink is { } sink)
        {
            if (tint.A <= 0)
                return;
            ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
            Rect clippedSource = source.Intersect(new Rect(0, 0, bitmap.Width, bitmap.Height));
            if (clippedSource.IsEmpty)
                return;
            if (_sinkHost is { } host)
                bitmap.DrawnInto(host);
            NoteSinkImage(bitmap);
            sink.DrawImage(bitmap, clippedSource, bounds.Offset(_ix, _iy), cornerRadii, tint, nearest);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        if (_images is null)
            throw new InvalidOperationException("This paint context has no image atlas.");
        if (tint.A <= 0)
            return;
        (TextureId texture, Rect slot) = _images.Get(bitmap);
        Rect inSlot = new Rect(slot.X + source.X, slot.Y + source.Y, source.Width, source.Height).Intersect(slot);
        if (inSlot.IsEmpty)
            return;
        DrawTexture(texture, inSlot, bounds, cornerRadii, tint, nearest);
    }

    /// <summary>Draws part of a colour texture owned by this window's renderer.</summary>
    /// <param name="texture">A texture in <see cref="TextureFormat.Rgba8Premultiplied"/>, or one whose alpha <paramref name="alpha"/> describes.</param>
    /// <param name="source">The part of the texture to draw, in texels.</param>
    /// <param name="bounds">Where to draw it, relative to the painting node.</param>
    /// <param name="cornerRadii">The corner radii of <paramref name="bounds"/>.</param>
    /// <param name="tint">Multiplies every texel; white draws the texture as it is, and its alpha is the opacity.</param>
    /// <param name="nearest">Whether to sample the nearest texel instead of filtering.</param>
    /// <param name="orientation">How the source is turned or mirrored to fill the bounds.</param>
    /// <param name="alpha">What the texture's fourth channel holds.</param>
    internal void DrawTexture(TextureId texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest,
        ImageOrientation orientation = ImageOrientation.Normal, TextureAlpha alpha = TextureAlpha.Premultiplied)
    {
        if (tint.A <= 0)
            return;
        Rect snapped = SnapRect(bounds);
        _scene.Add(new PolySprite
        {
            Clip = _clip.Index,
            Texture = texture,
            Bounds = snapped,
            Source = source,
            CornerRadii = cornerRadii.Scale(Scale * _k).Clamp(snapped.Width, snapped.Height),
            Tint = tint,
            Nearest = nearest ? 1u : 0u,
            Orientation = (ImageOrientation)((uint)orientation & 7),
            Alpha = alpha,
        });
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
        if (!SceneRendering.IsSupported || _sink is not null)
            return;
        if (!texture.TryGetDrawable(out _, out int width, out int height))
            return;

        DrawExternalTexture(
            texture,
            new Rect(0, 0, width, height),
            bounds,
            cornerRadii,
            new Color(1, 1, 1, Math.Clamp(opacity, 0f, 1f)),
            nearest,
            orientation);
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
        if (!SceneRendering.IsSupported || _sink is not null)
            return;
        if (tint.A <= 0)
            return;
        if (!texture.TryGetDrawable(out TextureId textureId, out _, out _))
            return;
        if (source.Width <= 0 || source.Height <= 0)
            return;

        DrawTexture(textureId, source, bounds, cornerRadii, tint, nearest, orientation, texture.SampledAlpha);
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
        if (!SceneRendering.IsSupported || _sink is not null)
            return;
        if (tint.A <= 0 || source.Width <= 0 || source.Height <= 0 || !texture.TryGetDrawable(out TextureId textureId))
            return;

        DrawTexture(textureId, source, bounds, cornerRadii, tint, nearest: false, orientation, TextureAlpha.Opaque);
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
        DrawPath(path, origin, scale, color, default, float.NaN, snap: false);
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
        if (SceneRendering.IsSupported && _sink is null)
            _stroker ??= new PathStroker();
        DrawPath(path, origin, scale, color, new StrokeStyle(width, join, cap, MathF.Max(1, miterLimit), dash, nonScaling), float.NaN, snap: false);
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
        DrawPath(path, origin, scale, color, default, snap: false);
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
        if (SceneRendering.IsSupported && _sink is null)
            _stroker ??= new PathStroker();
        DrawPath(path, origin, scale, color, new StrokeStyle(width, join, cap, MathF.Max(1, miterLimit), dash, nonScaling), snap: false);
    }

    /// <summary>
    /// Fills or strokes what a builder holds (see <see cref="FillPath(PathBuilder, Point, float, Color)"/>); with
    /// <paramref name="snap"/>, the origin is rounded to a whole device pixel, as an icon's is. A stroke needs the
    /// stroker installed first (<see cref="StrokePath(PathBuilder, Point, float, Color, float, StrokeJoin, StrokeCap, float, DashPattern, bool)"/> does it).
    /// </summary>
    internal void DrawPath(PathBuilder path, Point origin, float scale, Color color, in StrokeStyle stroke, bool snap) =>
        DrawPath(path, origin, scale, color, stroke, snap, default);

    /// <summary>
    /// Fills what a builder holds, as <see cref="FillPath(PathBuilder, Point, float, Color)"/> does; with
    /// <paramref name="snap"/>, the origin is rounded to a whole device pixel, as an icon's is, which keeps a shape designed
    /// on a pixel grid sharp.
    /// </summary>
    public void FillPath(PathBuilder path, Point origin, float scale, Color color, bool snap) =>
        DrawPath(path, origin, scale, color, default, snap, default);

    /// <summary>
    /// Fills a path, as <see cref="FillPath(VectorPath, Point, float, Color)"/> does; with <paramref name="snap"/>, the
    /// origin is rounded to a whole device pixel, as an icon's is.
    /// </summary>
    public void FillPath(VectorPath path, Point origin, float scale, Color color, bool snap) =>
        DrawPath(path, origin, scale, color, default, float.NaN, snap);

    /// <summary>
    /// Fills what a builder holds with bounds that hold <paramref name="extent"/> (in the builder's coordinates) whatever
    /// the shape: a shape that changes inside it every frame (a progress ring's arc) keeps its bounds, so that its frames
    /// are patched in place (PaintContext.Patch.cs).
    /// </summary>
    public void FillPath(PathBuilder path, Point origin, float scale, Color color, Rect extent) =>
        DrawPath(path, origin, scale, color, default, snap: false, extent);

    private void DrawPath(PathBuilder path, Point origin, float scale, Color color, in StrokeStyle stroke, bool snap, Rect extent)
    {
        if (color.A <= 0 || path.Commands.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return;

        if (_sink is { } sink)
        {
            var paintPath = new PaintPath(
                null,
                path.Commands,
                path.Coordinates,
                stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
                new Point(origin.X + _ix, origin.Y + _iy),
                scale,
                float.NaN);
            PaintBrush brush = stroke.Width > 0
                ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
                : PaintBrush.SolidFill(color);
            sink.DrawPath(in paintPath, in brush);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        PathOrigin(origin, scale, float.NaN, snap, out float s, out float ox, out float oy);
        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        Outline(triangles, path.Commands, path.Coordinates, s, mirrored: false, stroke);
        triangles.EndPiece(stroke.Width <= 0 && path.FillRule == FillRule.EvenOdd, 1);
        triangles.Finish(extent.IsEmpty ? default : new Rect(extent.X * s, extent.Y * s, extent.Width * s, extent.Height * s));
        if (!triangles.Points.IsEmpty)
            AddPath(triangles.Bounds, ox, oy, color, triangles.Pieces, triangles.Points);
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
        var stroke = brush.IsStroke ? new StrokeStyle(brush.StrokeWidth, brush.StrokeJoin, brush.StrokeCap, brush.MiterLimit, brush.Dash, brush.IsNonScaling) : default;
        if (brush.Kind == PaintBrushKind.Solid && brush.Blur > 0)
        {
            DrawBlurredPath(path, origin, scale, in brush, stroke);
            return;
        }

        if (brush.Kind == PaintBrushKind.Solid)
        {
            if (stroke.Width > 0 && SceneRendering.IsSupported && _sink is null)
                _stroker ??= new PathStroker();
            DrawPath(path, origin, scale, brush.Color.WithAlpha(brush.Color.A * brush.Opacity), stroke, snap: false, default);
            return;
        }

        if (path.Commands.IsEmpty || !(scale > 0) || !float.IsFinite(scale) || brush.Opacity <= 0)
            return;

        if (_sink is { } sink)
        {
            var paintPath = new PaintPath(null, path.Commands, path.Coordinates, stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
                new Point(origin.X + _ix, origin.Y + _iy), scale, float.NaN);
            if (brush.Bitmap is { } bitmap)
            {
                ObjectDisposedException.ThrowIf(bitmap.IsDisposed, bitmap);
                if (_sinkHost is { } host)
                    bitmap.DrawnInto(host);
                NoteSinkImage(bitmap);
            }

            sink.DrawPath(in paintPath, in brush);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        // A bitmap's place in the atlas: found (and uploaded, and kept for this frame) before anything is built.
        TextureId imageTexture = brush.Texture;
        Rect imageSource = brush.ImageSource;
        if (brush.Bitmap is { } patternBitmap)
        {
            if (_images is null)
                throw new InvalidOperationException("This paint context has no image atlas.");
            (imageTexture, Rect slot) = _images.Get(patternBitmap);
            imageSource = new Rect(slot.X + imageSource.X, slot.Y + imageSource.Y, imageSource.Width, imageSource.Height).Intersect(slot);
            if (imageSource.IsEmpty)
                return;
        }

        if (stroke.Width > 0)
            _stroker ??= new PathStroker();
        PathOrigin(origin, scale, float.NaN, snap: false, out float s, out float ox, out float oy);
        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        Outline(triangles, path.Commands, path.Coordinates, s, mirrored: false, stroke);
        triangles.EndPiece(new PathPiece(0, stroke.Width <= 0 && path.FillRule == FillRule.EvenOdd, 1u), 0);
        triangles.Finish(default);
        if (triangles.Points.IsEmpty)
            return;

        var bounds = new Rect(MathF.Round((ox + triangles.Bounds.X) * 256) / 256, MathF.Round((oy + triangles.Bounds.Y) * 256) / 256,
            triangles.Bounds.Width, triangles.Bounds.Height);
        if (_paints.Length < 1)
            _paints = new PathPaint[4];
        int stopCount = 0;
        AffineTransform t = brush.RadialTransform;
        _paints[0] = brush.Kind switch
        {
            PaintBrushKind.LinearGradient => Gradient(PathPaintKind.LinearGradient,
                brush.GradientStart.X, brush.GradientStart.Y, brush.GradientEnd.X, brush.GradientEnd.Y, 0, 0,
                brush.Opacity, brush.Stops, s, s, bounds.X - ox, bounds.Y - oy, ref stopCount),
            PaintBrushKind.FocalRadialGradient => Gradient(PathPaintKind.FocalRadialGradient,
                t.M11, t.M12, t.M21, t.M22, t.OffsetX, t.OffsetY,
                brush.Opacity, brush.Stops, s, s, bounds.X - ox, bounds.Y - oy, ref stopCount,
                brush.FocalPoint.X, brush.FocalPoint.Y, brush.FocalRadius),
            PaintBrushKind.Image => ImagePaint(in brush, s, s, bounds.X - ox, bounds.Y - oy, imageTexture, imageSource),
            PaintBrushKind.SweepGradient => Gradient(PathPaintKind.SweepGradient,
                t.M11, t.M12, t.M21, t.M22, t.OffsetX, t.OffsetY,
                brush.Opacity, brush.Stops, s, s, bounds.X - ox, bounds.Y - oy, ref stopCount,
                brush.StartAngle * (MathF.PI / 180f), brush.EndAngle * (MathF.PI / 180f)),
            _ => Gradient(PathPaintKind.RadialGradient, t.M11, t.M12, t.M21, t.M22, t.OffsetX, t.OffsetY,
                brush.Opacity, brush.Stops, s, s, bounds.X - ox, bounds.Y - oy, ref stopCount),
        };
        // Ours: a painted path's colour multiplies its paints; white at full alpha leaves them as they are.
        _scene.Add(new PathFill { Clip = _clip.Index, Bounds = bounds, Color = new Color(1, 1, 1, 1) },
            triangles.Pieces, triangles.Points, _paints.AsSpan(0, 1), _stops.AsSpan(0, stopCount));
    }

    /// <summary>
    /// A solid brush with a blur: the path's silhouette (filled, or the stroke's) blurred by a Gaussian at the brush's colour, with
    /// no offset, as a colour path's shadow is drawn, and nothing sharp over it.
    /// </summary>
    private void DrawBlurredPath(PathBuilder path, Point origin, float scale, in PaintBrush brush, in StrokeStyle stroke)
    {
        Color color = brush.Color.WithAlpha(brush.Color.A * brush.Opacity);
        if (color.A <= 0 || path.Commands.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return;
        if (_sink is { } sink)
        {
            var paintPath = new PaintPath(null, path.Commands, path.Coordinates, stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
                new Point(origin.X + _ix, origin.Y + _iy), scale, float.NaN);
            PaintBrush sunk = (stroke.Width > 0
                ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
                : PaintBrush.SolidFill(color)).Blurred(brush.Blur);
            sink.DrawPath(in paintPath, in sunk);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        if (stroke.Width > 0)
            _stroker ??= new PathStroker();
        PathOrigin(origin, scale, float.NaN, snap: false, out float s, out float ox, out float oy);
        float sigma = brush.Blur * s;
        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        Outline(triangles, path.Commands, path.Coordinates, s, mirrored: false, stroke);
        triangles.EndPiece(new PathPiece(0, stroke.Width <= 0 && path.FillRule == FillRule.EvenOdd, 1u), 0);
        // The bounds hold the blur: it reaches three sigma beyond the silhouette.
        triangles.Finish(default, 3 * sigma + 1);
        if (triangles.Points.IsEmpty)
            return;
        var bounds = new Rect(MathF.Round((ox + triangles.Bounds.X) * 256) / 256, MathF.Round((oy + triangles.Bounds.Y) * 256) / 256,
            triangles.Bounds.Width, triangles.Bounds.Height);
        if (_paints.Length < 1)
            _paints = new PathPaint[4];
        _paints[0] = new PathPaint { Kind = PathPaintKind.Shadow, Color = color, A = 0, B = 0, C = sigma };
        // Ours: the shadow paint carries the colour; white at full alpha leaves it as it is.
        _scene.Add(new PathFill { Clip = _clip.Index, Bounds = bounds, Color = new Color(1, 1, 1, 1) },
            triangles.Pieces, triangles.Points, _paints.AsSpan(0, 1), default);
    }

    /// <summary>
    /// Fills or strokes a path. With a <paramref name="mirrorAxis"/>, x is first mirrored about that vertical line
    /// (in path units); with <paramref name="snap"/>, the origin is rounded to a whole device pixel, which keeps an
    /// icon designed on a pixel grid sharp.
    /// </summary>
    internal void DrawPath(VectorPath path, Point origin, float scale, Color color, in StrokeStyle stroke, float mirrorAxis, bool snap)
    {
        if (stroke.Width <= 0 && path.ColorData is { } colorPath)
        {
            colorPath.Draw(this, path, origin, scale, color, mirrorAxis, snap);
            return;
        }

        if (color.A <= 0 || path.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return;

        if (_sink is { } sink)
        {
            var paintPathOrigin = new Point(origin.X + _ix, origin.Y + _iy);
            if (stroke.Width <= 0 && path.HasLayers)
            {
                for (int i = 0; i < path.LayerCount; i++)
                {
                    path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
                    if (verbs.IsEmpty)
                        continue;
                    var layerPath = new PaintPath(null, verbs, coordinates, path.FillRule, paintPathOrigin, scale, mirrorAxis);
                    var layerBrush = PaintBrush.SolidFill(color, alpha / 255f);
                    sink.DrawPath(in layerPath, in layerBrush);
                }

                return;
            }

            var paintPath = new PaintPath(
                path,
                path.Commands,
                path.Coordinates,
                stroke.Width > 0 ? FillRule.NonZero : path.FillRule,
                paintPathOrigin,
                scale,
                mirrorAxis);
            PaintBrush brush = stroke.Width > 0
                ? PaintBrush.SolidStroke(color, stroke.Width, stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling)
                : PaintBrush.SolidFill(color);
            sink.DrawPath(in paintPath, in brush);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        PathOrigin(origin, scale, mirrorAxis, snap, out float s, out float ox, out float oy);
        PathMesh mesh = MeshOf(path, s, !float.IsNaN(mirrorAxis), stroke);
        if (!mesh.Points.IsEmpty)
            AddPath(mesh.Bounds, ox, oy, color, mesh.Pieces, mesh.Points);
    }

    /// <summary>
    /// A path's triangles at a device scale (see <see cref="PathMesh"/>): the ones it keeps if they were made for the same
    /// scale, mirroring and stroke, otherwise made now and kept in their place.
    /// </summary>
    private PathMesh MeshOf(VectorPath path, float s, bool mirrored, in StrokeStyle stroke)
    {
        PathMesh? kept = path.Mesh;
        float h = stroke.Width > 0 ? HalfWidthOf(stroke, s) : 0;
        if (kept is not null && (kept.Matches(s, mirrored, stroke, h) || stroke.NonScaling && kept.TryRescale(s, mirrored, stroke, h)))
            return kept;

        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        // A solid stroke of a width in pixels keeps its anchors, so that another scale moves its triangles (TryRescale).
        bool anchored = stroke.NonScaling && stroke.Dash is null;
        triangles.Reset(anchored);
        (float Min, float Max) range = default;
        if (stroke.Width > 0)
        {
            range = Outline(triangles, path.Commands, path.Coordinates, s, mirrored, stroke);
            triangles.EndPiece(evenOdd: false, 1);
        }
        else if (path.HasLayers)
        {
            bool evenOdd = path.FillRule == FillRule.EvenOdd;
            for (int i = 0; i < path.LayerCount; i++)
            {
                path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
                Outline(triangles, verbs, coordinates, s, mirrored, default);
                triangles.EndPiece(evenOdd, alpha / 255f);
            }
        }
        else
        {
            Outline(triangles, path.Commands, path.Coordinates, s, mirrored, default);
            triangles.EndPiece(path.FillRule == FillRule.EvenOdd, 1);
        }

        triangles.Finish();
        kept ??= path.Mesh = new PathMesh();
        kept.Set(s, mirrored, stroke, h, triangles, anchored ? range : default);
        return kept;
    }

    /// <summary>
    /// Adds the outline of commands and coordinates, scaled by <paramref name="s"/> about the origin, or its stroke; for a
    /// stroke, returns the range of factors of <paramref name="s"/> its outline holds for (see <see cref="PathStroker.Stroke"/>).
    /// </summary>
    private (float Min, float Max) Outline(PathTriangulator triangles, ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates, float s, bool mirrored, in StrokeStyle stroke)
    {
        if (stroke.Width > 0)
        {
            return _stroker!.Stroke(triangles, verbs, coordinates, new OutlineTransform(mirrored ? -s : s, 0, 0, s, 0, 0),
                HalfWidthOf(stroke, s), stroke.Join, stroke.Cap, stroke.MiterLimit, stroke.Dash, stroke.NonScaling ? PixelsPerLogicalShown() : s);
        }

        triangles.Append(verbs, coordinates, mirrored ? -s : s, s, 0, 0);
        return default;
    }

    /// <summary>Half a stroke's width in device pixels, for a path drawn at <paramref name="s"/> device pixels per unit.</summary>
    private float HalfWidthOf(in StrokeStyle stroke, float s) => stroke.Width * (stroke.NonScaling ? PixelsPerLogicalShown() : s) / 2;

    /// <summary>
    /// The device pixels painted per logical pixel of the window as it is shown: the window's scale, divided by the scale of
    /// the scene's transform that what is painted now is drawn through (a map painted upright at twice its scale is shown at
    /// half). A transform that is not a uniform scale contributes the square root of its determinant.
    /// </summary>
    private float PixelsPerLogicalShown()
    {
        float det = MathF.Abs(_transform.M11 * _transform.M22 - _transform.M12 * _transform.M21);
        float shown = MathF.Sqrt(det);
        return shown > 0 && float.IsFinite(shown) ? Scale / shown : Scale;
    }

    /// <summary>
    /// Adds a path whose triangles cover <paramref name="bounds"/> about a device origin, under the current clip. The
    /// corner of its bounds is rounded to 1/256 of a pixel, the grid a GPU snaps a triangle's points to: a path moved by
    /// whole pixels then lands where painting it there would put it, to the bit, as a replayed one is.
    /// </summary>
    private void AddPath(Rect bounds, float ox, float oy, Color color, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> points) =>
        _scene.Add(new PathFill
        {
            Clip = _clip.Index,
            Bounds = new Rect(MathF.Round((ox + bounds.X) * 256) / 256, MathF.Round((oy + bounds.Y) * 256) / 256, bounds.Width, bounds.Height),
            Color = color,
        }, pieces, points);

    /// <summary>
    /// The device scale of a path drawn at <paramref name="scale"/> and the device position of its point (0, 0): mirrored
    /// about <paramref name="mirrorAxis"/> (in path units) unless it is NaN, and rounded to a whole pixel with
    /// <paramref name="snap"/>.
    /// </summary>
    private void PathOrigin(Point origin, float scale, float mirrorAxis, bool snap, out float s, out float ox, out float oy)
    {
        s = Scale * _k * scale;
        ox = LocalX(origin.X * _k * Scale);
        oy = LocalY(origin.Y * _k * Scale);
        if (!float.IsNaN(mirrorAxis))
            ox += 2 * mirrorAxis * s;
        if (snap)
        {
            ox = Snap(ox);
            oy = Snap(oy);
        }

        ox += _ix;
        oy += _iy;
    }

    /// <summary>The size of the surface painted, in device pixels; empty when unknown (a subtree painted on its own).</summary>
    internal PixelSize Surface { get; set; }

    private PathPaint[] _paints = [];
    private GradientStop[] _stops = [];

    /// <summary>
    /// Paints a colour path (see <see cref="PathFill"/>): one piece per shape of <paramref name="colors"/>, with the shape's
    /// shadow and paints, mapped from path units to the path's pixels as its triangles are, at <paramref name="alpha"/>.
    /// </summary>
    internal void DrawColorPath(VectorPath path, ColorPath colors, Point origin, float scale, float alpha, float mirrorAxis, bool snap)
    {
        if (_sink is { } sink)
        {
            var paintPathOrigin = new Point(origin.X + _ix, origin.Y + _iy);
            for (int i = 0; i < colors.Shapes.Length; i++)
            {
                ColorPath.ColorShape shape = colors.Shapes[i];
                colors.GetShape(path, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
                if (verbs.IsEmpty)
                    continue;
                var paintPath = new PaintPath(null, verbs, coordinates, shape.FillRule, paintPathOrigin, scale, mirrorAxis);
                foreach (VectorPaint paint in shape.Paints)
                {
                    PaintBrush brush = paint.Kind switch
                    {
                        VectorPaint.KindSolid => PaintBrush.SolidFill(paint.SolidColor, paint.Opacity * alpha),
                        VectorPaint.KindLinearGradient => new PaintBrush(
                            PaintBrushKind.LinearGradient, default, paint.Opacity * alpha, paint.Stops,
                            new Point(paint.P0, paint.P1), new Point(paint.P2, paint.P3),
                            default, isStroke: false, 0, default, default, 0),
                        _ => new PaintBrush(
                            PaintBrushKind.RadialGradient, default, paint.Opacity * alpha, paint.Stops,
                            default, default,
                            new AffineTransform(paint.P0, paint.P1, paint.P2, paint.P3, paint.P4, paint.P5),
                            isStroke: false, 0, default, default, 0),
                    };
                    sink.DrawPath(in paintPath, in brush);
                }
            }

            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        PathOrigin(origin, scale, mirrorAxis, snap, out float s, out float ox, out float oy);
        bool mirrored = !float.IsNaN(mirrorAxis);
        PathMesh mesh = ColorMeshOf(path, colors, s, mirrored);
        if (mesh.Points.IsEmpty)
            return;

        var bounds = new Rect(MathF.Round((ox + mesh.Bounds.X) * 256) / 256, MathF.Round((oy + mesh.Bounds.Y) * 256) / 256, mesh.Bounds.Width, mesh.Bounds.Height);
        float m = mirrored ? -s : s;
        // A point (x, y) of the path's pixels relative to the corner of its bounds is the point ((x + cx) / m, (y + cy) / s)
        // of the path.
        float cx = bounds.X - ox, cy = bounds.Y - oy;
        int paintCount = 0, stopCount = 0;
        foreach (PathPiece piece in mesh.Pieces)
            paintCount += (int)piece.PaintCount;
        if (_paints.Length < paintCount)
            _paints = new PathPaint[Math.Max(paintCount, _paints.Length * 2)];

        int at = 0;
        ReadOnlySpan<int> tags = mesh.Tags;
        for (int i = 0; i < tags.Length; i++)
        {
            ColorPath.ColorShape shape = colors.Shapes[tags[i]];
            if (shape.HasShadow)
            {
                _paints[at++] = new PathPaint
                {
                    Kind = PathPaintKind.Shadow,
                    Color = shape.ShadowColor,
                    A = shape.ShadowDx * m,
                    B = shape.ShadowDy * s,
                    C = shape.ShadowSigma * s,
                };
            }

            foreach (VectorPaint paint in shape.Paints)
                _paints[at++] = Paint(paint, m, s, cx, cy, ref stopCount);
        }

        _scene.Add(new PathFill { Clip = _clip.Index, Bounds = bounds, Color = new Color(1, 1, 1, alpha) },
            mesh.Pieces, mesh.Points, _paints.AsSpan(0, at), _stops.AsSpan(0, stopCount));
    }

    /// <summary>
    /// A paint of a colour path's shape as the scene takes it: a gradient's map from path units composed with the map from
    /// the path's pixels to path units, its stops appended to <see cref="_stops"/>; a gradient that cannot be mapped is its
    /// last stop's colour.
    /// </summary>
    private PathPaint Paint(VectorPaint paint, float m, float s, float cx, float cy, ref int stopCount)
    {
        if (paint.Kind == VectorPaint.KindSolid)
            return new PathPaint { Kind = PathPaintKind.Solid, Color = paint.SolidColor };
        return Gradient(paint.Kind == VectorPaint.KindLinearGradient ? PathPaintKind.LinearGradient : PathPaintKind.RadialGradient, paint.P0, paint.P1, paint.P2, paint.P3, paint.P4, paint.P5,
            paint.Opacity, paint.Stops, m, s, cx, cy, ref stopCount);
    }

    /// <summary>
    /// A gradient as the scene takes it (see <see cref="Paint(VectorPaint, float, float, float, float, ref int)"/>): a linear one from (<paramref name="p0"/>,
    /// <paramref name="p1"/>) to (<paramref name="p2"/>, <paramref name="p3"/>), or a radial, focal radial or sweep one whose unit
    /// circle (or origin) the affine map (<paramref name="p0"/> … <paramref name="p5"/>) takes to path units; the focal circle
    /// (<paramref name="g"/>, <paramref name="h"/>, <paramref name="i"/>) or the angles in radians (<paramref name="g"/>,
    /// <paramref name="h"/>) go with the kinds that have them.
    /// </summary>
    private PathPaint Gradient(PathPaintKind kind, float p0, float p1, float p2, float p3, float p4, float p5, float opacity,
        ReadOnlySpan<GradientStop> stops, float m, float s, float cx, float cy, ref int stopCount,
        float g = 0, float h = 0, float i = 0)
    {
        Color last = stops[^1].Color;
        var degenerate = new PathPaint { Kind = PathPaintKind.Solid, Color = last.WithAlpha(last.A * opacity) };
        var result = new PathPaint { Color = new Color(1, 1, 1, opacity), StopStart = (uint)stopCount, StopCount = (uint)stops.Length };
        if (kind == PathPaintKind.LinearGradient)
        {
            float dx = p2 - p0, dy = p3 - p1;
            float length2 = dx * dx + dy * dy;
            if (length2 <= 1e-12f || !float.IsFinite(length2))
                return degenerate;
            float ux = dx / length2, uy = dy / length2, u0 = -(p0 * ux + p1 * uy);
            result.Kind = PathPaintKind.LinearGradient;
            result.A = ux / m;
            result.B = uy / s;
            result.C = ux * cx / m + uy * cy / s + u0;
        }
        else
        {
            float a = p0, b = p1, c = p2, d = p3, e = p4, f = p5;
            float det = a * d - b * c;
            if (MathF.Abs(det) <= 1e-12f || !float.IsFinite(det))
                return degenerate;
            float inv = 1f / det;
            float ia = d * inv, ib = -b * inv, ic = -c * inv, id = a * inv;
            float ie = -(ia * e + ic * f), iF = -(ib * e + id * f);
            if (kind == PathPaintKind.SweepGradient && !(g != h))
                return degenerate;
            result.Kind = kind;
            result.G = g;
            result.H = h;
            result.I = i;
            result.A = ia / m;
            result.B = ib / m;
            result.C = ic / s;
            result.D = id / s;
            result.E = ia * cx / m + ic * cy / s + ie;
            result.F = ib * cx / m + id * cy / s + iF;
        }

        if (_stops.Length < stopCount + stops.Length)
            Array.Resize(ref _stops, Math.Max(stopCount + stops.Length, Math.Max(16, _stops.Length * 2)));
        stops.CopyTo(_stops.AsSpan(stopCount));
        stopCount += stops.Length;
        return result;
    }

    /// <summary>
    /// An image brush as the scene takes it: the map from the picture's texels to path units inverted and composed with the map from
    /// the path's pixels to path units (see <see cref="Gradient"/>); a picture that cannot be mapped paints nothing.
    /// </summary>
    private static PathPaint ImagePaint(in PaintBrush brush, float m, float s, float cx, float cy, TextureId texture, Rect source)
    {
        AffineTransform t = brush.ImageTransform;
        float det = t.M11 * t.M22 - t.M12 * t.M21;
        if (MathF.Abs(det) <= 1e-12f || !float.IsFinite(det))
            return new PathPaint { Kind = PathPaintKind.Solid };
        float inv = 1f / det;
        float ia = t.M22 * inv, ib = -t.M12 * inv, ic = -t.M21 * inv, id = t.M11 * inv;
        float ie = -(ia * t.OffsetX + ic * t.OffsetY), iF = -(ib * t.OffsetX + id * t.OffsetY);
        return new PathPaint
        {
            Kind = PathPaintKind.Image,
            Color = new Color(1, 1, 1, brush.Opacity),
            A = ia / m,
            B = ib / m,
            C = ic / s,
            D = id / s,
            E = ia * cx / m + ic * cy / s + ie,
            F = ib * cx / m + id * cy / s + iF,
            G = (float)((int)brush.WrapX | ((int)brush.WrapY << 2)),
            H = brush.Nearest ? 1 : 0,
            I = brush.StraightAlpha ? 1 : 0,
            Texture = texture,
            Source = source,
        };
    }

    /// <summary>A colour path's triangles at a device scale: a piece per shape, tagged with the shape's index.</summary>
    private PathMesh ColorMeshOf(VectorPath path, ColorPath colors, float s, bool mirrored)
    {
        PathMesh? kept = path.Mesh;
        if (kept is not null && kept.Matches(s, mirrored, default, 0))
            return kept;

        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        for (int i = 0; i < colors.Shapes.Length; i++)
        {
            ColorPath.ColorShape shape = colors.Shapes[i];
            colors.GetShape(path, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
            Outline(triangles, verbs, coordinates, s, mirrored, default);
            triangles.EndPiece(new PathPiece(0, shape.FillRule == FillRule.EvenOdd, (uint)((shape.HasShadow ? 1 : 0) + shape.Paints.Length)), i);
        }

        // The bounds hold the shadows: a shape's moved and blurred silhouette reaches this far beyond it.
        triangles.Finish(default, colors.MaxShadowReach * s);
        kept ??= path.Mesh = new PathMesh();
        kept.Set(s, mirrored, default, 0, triangles);
        return kept;
    }

    /// <summary>
    /// Starts a layer: what is painted until <see cref="PopLayer"/> is drawn offscreen and composited
    /// back as one, at <paramref name="opacity"/>. Overlapping content inside it does not show through
    /// itself, unlike content that is each made translucent on its own.
    /// </summary>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    public void PushLayer(float opacity = 1)
    {
        if (_sink is { } sink)
        {
            var layer = new PaintLayer(hasBounds: false, default, default, opacity, default, default);
            sink.PushLayer(in layer);
            _layerDepth++;
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        _scene.PushLayer(new LayerOptions { Clip = _clip.Index, Opacity = opacity });
        _layerDepth++;
        StateChanged();
    }

    /// <summary>
    /// Starts a layer confined to a rounded rectangle and composites it at <paramref name="opacity"/>.
    /// </summary>
    /// <param name="bounds">The rectangle the result is confined to, relative to the painting node.</param>
    /// <param name="cornerRadii">Its corner radii; the edge is anti-aliased.</param>
    /// <param name="opacity">The opacity of the whole group, from 0 to 1.</param>
    public void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity = 1)
    {
        if (_sink is { } sink)
        {
            var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default);
            sink.PushLayer(in layer);
            _layerDepth++;
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        Rect snapped = SnapRect(bounds);
        _scene.PushLayer(new LayerOptions
        {
            Clip = _clip.Index,
            Opacity = opacity,
            HasShape = true,
            Shape = new ClipRect { Bounds = snapped, CornerRadii = cornerRadii.Scale(Scale * _k).Clamp(snapped.Width, snapped.Height) },
        });
        _layerDepth++;
        StateChanged();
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

        if (_sink is { } sink)
        {
            var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default, mode);
            sink.PushLayer(in layer);
            _layerDepth++;
            return;
        }

        if (mode == BlendMode.PlusLighter)
        {
            PushLayer(bounds, cornerRadii, LayerOperator.Plus, opacity);
            return;
        }

        if (!SceneRendering.IsSupported || !Supports(BlendModes.Shader))
        {
            PushLayer(bounds, cornerRadii, opacity);
            return;
        }

        PushLayer(bounds, cornerRadii, BlendModes.Passes,
            BlendModes.Parameters.AsSpan((int)mode, 1), opacity);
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

        if (_sink is { } sink)
        {
            var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, default, default,
                BlendMode.Normal, op);
            sink.PushLayer(in layer);
            _layerDepth++;
            return;
        }

        if (!SceneRendering.IsSupported || !Supports(LayerOperators.Shader))
        {
            PushLayer(bounds, cornerRadii, opacity);
            return;
        }

        PushLayer(bounds, cornerRadii, LayerOperators.Passes,
            LayerOperators.Parameters.AsSpan((int)op, 1), opacity);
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
        if (_sink is { } sink)
        {
            if (passes.IsEmpty || passes.Length > EffectPass.MaxPasses)
                throw new ArgumentException("Effect chains require between 1 and EffectPass.MaxPasses passes.", nameof(passes));
            EffectPass.ValidateChain(passes, parameters);
            var layer = new PaintLayer(hasBounds: true, bounds.Offset(_ix, _iy), cornerRadii, opacity, passes, parameters);
            sink.PushLayer(in layer);
            _layerDepth++;
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        float scale = Scale * _k;
        uint effect = _scene.AddLayerEffect(passes, parameters, scale);
        Rect snapped = SnapRect(bounds);
        _scene.PushLayer(new LayerOptions
        {
            Clip = _clip.Index,
            Opacity = opacity,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = snapped, CornerRadii = cornerRadii.Scale(scale).Clamp(snapped.Width, snapped.Height) },
        });
        _layerDepth++;
        StateChanged();
    }

    /// <summary>
    /// Ends the innermost open layer, started by <see cref="PushLayer(float)"/> or
    /// <see cref="PushLayer(Rect, CornerRadii, float)"/>, and composites it.
    /// </summary>
    /// <exception cref="InvalidOperationException">No layer is open.</exception>
    public void PopLayer()
    {
        if (_layerDepth == 0)
            throw new InvalidOperationException("No layer is open.");
        _layerDepth--;
        if (_sink is { } sink)
        {
            sink.PopLayer();
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        StateChanged();
        _scene.PopLayer();
    }

    /// <summary>Moves the origin by an amount in logical pixels.</summary>
    internal void Translate(float dx, float dy)
    {
        _x += dx * _k;
        _y += dy * _k;
        if (_sink is not null)
        {
            _ix += dx * _k;
            _iy += dy * _k;
            return;
        }

        if (!SceneRendering.IsSupported)
            return;
        Advance(dx * _k * Scale, ref _ix, ref _fx);
        Advance(dy * _k * Scale, ref _iy, ref _fy);
        StateChanged();
    }

    /// <summary>Moves into a node at a position, returning the state to go back to with <see cref="PopTransform"/>.</summary>
    internal TransformState Enter(Point position)
    {
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        Translate(position.X, position.Y);
        return saved;
    }

    /// <summary>Adds a distance in device pixels to an origin kept as whole pixels and a fraction (see <see cref="_ix"/>).</summary>
    /// <remarks>
    /// A distance within float error of a whole number of pixels (a layout position, which lies on the device pixel grid
    /// but is inexact in floats at a fractional scale: <c>27 / 1.25 * 1.25</c>) is that whole number, and a fraction
    /// within float error of 0 or 1 is 0: otherwise a fraction of 0.99999 carried down a tree would round an edge meant to
    /// be at a half pixel one way at one place and the other way at another.
    /// </remarks>
    private static void Advance(float distance, ref float whole, ref float fraction)
    {
        float nearest = MathF.Round(distance);
        if (MathF.Abs(distance - nearest) <= PixelGrid.Tolerance(distance))
            distance = nearest;
        float w = MathF.Floor(distance);
        float f = fraction + (distance - w);
        float carry = MathF.Floor(f);
        f -= carry;
        if (f >= 1 - PixelGrid.Tolerance(1) || (f > 0 && f <= PixelGrid.Tolerance(1)))
        {
            carry += MathF.Round(f);
            f = 0;
        }

        fraction = f;
        whole += w + carry;
    }

    /// <summary>A device x coordinate <paramref name="offset"/> device pixels from the origin, without the origin's whole pixels.</summary>
    private float LocalX(float offset) => _fx + offset;

    /// <summary>A device y coordinate <paramref name="offset"/> device pixels from the origin, without the origin's whole pixels.</summary>
    private float LocalY(float offset) => _fy + offset;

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
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (_sink is { } sink)
        {
            if (translateX != 0 || translateY != 0 || scale != 1)
            {
                sink.PushTransform(new PaintTransform(
                    new Point(translateX, translateY),
                    scale,
                    new Point(pivotX + _ix, pivotY + _iy)));
                return new TransformState(saved.X, saved.Y, saved.K, saved.Ix, saved.Fx, saved.Iy, saved.Fy, saved.Subpixel, default, default, pushed: true);
            }

            return saved;
        }

        if (!SceneRendering.IsSupported)
            return saved;

        Translate(translateX + pivotX * (1 - scale), translateY + pivotY * (1 - scale));
        _k *= scale;
        _subpixel = _subpixel || subpixel || MathF.Abs(scale - 1f) > 1e-5f;
        StateChanged();
        return saved;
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
        if (_sink is { } sink)
        {
            var savedSink = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
            if ((shownTranslateX != 0 || shownTranslateY != 0 || shownScale != 1) && float.IsFinite(shownScale) && shownScale > 0)
            {
                sink.PushTransform(new PaintTransform(
                    new Point(shownTranslateX, shownTranslateY),
                    shownScale,
                    new Point(pivotX + _ix, pivotY + _iy)));
                return new TransformState(savedSink.X, savedSink.Y, savedSink.K, savedSink.Ix, savedSink.Fx, savedSink.Iy, savedSink.Fy, savedSink.Subpixel, default, default, pushed: true);
            }

            return savedSink;
        }

        if (!SceneRendering.IsSupported)
            return new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);

        // Where the node's origin is and how large a logical pixel is before the transform, in the coordinates painted in.
        float s = Scale * _k;
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel, _clip, _transform, pushed: false);
        var record = new TransformRecord { Ix = _ix, Fx = _fx, Iy = _iy, Fy = _fy };
        Translate(translateX + pivotX * (1 - scale), translateY + pivotY * (1 - scale));
        _k *= scale;
        _subpixel = _subpixel || MathF.Abs(scale - 1f) > 1e-5f;

        // From what is painted to what is shown, in the coordinates around: x = O + s·(t + p + k·(q − p)) for a node point q,
        // painted with (t, k) and shown with (t', k'); so shown = O + f·(painted − O) + s·(t' + p) − f·s·(t + p), f = k'/k.
        float f = shownScale / scale;
        record.M11 = record.M22 = f;
        record.ShiftX = s * (shownTranslateX + pivotX) - f * s * (translateX + pivotX);
        record.ShiftY = s * (shownTranslateY + pivotY) - f * s * (translateY + pivotY);
        if (!record.Relative.IsIdentity && f > 0 && float.IsFinite(f))
        {
            PushSceneTransform(record);
            saved = new TransformState(saved.X, saved.Y, saved.K, saved.Ix, saved.Fx, saved.Iy, saved.Fy, saved.Subpixel, saved.Clip, saved.Transform, pushed: true);
        }

        StateChanged();
        return saved;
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
    public TransformState PushTransform(in AffineTransform painted, in AffineTransform shown)
    {
        if (IsScaleTranslate(painted) && IsScaleTranslate(shown))
        {
            if (painted == shown)
                return PushTransform(painted.OffsetX, painted.OffsetY, painted.M11, 0, 0);
            return PushTransform(painted.OffsetX, painted.OffsetY, painted.M11, 0, 0, shown.OffsetX, shown.OffsetY, shown.M11);
        }

        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (_sink is { } sink)
        {
            if (!shown.IsIdentity && shown.IsInvertible)
            {
                // In the node's coordinates: the map about the current origin.
                var m = new AffineTransform(shown.M11, shown.M12, shown.M21, shown.M22,
                    _ix + shown.OffsetX - (shown.M11 * _ix) - (shown.M21 * _iy),
                    _iy + shown.OffsetY - (shown.M12 * _ix) - (shown.M22 * _iy));
                sink.PushTransform(new PaintTransform(m));
                return new TransformState(saved.X, saved.Y, saved.K, saved.Ix, saved.Fx, saved.Iy, saved.Fy, saved.Subpixel, default, default, pushed: true);
            }

            return saved;
        }

        if (!SceneRendering.IsSupported || !shown.IsInvertible || !painted.IsInvertible)
            return saved;

        // Painted upright at sigma times the current scale, about the node's origin O; shown through the map R from what is
        // painted to the coordinates around: a node point q is painted at O + s·sigma·q and shown at O + s·M(q), so
        // R(y) = O + (L / sigma)(y − O) + s·m for the shown map M(q) = L·q + m.
        float sigma = PaintedScaleOf(painted);
        if (!(sigma > 0) || !float.IsFinite(sigma))
            return saved;
        float s = Scale * _k;
        saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel, _clip, _transform, pushed: false);
        var record = new TransformRecord
        {
            M11 = shown.M11 / sigma, M12 = shown.M12 / sigma, M21 = shown.M21 / sigma, M22 = shown.M22 / sigma,
            Ix = _ix, Fx = _fx, Iy = _iy, Fy = _fy, ShiftX = s * shown.OffsetX, ShiftY = s * shown.OffsetY,
        };
        _k *= sigma;
        _subpixel = true;
        if (!record.Relative.IsIdentity)
        {
            PushSceneTransform(record);
            saved = new TransformState(saved.X, saved.Y, saved.K, saved.Ix, saved.Fx, saved.Iy, saved.Fy, saved.Subpixel, saved.Clip, saved.Transform, pushed: true);
        }

        StateChanged();
        return saved;
    }

    /// <summary>
    /// The scale what is drawn through a map is painted at, upright: the map's largest scale, twice that when the map turns
    /// or skews what it draws (its pixels are then resampled, and twice as many keep it sharp).
    /// </summary>
    internal static float PaintedScaleOf(in AffineTransform painted) => painted.MaxScale * (painted.IsRectilinear ? 1 : 2);

    private static bool IsScaleTranslate(in AffineTransform t) => t.M12 == 0 && t.M21 == 0 && t.M11 == t.M22 && t.M11 > 0 && float.IsFinite(t.M11);

    /// <summary>
    /// Records a transform of the scene's for the next node's range: the record's map takes what is painted from now on
    /// to the coordinates painted in so far. The clip entry the range's primitives reference is the current one with the
    /// composed transform.
    /// </summary>
    private void PushSceneTransform(in TransformRecord record)
    {
        if (_patching)
            _patchTransform = true; // A patched frame writes ranges in place; this one's transform lies outside them.
        DrawTransform relative = record.Relative;
        _transform = _transform.After(relative);
        ClipRect entry = _scene.Clips[(int)_clip.Index];
        entry.Transform = _transform;
        uint index = _scene.AddUnpushedClip(entry);
        _clip = new ClipState { Bounds = _clip.Bounds == Unbounded ? Unbounded : relative.Unmap(_clip.Bounds), Index = index };
        _scene.PushTransform(record);
        _transformDepth++;
    }

    /// <summary>Pushes a transform a replayed range recorded, as <see cref="PushSceneTransform"/> pushed it.</summary>
    private void PushReplayedTransform(in TransformRecord record)
    {
        if (_replayTransformDepth == _replayTransforms.Length)
            Array.Resize(ref _replayTransforms, Math.Max(4, _replayTransforms.Length * 2));
        _replayTransforms[_replayTransformDepth++] = (_transform, _clip);
        PushSceneTransform(record);
    }

    /// <summary>Ends what <see cref="PushReplayedTransform"/> started.</summary>
    private void PopReplayedTransform()
    {
        (_transform, _clip) = _replayTransforms[--_replayTransformDepth];
        _transformDepth--;
        _scene.PopTransform();
    }

    private (DrawTransform Transform, ClipState Clip)[] _replayTransforms = [];
    private int _replayTransformDepth;

    /// <summary>Restores the transform saved by <see cref="PushTransform(float, float, float, float, float, bool)"/>.</summary>
    public void PopTransform(in TransformState saved)
    {
        _x = saved.X;
        _y = saved.Y;
        _k = saved.K;
        _ix = saved.Ix;
        _fx = saved.Fx;
        _iy = saved.Iy;
        _fy = saved.Fy;
        _subpixel = saved.Subpixel;
        if (_sink is { } sink)
        {
            if (saved.Pushed)
                sink.PopTransform();
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        if (saved.Pushed)
        {
            _clip = saved.Clip;
            _transform = saved.Transform;
            _transformDepth--;
            _scene.PopTransform();
        }

        StateChanged();
    }

    /// <summary>Enables or disables subpixel quad emission without integer snapping, returning the previous flag.</summary>
    public bool PushSubpixel(bool subpixel)
    {
        bool previous = _subpixel;
        _subpixel = _subpixel || subpixel;
        if (SceneRendering.IsSupported && _sink is null)
            StateChanged();
        return previous;
    }

    /// <summary>Restores the subpixel emission flag returned by <see cref="PushSubpixel"/>.</summary>
    public void PopSubpixel(bool previous)
    {
        _subpixel = previous;
        if (SceneRendering.IsSupported && _sink is null)
            StateChanged();
    }

    /// <summary>
    /// Translates vertically so that <paramref name="logicalHeight"/>'s logical centre aligns with the snapped
    /// vertical centre of a <see cref="SnapRect"/> of that height at the current origin, and optionally enables
    /// subpixel quad emission. Undo with <see cref="PopTransform"/>.
    /// </summary>
    public TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel)
    {
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (!SceneRendering.IsSupported || _sink is not null)
            return saved;
        float s = Scale * _k;
        float rawTop = _fy;
        float rawBottom = _fy + (logicalHeight * s);
        float snappedCenter = (Snap(rawTop) + Snap(rawBottom)) * 0.5f;
        float rawCenter = (rawTop + rawBottom) * 0.5f;
        float deltaDeviceY = snappedCenter - rawCenter;
        if (deltaDeviceY != 0f)
        {
            _y += deltaDeviceY / Scale;
            Advance(deltaDeviceY, ref _iy, ref _fy);
        }

        _subpixel = _subpixel || subpixel;
        StateChanged();
        return saved;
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
        if (_sink is { } sink)
        {
            if (bounds.IsEmpty)
                return false;
            sink.PushClip(bounds.Offset(_ix, _iy), cornerRadii);
            _clipDepth++;
            return true;
        }

        if (!SceneRendering.IsSupported)
            return false;

        Rect snapped = SnapRect(bounds);
        Rect device = snapped.Intersect(_clip.Bounds);
        if (device.IsEmpty)
        {
            // What the caller skips is missing from the record of every node around it.
            _incomplete++;
            _scene.NoteVanished();
            return false;
        }

        // A clip inside a rounded one keeps its own corners and those of the clip around it (ClipEntry).
        CornerRadii radii = cornerRadii.Scale(Scale * _k).Clamp(snapped.Width, snapped.Height);
        PushDeviceClip(new ClipRect { Bounds = snapped, CornerRadii = radii }, device);
        return true;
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
        return PushClipPath(path, origin, scale, snap);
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
        if (!SceneRendering.IsSupported && _sink is null)
            return false;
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
                return builder is not null && PushClipPath(builder, outline.Origin, outline.Scale, snap);
            default:
                return MarkClipVanished();
        }
    }

    private bool PushClipPath(VectorPath path, Point origin, float scale, float mirrorAxis, bool snap)
    {
        if (path.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return MarkClipVanished();

        if (_sink is { } sink)
        {
            bool layered = path.HasLayers || path.IsColor;
            if (layered && PaintPath.CountLayers(path) == 0)
                return MarkClipVanished();
            var paintPath = new PaintPath(
                layered ? null : path,
                path.Commands,
                path.Coordinates,
                path.FillRule,
                new Point(origin.X + _ix, origin.Y + _iy),
                scale,
                mirrorAxis,
                layered ? path : null);
            sink.PushClip(in paintPath);
            _clipDepth++;
            return true;
        }

        if (!SceneRendering.IsSupported)
            return false;

        PathOrigin(origin, scale, mirrorAxis, snap, out float s, out float ox, out float oy);
        bool mirrored = !float.IsNaN(mirrorAxis);
        if (!path.IsColor && !path.HasLayers)
        {
            PathMesh mesh = MeshOf(path, s, mirrored, default);
            return PushMaskLayer(mesh.Bounds, ox, oy, mesh.Pieces, mesh.Points);
        }

        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        if (path.ColorData is ColorPath colors)
        {
            for (int i = 0; i < colors.Shapes.Length; i++)
            {
                ColorPath.ColorShape shape = colors.Shapes[i];
                colors.GetShape(path, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
                Outline(triangles, verbs, coordinates, s, mirrored, default);
                triangles.EndPiece(shape.FillRule == FillRule.EvenOdd, 1f);
            }
        }
        else
        {
            bool evenOdd = path.FillRule == FillRule.EvenOdd;
            for (int i = 0; i < path.LayerCount; i++)
            {
                path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
                if (alpha == 0)
                    continue;
                Outline(triangles, verbs, coordinates, s, mirrored, default);
                triangles.EndPiece(evenOdd, 1f);
            }
        }

        triangles.Finish();
        return PushMaskLayer(triangles.Bounds, ox, oy, triangles.Pieces, triangles.Points);
    }

    private bool PushClipPath(PathBuilder path, Point origin, float scale, bool snap)
    {
        if (path.Commands.IsEmpty || !(scale > 0) || !float.IsFinite(scale))
            return MarkClipVanished();

        if (_sink is { } sink)
        {
            var paintPath = new PaintPath(
                null,
                path.Commands,
                path.Coordinates,
                path.FillRule,
                new Point(origin.X + _ix, origin.Y + _iy),
                scale,
                float.NaN);
            sink.PushClip(in paintPath);
            _clipDepth++;
            return true;
        }

        if (!SceneRendering.IsSupported)
            return false;

        PathOrigin(origin, scale, float.NaN, snap, out float s, out float ox, out float oy);
        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        Outline(triangles, path.Commands, path.Coordinates, s, mirrored: false, default);
        triangles.EndPiece(path.FillRule == FillRule.EvenOdd, 1f);
        triangles.Finish();
        return PushMaskLayer(triangles.Bounds, ox, oy, triangles.Pieces, triangles.Points);
    }

    private bool PushMaskLayer(Rect meshBounds, float ox, float oy, ReadOnlySpan<PathPiece> pieces, ReadOnlySpan<Point> points)
    {
        if (pieces.IsEmpty || points.IsEmpty)
            return MarkClipVanished();

        var maskBounds = new Rect(Quantize(ox + meshBounds.X), Quantize(oy + meshBounds.Y), meshBounds.Width, meshBounds.Height);
        float left = MathF.Floor(maskBounds.X), top = MathF.Floor(maskBounds.Y);
        var maskCover = new Rect(left, top, MathF.Ceiling(maskBounds.Right) - left, MathF.Ceiling(maskBounds.Bottom) - top);
        Rect visible = maskCover.Intersect(_clip.Bounds);
        if (visible.IsEmpty)
            return MarkClipVanished();

        uint mask = _scene.AddLayerMask(maskBounds, pieces, points);
        _scene.PushLayer(new LayerOptions { Clip = _clip.Index, Opacity = 1, Mask = mask });
        _layerDepth++;
        PushDeviceClip(new ClipRect { Bounds = maskCover }, visible, hasLayer: true);
        return true;
    }

    private bool MarkClipVanished()
    {
        if (_sink is null && SceneRendering.IsSupported)
        {
            _incomplete++;
            _scene.NoteVanished();
        }

        return false;
    }

    /// <summary>Ends what the last <see cref="PushClip(Rect, CornerRadii)"/> or path clip overload that returned <see langword="true"/> confined.</summary>
    public void PopClip()
    {
        if (_clipDepth == 0)
            throw new InvalidOperationException("No clip is open.");

        if (_sink is { } sink)
        {
            _clipDepth--;
            sink.PopClip();
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        bool hadLayer = _clip.HasLayer;
        _clip = _clips[--_clipDepth];
        StateChanged();
        _scene.PopClip();
        if (hadLayer)
        {
            _layerDepth--;
            _scene.PopLayer();
        }
    }

    /// <summary>Whether this context paints into an <see cref="IPaintSink"/>, which takes the text glyphs stand for.</summary>
    internal bool PaintsIntoSink => _sink is not null;

    /// <summary>Places a platform native text field in the current node's paint order when painting into a sink.</summary>
    internal void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (_sink is { } sink)
            sink.PlaceTextField(field, bounds.Offset(_ix, _iy));
    }

    /// <summary>
    /// Pushes a clip given in the coordinates painted in: <paramref name="uncut"/> goes into the record, and
    /// <paramref name="visible"/> (its intersection with the clip around it) into the clip table, in the target's pixels.
    /// </summary>
    private void PushDeviceClip(in ClipRect uncut, Rect visible, bool hasLayer = false)
    {
        if (_clipDepth == _clips.Length)
            Array.Resize(ref _clips, _clips.Length * 2);
        _clips[_clipDepth++] = _clip;
        _clipPushes++;
        ClipRect entry = ClipEntry(uncut, visible, hasLayer);
        uint index = _scene.PushClip(uncut, entry);
        _clip = new ClipState { Bounds = visible, Index = index, HasLayer = hasLayer };
        StateChanged();
    }

    /// <summary>
    /// The clip entry for a clip pushed in the coordinates painted in: <paramref name="visible"/> (the clip cut by the box
    /// of the clip around it) with the clip's radii, under the current transform.
    /// </summary>
    /// <remarks>
    /// Where the transform keeps rectangles axis-aligned (and corners round, for a rounded clip) the clip is a rectangle of
    /// the target's, cut by the box of the clip around it if that is one too, and chained to it where it reaches that
    /// clip's rounded corners. Otherwise it is a shape in the frame painted in, cut by the clip around it if that is in
    /// the same frame, and chained to it if not. A chain is as long as the clips nested in different frames; every
    /// renderer follows it to its end. A clip that only opens a mask layer (whose mask confines what it draws) leaves its
    /// shape to the mask.
    /// </remarks>
    private ClipRect ClipEntry(in ClipRect uncut, Rect visible, bool hasLayer)
    {
        ClipRect around = _scene.Clips[(int)_clip.Index];
        CornerRadii radii = uncut.CornerRadii;
        bool rounded = radii.TopLeft != 0 || radii.TopRight != 0 || radii.BottomRight != 0 || radii.BottomLeft != 0;
        if (_transformDepth == 0)
            return Nested(new ClipRect { Bounds = visible, CornerRadii = radii, Transform = _transform }, uncut.Bounds, around);

        if (_transform.IsRectilinearSimilarity || (_transform.IsRectilinear && !rounded))
        {
            Rect box = _transform.Map(visible);
            var entry = new ClipRect { Bounds = box, CornerRadii = Scene.MapRadii(radii, _transform), Transform = _transform };
            if (around.Frame.IsIdentity)
            {
                entry = Nested(entry, _transform.Map(uncut.Bounds), around);
            }
            else
            {
                entry.Bounds = box.Intersect(around.Bounds);
                entry.Shape = box;
                entry.Outer = _clip.Index;
            }

            return entry;
        }

        DrawTransform frame = _transform.Inverse();
        if (hasLayer)
        {
            // A box only for culling, under a mask that confines what is drawn: the clip around it, cut by the box.
            around.Bounds = _transform.Map(visible).Intersect(around.Bounds);
            around.Transform = _transform;
            return around;
        }

        if (!around.Frame.IsIdentity && around.Frame == frame)
        {
            // In the frame of the clip around it: a plain clip and the one around intersect there. A rounded clip the one
            // around cuts keeps its own shape, which that entry then cuts; and one that reaches the rounded corners of the
            // one around chains to it.
            Rect shape = around.Shape.Intersect(visible);
            bool cut = rounded && shape != uncut.Bounds;
            return new ClipRect
            {
                Bounds = _transform.Map(shape).Intersect(around.Bounds),
                CornerRadii = radii,
                Transform = _transform,
                Shape = cut ? uncut.Bounds : shape,
                Frame = frame,
                Outer = cut || ReachesRoundedCorner(shape, around) ? _clip.Index : around.Outer,
            };
        }

        return new ClipRect
        {
            Bounds = _transform.Map(visible).Intersect(around.Bounds),
            CornerRadii = radii,
            Transform = _transform,
            Shape = visible,
            Frame = frame,
            Outer = _clip.Index,
        };
    }

    /// <summary>
    /// An entry of the target's axes (<paramref name="entry"/>, whose box is the clip cut by the box around it) inside
    /// another of them: rounded, it keeps its own shape (<paramref name="shape"/>) where the box around cut it, so that its
    /// radii stay at its own corners; and it chains to the entry around it where its box reaches one of that entry's
    /// rounded corners, which the box alone would square off. Elsewhere the entry around adds nothing the box does not,
    /// and the chain goes on from that entry's own outer.
    /// </summary>
    private ClipRect Nested(ClipRect entry, Rect shape, in ClipRect around)
    {
        if (HasRadii(entry.CornerRadii) && entry.Bounds != shape)
            entry.Shape = shape;
        entry.Outer = ReachesRoundedCorner(entry.Bounds, around) ? _clip.Index : around.Outer;
        return entry;
    }

    private static bool ReachesRoundedCorner(Rect box, in ClipRect around)
    {
        CornerRadii r = around.CornerRadii;
        if (!HasRadii(r))
            return false;
        Rect s = around.Shape.IsEmpty ? around.Bounds : around.Shape;
        return Overlaps(box, new Rect(s.X, s.Y, r.TopLeft, r.TopLeft)) ||
            Overlaps(box, new Rect(s.Right - r.TopRight, s.Y, r.TopRight, r.TopRight)) ||
            Overlaps(box, new Rect(s.Right - r.BottomRight, s.Bottom - r.BottomRight, r.BottomRight, r.BottomRight)) ||
            Overlaps(box, new Rect(s.X, s.Bottom - r.BottomLeft, r.BottomLeft, r.BottomLeft));
    }

    private static bool HasRadii(in CornerRadii r) => r.TopLeft != 0 || r.TopRight != 0 || r.BottomRight != 0 || r.BottomLeft != 0;

    private static bool Overlaps(Rect a, Rect b) =>
        b.Width > 0 && b.Height > 0 && a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    // ---- Retained paint ----

    /// <summary>
    /// Replays a clean node's range from the previous frame, if it has one that still applies here.
    /// The origin must already be translated to the node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="record">The node's record.</param>
    /// <param name="position">The node's position in its parent.</param>
    /// <returns>Whether the range was replayed; if not, the caller paints the node with <see cref="BeginRecord"/>.</returns>
    internal bool TryReplay(Node node, ref PaintRecord record, Point position)
    {
        if (_sink is { } sink)
        {
            if (!_sinkReuse)
                return false;
            var origin = new Point(_ix, _iy);
            if (!sink.RetainNode(node, origin))
            {
                record.Version = 0; // Not held: it is begun next as new to the sink, and so is everything inside it.
                return false;
            }

            record.ParentVersion = _sinkVersion; // Held by what encloses it now, with everything it held.
            ReplayedNodes++;
            return true;
        }

        if (!SceneRendering.IsSupported)
            return false;

        Scene? previous = _previous;
        if (previous is null || record.Version == 0 || record.K != _k)
            return false; // A range is recorded at one painted scale.
        ref Frame parent = ref _frames[_frameDepth - 1];
        if (parent.OldStart < 0 || record.ParentVersion != parent.OldVersion)
            return false;

        // The node may have moved, with its parent or on its own (a scroll offset is a move of the content). A move
        // that keeps the fraction of its device origin is a move by whole device pixels, and everything in its subtree
        // would paint exactly as before, moved by as many pixels; anything else repaints.
        if (_fx != record.Fx || _fy != record.Fy)
            return false;
        float rx = _ix - (parent.OldIx + record.RelIx);
        float ry = _iy - (parent.OldIy + record.RelIy);

        // A range left out because nothing of it could be seen stays out while its box still misses the clip.
        if (record.Dropped)
        {
            Rect now = record.DroppedBox.Offset(_ix, _iy);
            if (now.Intersects(_clip.Bounds))
                return false;
            _scene.AddDropped(now);
            Skipped(ref record, parent, position);
            record.Clip = _clip.Bounds;
            _incomplete++;
            DroppedNodes++;
            return true;
        }

        // A range that misses a clipped-away subtree is only valid under the very same clip and surface.
        if (record.Incomplete && (_surfaceChanged || rx != 0 || ry != 0 || record.Clip != _clip.Bounds))
            return false;

        int start = parent.OldStart + record.Start;
        if (start < 0 || start + record.Count > previous.OpCount)
            return false;

        // Far out, adding whole pixels to what was recorded no longer gives exactly what painting there gives.
        if ((rx != 0 || ry != 0) && !Scene.MovesExactly(previous, start, record.Count, rx, ry))
            return false;

        // A clipped subtree in the range that the current clip would leave with nothing visible is skipped when painted
        // (PushClip), so replaying it would not give the same scene: paint the node instead.
        // Likewise a range inside it that, where it is now, painting would leave out because nothing of it can be seen.
        bool changed = rx != 0 || ry != 0 || record.Clip != _clip.Bounds;
        if ((record.HasClips || changed) && ClipsVanish(previous, start, record.Count, rx, ry, changed))
            return false;

        // A range nothing of which can be seen here is left out, as painting it would leave it out (EndRecord).
        if (Scene.SummaryBounds(previous, start, record.Count, rx, ry) is { IsEmpty: false } box && !box.Intersects(_clip.Bounds))
        {
            _scene.AddDropped(box);
            Skipped(ref record, parent, position);
            Drop(ref record, box);
            return true;
        }

        int newStart = _scene.OpCount;
        _scene.BeginSpace(replayed: true);
        Replay(previous, start, record.Count, rx, ry);
        _scene.EndSpace();
        record.Start = newStart - parent.NewStart;
        record.ParentVersion = parent.NewVersion;
        record.Position = position;
        record.RelIx = _ix - parent.NewIx;
        record.RelIy = _iy - parent.NewIy;
        if (record.Incomplete)
            _incomplete++;
        ReplayedNodes++;
        ReplayedOps += record.Count;
        return true;
    }

    /// <summary>Brings a record up to date for a range that adds nothing to this frame.</summary>
    private void Skipped(ref PaintRecord record, in Frame parent, Point position)
    {
        record.Start = _scene.OpCount - parent.NewStart;
        record.ParentVersion = parent.NewVersion;
        record.Position = position;
        record.RelIx = _ix - parent.NewIx;
        record.RelIy = _iy - parent.NewIy;
        ReplayedNodes++;
    }

    /// <summary>The number of nodes whose range was left out of the last frame because nothing of it could be seen.</summary>
    internal int DroppedNodes { get; private set; }

    /// <summary>Starts recording a node that paints afresh. The origin must already be translated to the node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="record">The node's record.</param>
    /// <param name="position">The node's position in its parent.</param>
    /// <param name="anew">
    /// Whether the node's own paint may differ from its last painting; <see langword="false"/> when it is painted only
    /// because something inside it changed (see <see cref="IPaintSink.BeginNode"/>).
    /// </param>
    internal void BeginRecord(Node node, ref PaintRecord record, Point position, bool anew)
    {
        if (_sink is { } sink)
        {
            var origin = new Point(_ix, _iy);
            if (_nodeOriginDepth == _nodeOrigins.Length)
                Array.Resize(ref _nodeOrigins, _nodeOrigins.Length * 2);
            _nodeOrigins[_nodeOriginDepth++] = new SinkEnclosing
            {
                Origin = origin, Node = _sinkNode, Version = _sinkVersion, Held = _sinkHeld, LastVersion = _sinkLastVersion,
            };
            _ix = _iy = 0;
            bool held = BeginSinkNode(node, ref record);
            sink.BeginNode(node, origin, node.Size, anew || !held);
            PaintedNodes++;
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        ref Frame parent = ref _frames[_frameDepth - 1];
        var frame = new Frame
        {
            OldStart = -1,
            NewStart = _scene.OpCount,
            NewVersion = ++_versions,
            NewIx = _ix,
            NewIy = _iy,
            Incomplete = _incomplete,
            ClipPushes = _clipPushes,
            Node = node,
        };

        if (_previous is not null && record.Version != 0 && !record.Dropped && parent.OldStart >= 0 && record.ParentVersion == parent.OldVersion)
        {
            frame.OldStart = parent.OldStart + record.Start;
            frame.OldVersion = record.Version;
            frame.OldIx = parent.OldIx + record.RelIx;
            frame.OldIy = parent.OldIy + record.RelIy;
        }

        record.Version = frame.NewVersion;
        record.ParentVersion = parent.NewVersion;
        record.Start = frame.NewStart - parent.NewStart;
        record.Position = position;
        record.RelIx = _ix - parent.NewIx;
        record.RelIy = _iy - parent.NewIy;
        record.Fx = _fx;
        record.Fy = _fy;
        record.K = _k;
        record.Clip = _clip.Bounds;

        if (_frameDepth == _frames.Length)
            Array.Resize(ref _frames, _frames.Length * 2);
        _frames[_frameDepth++] = frame;
        StateChanged();
        _scene.BeginSpace(replayed: false);
        PaintedNodes++;
    }

    /// <summary>Ends the recording started by <see cref="BeginRecord"/>.</summary>
    internal void EndRecord(ref PaintRecord record)
    {
        if (_sink is { } sink)
        {
            EndSinkNode();
            ref SinkEnclosing outer = ref _nodeOrigins[--_nodeOriginDepth];
            _ix = outer.Origin.X;
            _iy = outer.Origin.Y;
            _sinkNode = outer.Node;
            _sinkVersion = outer.Version;
            _sinkHeld = outer.Held;
            _sinkLastVersion = outer.LastVersion;
            outer = default;
            sink.EndNode();
            return;
        }

        if (!SceneRendering.IsSupported)
            return;

        ref Frame frame = ref _frames[--_frameDepth];
        frame.Node = null;
        StateChanged();
        Rect box = _scene.SpaceBounds();
        if (!box.IsEmpty && !box.Intersects(_clip.Bounds) && !_scene.SpaceMustStay)
        {
            // Nothing of it can be seen: its range is taken out again, as a replay of it would be (TryReplay).
            _scene.DropSpace();
            _scene.AddDropped(box);
            Drop(ref record, box);
            return;
        }

        _scene.EndSpace();
        record.Dropped = false;
        record.Count = _scene.OpCount - frame.NewStart;
        record.Incomplete = _incomplete != frame.Incomplete;
        record.HasClips = _clipPushes != frame.ClipPushes;
    }

    /// <summary>
    /// Records that a node's range was left out of the scene because <paramref name="box"/>, the bounding box of what it
    /// places, misses the clip around it. Its ancestors' ranges are then incomplete: they replay only unmoved and under the
    /// same clip.
    /// </summary>
    private void Drop(ref PaintRecord record, Rect box)
    {
        record.Dropped = true;
        record.DroppedBox = box.Offset(-_ix, -_iy);
        record.Count = 0;
        record.Incomplete = true;
        record.HasClips = false;
        record.Clip = _clip.Bounds;
        _incomplete++;
        DroppedNodes++;
    }

    /// <summary>Whether replaying a range, moved, would push a clip with nothing visible in it.</summary>
    /// <remarks>
    /// With <paramref name="ranges"/>, also whether a node's range inside it (not the range itself, its last operation)
    /// would be left out, its bounds missing the clip around it there (EndRecord).
    /// </remarks>
    private bool ClipsVanish(Scene source, int start, int count, float dx, float dy, bool ranges)
    {
        if (_vanish.Length < 8)
            _vanish = new Rect[8];
        int depth = 0;
        Rect current = _clip.Bounds;
        for (int i = start; i < start + count; i++)
        {
            uint op = source.OpAt(i);
            int kind = Scene.KindOf(op);
            if (kind == Scene.OpClipPush)
            {
                Rect bounds = source.RecordedClip(op).Bounds.Offset(dx, dy).Intersect(current);
                if (bounds.IsEmpty)
                    return true;
                if (depth == _vanish.Length)
                    Array.Resize(ref _vanish, depth * 2);
                _vanish[depth++] = current;
                current = bounds;
            }
            else if (kind == Scene.OpTransformPush)
            {
                // What follows is in the coordinates painted under the transform, as the clips it pushes are.
                if (depth == _vanish.Length)
                    Array.Resize(ref _vanish, depth * 2);
                _vanish[depth++] = current;
                if (current != Unbounded)
                    current = source.RecordedTransform(op).Moved(dx, dy).Relative.Unmap(current);
            }
            else if ((kind == Scene.OpClipPop || kind == Scene.OpTransformPop) && depth > 0)
            {
                current = _vanish[--depth];
            }
            else if (ranges && kind == Scene.OpSpaceEnd && i < start + count - 1 &&
                Scene.SummaryBounds(source, i, 1, dx, dy) is { IsEmpty: false } box && !box.Intersects(current))
            {
                return true;
            }
        }

        return false;
    }

    private Rect[] _vanish = [];

    /// <summary>
    /// Re-adds a range of another scene's record: primitives through draw-order assignment, moved by whole
    /// device pixels and referencing the current clip; clips intersected again with the clips around them;
    /// layers pushed and popped again. The result is what painting the same nodes here would produce.
    /// </summary>
    private void Replay(Scene source, int start, int count, float dx, float dy)
    {
        bool moved = dx != 0 || dy != 0;
        Scene scene = _scene;
        int depth = 0; // Layers opened inside the range: what they hold keeps its own orders.
        for (int i = start; i < start + count; i++)
        {
            uint op = source.OpAt(i);
            switch (Scene.KindOf(op))
            {
                case (int)PrimitiveKind.Quad:
                {
                    Quad quad = source.RecordedQuad(op);
                    if (moved)
                        quad.Bounds = quad.Bounds.Offset(dx, dy);
                    quad.Clip = _clip.Index;
                    scene.AddReplayed(quad, depth == 0, source.RecordedQuadId(op));
                    break;
                }

                case (int)PrimitiveKind.MonoSprite:
                {
                    MonoSprite sprite = source.RecordedMonoSprite(op);
                    if (moved)
                        sprite.Bounds = sprite.Bounds.Offset(dx, dy);
                    sprite.Clip = _clip.Index;
                    scene.AddReplayed(sprite, depth == 0, source.RecordedMonoSpriteId(op));
                    break;
                }

                case (int)PrimitiveKind.Shadow:
                {
                    ShadowPrimitive shadow = source.RecordedShadow(op);
                    if (moved)
                    {
                        shadow.Bounds = shadow.Bounds.Offset(dx, dy);
                        shadow.ShapeBounds = shadow.ShapeBounds.Offset(dx, dy);
                    }

                    shadow.Clip = _clip.Index;
                    scene.AddReplayed(shadow, depth == 0, source.RecordedShadowId(op));
                    break;
                }

                case (int)PrimitiveKind.Underline:
                {
                    Underline underline = source.RecordedUnderline(op);
                    if (moved)
                        underline.Bounds = underline.Bounds.Offset(dx, dy);
                    underline.Clip = _clip.Index;
                    scene.AddReplayed(underline, depth == 0, source.RecordedUnderlineId(op));
                    break;
                }

                case (int)PrimitiveKind.PolySprite:
                {
                    PolySprite sprite = source.RecordedPolySprite(op);
                    if (moved)
                        sprite.Bounds = sprite.Bounds.Offset(dx, dy);
                    sprite.Clip = _clip.Index;
                    scene.AddReplayed(sprite, depth == 0, source.RecordedPolySpriteId(op));
                    break;
                }

                case (int)PrimitiveKind.Path:
                {
                    PathFill path = source.RecordedPath(op);
                    if (moved)
                        path.Bounds = path.Bounds.Offset(dx, dy); // Its points are relative to its bounds.
                    path.Clip = _clip.Index;
                    scene.AddReplayed(path, source, depth == 0, source.RecordedPathId(op));
                    break;
                }

                case Scene.OpClipPush:
                {
                    ClipRect uncut = source.RecordedClip(op);
                    if (moved)
                        uncut.Bounds = uncut.Bounds.Offset(dx, dy);
                    PushDeviceClip(uncut, uncut.Bounds.Intersect(_clip.Bounds));
                    break;
                }

                case Scene.OpClipPop:
                    PopClip();
                    break;

                case Scene.OpTransformPush:
                {
                    // Pushed again about the origin moved with the range: the transform painting it here pushes.
                    TransformRecord transform = source.RecordedTransform(op);
                    PushReplayedTransform(moved ? transform.Moved(dx, dy) : transform);
                    break;
                }

                case Scene.OpTransformPop:
                    PopReplayedTransform();
                    break;

                case Scene.OpLayerPush:
                {
                    LayerOptions options = source.RecordedLayer(op);
                    if (moved)
                        options.Shape.Bounds = options.Shape.Bounds.Offset(dx, dy);
                    options.Clip = _clip.Index;
                    scene.PushReplayedLayer(options, source, dx, dy);
                    _layerDepth++;
                    StateChanged();
                    depth++;
                    break;
                }

                case Scene.OpSpaceEnd:
                    scene.AddReplayedSummary(source, op, dx, dy, depth == 0);
                    break;

                case Scene.OpDissolve:
                    scene.AddReplayedDissolve(source, op, i);
                    break;

                case Scene.OpLayerPop:
                {
                    Rect content = source.RecordedLayerContent(op);
                    if (moved && !content.IsEmpty)
                        content = content.Offset(dx, dy);
                    _layerDepth--;
                    StateChanged();
                    depth--;
                    scene.PopReplayedLayer(source.RecordedCompositeOrder(op), content, depth == 0);
                    break;
                }
            }
        }
    }

    private Rect TransformRect(Rect bounds)
    {
        float s = Scale * _k;
        return new Rect(_ix + LocalX(bounds.X * s), _iy + LocalY(bounds.Y * s), bounds.Width * s, bounds.Height * s);
    }

    private Rect SnapRect(Rect bounds)
    {
        float s = Scale * _k;
        float left = _ix + Snap(LocalX(bounds.X * s));
        float top = _iy + Snap(LocalY(bounds.Y * s));
        float right = _ix + Snap(LocalX((bounds.X + bounds.Width) * s));
        float bottom = _iy + Snap(LocalY((bounds.Y + bounds.Height) * s));
        return new Rect(left, top, right - left, bottom - top);
    }

    private static float Snap(float value) => MathF.Floor(value + 0.5f);

    /// <summary>Rounds to a multiple of 1/256, which adding whole numbers below 32,768 to keeps exact.</summary>
    private static float Quantize(float value) => MathF.Round(value * 256) / 256;

    private static float SnapWidth(float value) => value <= 0 ? 0 : MathF.Max(1, Snap(value));
}

/// <summary>
/// What a node's last paint left in the scene's record: the range of operations, where it was painted,
/// and the versions that tell whether that range is still the one its parent's range contains.
/// </summary>
internal struct PaintRecord
{
    // First, beside what replaying reads: what every frame that enters the node reads and writes (PaintContext.NoteEntry).

    /// <summary>A fingerprint of <see cref="Entry"/> and the theme then, which a frame compares instead of them.</summary>
    public ulong EntryKey;

    /// <summary>The frame the node was last entered in; zero if never.</summary>
    public uint EntryFrame;

    /// <summary>The frame in which what the node was entered with last differed from the time before.</summary>
    public uint ChangedAt;

    /// <summary>The first operation, relative to the first of the parent's range (for the root, of the record).</summary>
    public int Start;

    /// <summary>The number of operations.</summary>
    public int Count;

    /// <summary>The version of this recording; zero if the node was never painted.</summary>
    /// <remarks>In a window that paints into a sink, the number of the node's last painting into it (see <c>PaintContext.SinkImages.cs</c>).</remarks>
    public ulong Version;

    /// <summary>The parent's version when this range was recorded or replayed into the parent's range.</summary>
    /// <remarks>In a window that paints into a sink, the number of the painting that last painted or retained the node.</remarks>
    public ulong ParentVersion;

    /// <summary>The node's position in its parent then.</summary>
    public Point Position;

    /// <summary>The whole device pixels of the node's origin then, relative to those of its parent's.</summary>
    public float RelIx;

    /// <inheritdoc cref="RelIx"/>
    public float RelIy;

    /// <summary>The fraction of a device pixel of the node's origin then.</summary>
    public float Fx;

    /// <inheritdoc cref="Fx"/>
    public float Fy;

    /// <summary>The clip around the node then, in device pixels.</summary>
    public Rect Clip;

    /// <summary>Whether a clip that left nothing visible made part of the subtree skip painting.</summary>
    public bool Incomplete;

    /// <summary>Whether the range pushes clips, which may leave nothing visible once it moves.</summary>
    public bool HasClips;

    /// <summary>The painted scale the range was recorded at.</summary>
    public float K;

    /// <summary>
    /// Whether the range was left out of the scene because nothing of it could be seen (<see cref="Count"/> is zero); the
    /// node then paints or replays only once <see cref="DroppedBox"/> meets the clip.
    /// </summary>
    public bool Dropped;

    /// <summary>For a dropped range, the bounding box of what it places, on whole pixels, relative to the node's whole-pixel origin.</summary>
    public Rect DroppedBox;

    // What the node was last entered with by its parent's paint (PaintContext.NoteEntry): a patched frame paints the node
    // again from it alone (PaintContext.Patch.cs). Written only when it changes.

    /// <summary>What the node was entered with, but the theme, which the node keeps (it is a reference, and this is plain data).</summary>
    public PaintEntry Entry;
}

/// <summary>
/// What a node is entered with by its parent's paint, but its position and the theme: the transform before its position,
/// the clip around it, the origin of its parent's range, the open layers, and what it inherits. Plain data, as small as it
/// can be, since every node keeps one.
/// </summary>
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal struct PaintEntry
{
    /// <summary>The odd number the position's bits are multiplied by in a node's fingerprint (see <see cref="ContextKey"/>).</summary>
    public const ulong PositionFactor = 0xD6E8FEB86659FD93UL;

    public float X;
    public float Y;
    public float K;
    public float Ix;
    public float Fx;
    public float Iy;
    public float Fy;
    public Rect Clip;

    /// <summary>The whole device pixels of the origin of the parent's range, which <see cref="PaintRecord.RelIx"/> is relative to.</summary>
    public float ParentIx;

    /// <inheritdoc cref="ParentIx"/>
    public float ParentIy;

    public Color Foreground;

    // Bit 0: subpixel; bit 1: a foreground is inherited; bit 2: reduced transparency; bits 3 to 15: the layers open; from bit 16: the disabled ancestors.
    private int _flags;

    public readonly bool Subpixel => (_flags & 1) != 0;

    public readonly bool HasForeground => (_flags & 2) != 0;

    public readonly bool ReducesTransparency => (_flags & 4) != 0;

    public readonly int LayerDepth => (_flags >> 3) & 0x1FFF;

    public readonly int DisabledDepth => _flags >>> 16;

    /// <summary>Sets the flags; depths beyond what they hold are kept at their largest (still not zero).</summary>
    public void SetFlags(bool subpixel, bool hasForeground, bool reducesTransparency, int layerDepth, int disabledDepth) =>
        _flags = (subpixel ? 1 : 0) | (hasForeground ? 2 : 0) | (reducesTransparency ? 4 : 0) | (Math.Min(layerDepth, 0x1FFF) << 3) | (Math.Min(disabledDepth, 0x7FFF) << 16);

    /// <summary>
    /// A fingerprint of the entry and of the theme's number: each pair of fields as 64 bits times an odd number of its own,
    /// summed. A change of any one field changes it (multiplying by an odd number is a bijection), and the products are
    /// independent, so it takes a few cycles. A node's own fingerprint adds its position's bits times
    /// <see cref="PositionFactor"/>. That two entries apart have the same is as unlikely as for any 64-bit hash.
    /// </summary>
    public readonly ulong ContextKey(int theme) => unchecked(
        (Pair(X, Y) * 0x9E3779B97F4A7C15UL) +
        (Pair(K, Ix) * 0xC2B2AE3D27D4EB4FUL) +
        (Pair(Fx, Iy) * 0x165667B19E3779F9UL) +
        (Pair(Fy, Clip.X) * 0xFF51AFD7ED558CCDUL) +
        (Pair(Clip.Y, Clip.Width) * 0xC4CEB9FE1A85EC53UL) +
        (Pair(Clip.Height, ParentIx) * 0x94D049BB133111EBUL) +
        (Pair(ParentIy, Foreground.R) * 0xBF58476D1CE4E5B9UL) +
        (Pair(Foreground.G, Foreground.B) * 0x2545F4914F6CDD1DUL) +
        (Pair(Foreground.A, 0) * 0x9FB21C651E98DF25UL) +
        (((uint)_flags | ((ulong)(uint)theme << 32)) * 0xD1B54A32D192ED03UL));

    /// <summary>Two floats' bits as one 64-bit number.</summary>
    public static ulong Pair(float a, float b) => BitConverter.SingleToUInt32Bits(a) | ((ulong)BitConverter.SingleToUInt32Bits(b) << 32);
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
