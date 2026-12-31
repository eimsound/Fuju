using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Numerics;
using Fuju.Typography;

namespace Fuju.Graphics;

/// <summary>
/// Receives what a window paints as drawing commands grouped by node, instead of a <see cref="Scene"/>: for a
/// platform whose system draws (a page's elements) and for tools that read what is painted.
/// </summary>
/// <remarks>
/// <para>
/// All members are called on the UI thread; those that draw or bracket nodes between <see cref="BeginFrame"/> and
/// <see cref="EndFrame"/>. Spans and <c>in</c> arguments are valid only during the call.
/// </para>
/// <para>
/// <b>Coordinates</b> are logical pixels relative to the top-left corner of the node being painted (the innermost
/// <see cref="BeginNode"/>), before any transform pushed in the stream. Nothing is snapped to device pixels.
/// </para>
/// <para>
/// <b>Retention.</b> A sink keeps what each node painted. In a frame, a node whose own paint or a descendant's
/// changed is painted again (<see cref="BeginNode"/> … <see cref="EndNode"/>): its commands replace what it painted
/// before, in order, and each child appears where it is painted, as a nested node or as <see cref="RetainNode"/>.
/// A child the node painted before and does not mention now is gone, with everything inside it. A node nothing
/// changed in is not painted: its parent says <see cref="RetainNode"/>, with where it is now. The same holds for the
/// nodes a frame paints outside any node (the window's tree and its overlay layers): one that a frame neither begins
/// nor retains is gone.
/// </para>
/// <para>
/// <b>Order</b> is back to front: what comes later is drawn over what came earlier, children included.
/// </para>
/// </remarks>
public interface IPaintSink
{
    /// <summary>The largest image dimension the sink shows, in pixels: what a renderer's largest texture is to a scene window.</summary>
    int MaxImageSize { get; }

    /// <summary>Whether a layer can run <paramref name="shader"/>; when not, callers fall back as they do on a renderer without it.</summary>
    bool SupportsEffect(EffectShader shader) => false;

    /// <summary>Starts a frame.</summary>
    /// <remarks>
    /// A frame whose painting threw is not ended: the next <see cref="BeginFrame"/> may come without an
    /// <see cref="EndFrame"/> for the one before, and it is then a full frame (<see cref="PaintFrame.IsFull"/>). A full
    /// frame discards everything the sink holds, whether the frame before it ended or not.
    /// </remarks>
    void BeginFrame(in PaintFrame frame);

    /// <summary>Ends the frame started by <see cref="BeginFrame"/>.</summary>
    void EndFrame();

    /// <summary>Starts a node painted afresh.</summary>
    /// <param name="node">The node.</param>
    /// <param name="origin">Its top-left corner relative to the enclosing node's (the window's, for a root).</param>
    /// <param name="size">Its size.</param>
    /// <param name="contentChanged">
    /// <see langword="false"/> when the node is painted again only because something inside it changed: the sink holds
    /// the node's last painting (it was painted or retained in the last frame, inside nodes held the same way), and the
    /// node's own part of what follows up to its <see cref="EndNode"/> is what that painting sent, and so is
    /// <paramref name="size"/>.
    /// </param>
    /// <remarks>
    /// <para>
    /// A node's own part is everything between its <see cref="BeginNode"/> and <see cref="EndNode"/> except what is
    /// inside its children: its drawing commands, the clips, layers and transforms it pushes (a node's style transform
    /// is pushed inside it), and where each child comes in that order, begun or retained, with the child's
    /// <c>origin</c>. Any change in a node makes every node around it be painted again, so without this a sink would
    /// encode and compare the whole chain of ancestors on every frame of an animation; with it, a sink that keeps what
    /// it encoded for each node reuses it and only places the children again.
    /// </para>
    /// <para>
    /// The core says <see langword="true"/> whenever the node's own paint may differ: in a full frame
    /// (<see cref="PaintFrame.IsFull"/>), for a node whose last painting the sink does not hold through the last frame (a
    /// new node, or one its parent stopped painting in between), for a node whose paint was invalidated, whose style or
    /// what it inherits (theme, foreground, disabled state) changed, and for a node that was laid out again or that holds
    /// a node laid out again or moved, whose places and sizes its paint may read. So any layout inside a node (a node
    /// measured again, a child moved, a scroll) makes the whole chain of nodes from there up to the root
    /// <see langword="true"/>. A node that was not painted after a layout inside it (a hidden node, or one a clip around
    /// it left out) keeps the mark until it is painted, and a later layout inside it marks the nodes up to it, not those
    /// around it. It is exact in that direction only: <see langword="true"/> does not mean that anything differs.
    /// </para>
    /// </remarks>
    void BeginNode(Node node, Point origin, Size size, bool contentChanged);

    /// <summary>Ends the node started by <see cref="BeginNode"/>.</summary>
    void EndNode();

    /// <summary>
    /// Keeps a node as the sink holds it, at <paramref name="origin"/> now.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> if the sink does not hold the node (it was dropped, or never painted here): the node
    /// is then painted afresh, with <see cref="BeginNode"/>.
    /// </returns>
    bool RetainNode(Node node, Point origin);

    /// <summary>Fills a rectangle with optional border and rounded corners.</summary>
    void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii);

    /// <summary>Draws the shadow of a rounded box.</summary>
    void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow);

    /// <summary>Draws a straight or wavy line, such as an underline, a strikethrough or a spelling squiggle.</summary>
    void DrawUnderline(Rect bounds, Color color, bool wavy);

    /// <summary>Draws a run of shaped glyphs.</summary>
    void DrawGlyphs(in PaintGlyphRun run);

    /// <summary>Draws part of a bitmap scaled into a rectangle.</summary>
    /// <remarks>
    /// When only a bitmap's pixels change (<see cref="Bitmap.Update"/>), the nodes that drew it are not painted again:
    /// each window whose sink holds a node that drew it in its last painting draws a frame, in which they are retained.
    /// A window whose sink no longer holds any such node (the node painted again without it, or is gone) draws none. A sink that keeps a copy of the pixels
    /// compares the <see cref="Bitmap.Version"/> of each bitmap it holds with the copy's, at <see cref="EndFrame"/>.
    /// </remarks>
    void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest);

    /// <summary>Fills or strokes a vector path with a solid colour or gradient brush.</summary>
    void DrawPath(in PaintPath path, in PaintBrush brush);

    /// <summary>Confines subsequent drawing inside the current node to a rounded rectangle.</summary>
    void PushClip(Rect bounds, CornerRadii cornerRadii);

    /// <summary>Confines subsequent drawing inside the current node to a vector path.</summary>
    /// <remarks>
    /// A path of several layers or colours clips to what any of its layers fills, each by its own fill rule. Where
    /// <see cref="PaintPath.LayerCount"/> is not one, clip to the union of the layers <see cref="PaintPath.GetLayer"/>
    /// gives; <see cref="PaintPath.Commands"/> hold the outlines of all of them together, and filling those by one rule
    /// leaves holes where layers overlap.
    /// </remarks>
    void PushClip(in PaintPath path);

    /// <summary>Ends the clip started by the innermost <see cref="PushClip(Rect, CornerRadii)"/> overload.</summary>
    void PopClip();

    /// <summary>Starts an isolated compositing layer.</summary>
    void PushLayer(in PaintLayer layer);

    /// <summary>Ends the layer started by the innermost <see cref="PushLayer"/>.</summary>
    void PopLayer();

    /// <summary>Applies a shown transform (<see cref="PaintTransform.Matrix"/>, any affine map) to what follows.</summary>
    /// <remarks>
    /// A node's style transform (a translation, scale, rotation or matrix it is shown at, animated or not) is the first
    /// command inside the node, about the node's transform origin, and a node retained keeps it.
    /// </remarks>
    void PushTransform(in PaintTransform transform);

    /// <summary>Ends the transform started by the innermost <see cref="PushTransform"/>.</summary>
    void PopTransform();

    /// <summary>Places a native text field (<see cref="Platform.IPlatformNativeTextField"/>) here in the paint order, filling <paramref name="bounds"/>.</summary>
    void PlaceTextField(Platform.IPlatformNativeTextField field, Rect bounds);
}

/// <summary>Metadata for one painted frame received by an <see cref="IPaintSink"/>.</summary>
public readonly struct PaintFrame : IEquatable<PaintFrame>
{
    /// <summary>Creates frame metadata.</summary>
    /// <param name="size">The window's content size, in logical pixels.</param>
    /// <param name="scale">Device pixels per logical pixel.</param>
    /// <param name="clear">The background clear colour.</param>
    /// <param name="isFull">Whether nothing is retained and every node is painted in this frame.</param>
    public PaintFrame(Size size, float scale, Color clear, bool isFull)
    {
        Size = size;
        Scale = scale;
        Clear = clear;
        IsFull = isFull;
    }

    /// <summary>The window's content size, in logical pixels.</summary>
    public Size Size { get; }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale { get; }

    /// <summary>The background clear colour.</summary>
    public Color Clear { get; }

    /// <summary><see langword="true"/> when nothing is retained and every node is painted in this frame.</summary>
    public bool IsFull { get; }

    /// <inheritdoc/>
    public bool Equals(PaintFrame other) =>
        Size == other.Size && Scale.Equals(other.Scale) && Clear == other.Clear && IsFull == other.IsFull;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PaintFrame other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Size, Scale, Clear, IsFull);

    /// <summary>Whether two frame descriptions are equal.</summary>
    public static bool operator ==(PaintFrame left, PaintFrame right) => left.Equals(right);

    /// <summary>Whether two frame descriptions differ.</summary>
    public static bool operator !=(PaintFrame left, PaintFrame right) => !left.Equals(right);
}

/// <summary>A shaped run of glyphs passed to <see cref="IPaintSink.DrawGlyphs"/>.</summary>
public readonly ref struct PaintGlyphRun
{
    // Almost no run has a stroke or a gradient, and the two are larger than the rest of the run: it refers to the painter's,
    // or to nothing. A field cannot be a reference to a ref struct, so the brush's is one to its first byte.
    private readonly ref readonly TextStroke _stroke;
    private readonly ref readonly byte _brush;

    // No parameter is a reference: the compiler then builds a run where it is kept instead of copying it there.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal PaintGlyphRun(
        ReadOnlySpan<ShapedGlyph> glyphs,
        ReadOnlySpan<char> text,
        int textStart,
        Point baselineOrigin,
        float fontSize,
        float advance,
        Color color,
        float opacity,
        bool isRightToLeft,
        bool drawsColorGlyphs,
        FontFeatures? features)
    {
        Glyphs = glyphs;
        Text = text;
        TextStart = textStart;
        BaselineOrigin = baselineOrigin;
        FontSize = fontSize;
        Advance = advance;
        Color = color;
        Opacity = opacity;
        IsRightToLeft = isRightToLeft;
        DrawsColorGlyphs = drawsColorGlyphs;
        Features = features;
    }

    /// <summary>A run with a stroke along its glyphs' outlines.</summary>
    internal PaintGlyphRun(scoped in PaintGlyphRun run, in TextStroke stroke)
    {
        this = run;
        _stroke = ref stroke;
    }

    /// <summary>A run without source text, in one colour.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal PaintGlyphRun(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color)
    {
        Glyphs = glyphs;
        BaselineOrigin = baselineOrigin;
        FontSize = fontSize;
        Advance = float.NaN;
        Color = color;
        Opacity = 1;
        DrawsColorGlyphs = true;
    }

    /// <summary>A run without source text filled with a gradient; <paramref name="first"/> is the colour of its first stop at its opacity.</summary>
    internal PaintGlyphRun(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush, Color first)
        : this(glyphs, baselineOrigin, fontSize, first)
    {
        _brush = ref Unsafe.As<PaintBrush, byte>(ref Unsafe.AsRef(in brush));
    }

    /// <summary>Positioned glyphs in visual order; positions are relative to <see cref="BaselineOrigin"/>.</summary>
    public ReadOnlySpan<ShapedGlyph> Glyphs { get; }

    /// <summary>The source characters the glyphs represent in logical order, or empty when unavailable.</summary>
    public ReadOnlySpan<char> Text { get; }

    /// <summary>The <see cref="ShapedGlyph.Cluster"/> value corresponding to <c>Text[0]</c>.</summary>
    public int TextStart { get; }

    /// <summary>The baseline origin relative to the enclosing node, in logical pixels.</summary>
    public Point BaselineOrigin { get; internal init; }

    /// <summary>The font size in logical pixels.</summary>
    public float FontSize { get; }

    /// <summary>The run's total advance width in logical pixels, or <see cref="float.NaN"/> when unknown.</summary>
    public float Advance { get; }

    /// <summary>
    /// The text colour; with <see cref="HasBrush"/>, the colour of the brush's first stop at its opacity, which a sink that
    /// cannot paint a gradient draws the text in.
    /// </summary>
    public Color Color { get; }

    /// <summary>Whether the text is filled with <see cref="Brush"/>, a gradient, rather than with <see cref="Color"/>.</summary>
    public bool HasBrush => !Unsafe.IsNullRef(in _brush);

    /// <summary>
    /// The gradient the glyphs are filled with, wherever they cover, colour glyphs included, in the same coordinates as
    /// <see cref="BaselineOrigin"/> (logical pixels relative to the enclosing node); meaningful only with <see cref="HasBrush"/>.
    /// </summary>
    public PaintBrush Brush => HasBrush ? Unsafe.As<byte, PaintBrush>(ref Unsafe.AsRef(in _brush)) : default;

    /// <summary>The run opacity from 0 to 1 (1 unless faded by a text effect).</summary>
    public float Opacity { get; }

    /// <summary>Whether the run's reading direction is right-to-left.</summary>
    public bool IsRightToLeft { get; }

    /// <summary>Whether colour glyphs in the run should be drawn.</summary>
    public bool DrawsColorGlyphs { get; }

    /// <summary>
    /// The OpenType feature settings the glyphs were shaped with, or <see langword="null"/> for the font's defaults. A sink
    /// that draws <see cref="Text"/> as text itself sets them too (CSS's <c>font-feature-settings</c>), so that it draws the
    /// glyphs that were measured.
    /// </summary>
    public FontFeatures? Features { get; }

    /// <summary>
    /// The stroke along the glyphs' outlines, its colour resolved, drawn over or under their fill as it says; the default
    /// (no width) for none. Its colour is at <see cref="Opacity"/> as the fill's is. A sink that draws
    /// <see cref="Text"/> as text itself strokes it too (CSS's <c>-webkit-text-stroke</c> and <c>paint-order</c>). The
    /// run is passed when the text colour is transparent and the stroke is not: outlined text. A blurred stroke
    /// (<see cref="TextStroke.Blur"/>) is drawn as the stroke's Gaussian-blurred silhouette only, as
    /// <see cref="PaintBrush.Blurred"/> is (CSS's <c>text-shadow</c> with no offset).
    /// </summary>
    public TextStroke Stroke => HasStroke ? _stroke : default;

    /// <summary>Whether the glyphs are stroked: <see cref="Stroke"/> is a visible one.</summary>
    internal bool HasStroke => !Unsafe.IsNullRef(in _stroke);
}

/// <summary>
/// Vector geometry and placement passed to <see cref="IPaintSink.DrawPath"/> and
/// <see cref="IPaintSink.PushClip(in PaintPath)"/>.
/// </summary>
public readonly ref struct PaintPath
{
    // The path this is, or with _isUnion the one whose layers or colours it is the union of; null for a shape of its own,
    // which is in the spans. A path has its commands itself, and a target that keeps its triangles never asks for them.
    private readonly VectorPath? _path;
    private readonly bool _isUnion;
    private readonly ReadOnlySpan<byte> _commands;
    private readonly ReadOnlySpan<float> _coordinates;

    /// <summary>A shape of its own, to be filled by <paramref name="fillRule"/>.</summary>
    private PaintPath(ReadOnlySpan<byte> commands, ReadOnlySpan<float> coordinates, FillRule fillRule, Point origin, float scale, float mirrorAxis)
    {
        this = default;
        _commands = commands;
        _coordinates = coordinates;
        FillRule = fillRule;
        Origin = origin;
        Scale = scale;
        MirrorAxis = mirrorAxis;
    }

    /// <summary>What a builder holds now, to be filled by its rule, or stroked.</summary>
    internal PaintPath(PathBuilder path, Point origin, float scale, bool stroked = false, Rect extent = default)
        : this(path.Commands, path.Coordinates, stroked ? FillRule.NonZero : path.FillRule, origin, scale, float.NaN) =>
        Extent = extent;

    /// <summary>
    /// A path as a whole, to be filled by its rule, or stroked; or with <paramref name="union"/>, the union of its layers or
    /// colours, to clip to.
    /// </summary>
    internal PaintPath(VectorPath path, Point origin, float scale, float mirrorAxis = float.NaN, bool stroked = false, bool union = false)
    {
        this = default;
        _path = path;
        _isUnion = union;
        FillRule = stroked ? FillRule.NonZero : path.FillRule;
        Origin = origin;
        Scale = scale;
        MirrorAxis = mirrorAxis;
    }

    /// <summary>The source <see cref="VectorPath"/> when available for identity caching, or <see langword="null"/> for a dynamic builder.</summary>
    public VectorPath? Source => _isUnion ? null : _path;

    /// <summary>The path outline commands, one <see cref="Typography.Rasterization.OutlineVerb"/> value per byte.</summary>
    public ReadOnlySpan<byte> Commands => _path is { } path ? path.Commands : _commands;

    /// <summary>The command coordinates in path units, x before y.</summary>
    public ReadOnlySpan<float> Coordinates => _path is { } path ? path.Coordinates : _coordinates;

    /// <summary>Whether the path has no lines or curves.</summary>
    internal bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _path is { } path ? path.IsEmpty : _commands.IsEmpty;
    }

    /// <summary>The fill rule used when filling the path.</summary>
    public FillRule FillRule { get; }

    /// <summary>Where the path's origin <c>(0, 0)</c> maps, relative to the enclosing node in logical pixels.</summary>
    public Point Origin { get; }

    /// <summary>Logical pixels per path unit.</summary>
    public float Scale { get; }

    /// <summary>The vertical line in path units about which x is mirrored, or <see cref="float.NaN"/> when unmirrored.</summary>
    public float MirrorAxis { get; }

    /// <summary>What a scene's bounds of the path hold besides the path, in path units, so that they stay as its shape changes; empty for nothing.</summary>
    internal Rect Extent { get; }

    /// <summary>Part of the path as a path of its own, placed as this one is.</summary>
    internal PaintPath Part(ReadOnlySpan<byte> commands, ReadOnlySpan<float> coordinates, FillRule fillRule) =>
        new(commands, coordinates, fillRule, Origin, Scale, MirrorAxis);

    /// <summary>
    /// The number of layers, each filled by itself, that the path is the union of. Always one for a path to draw, whose
    /// layers are drawn one by one; a path to clip to has those of its <see cref="VectorPath"/> that show, or one for each
    /// colour of a colour path.
    /// </summary>
    public int LayerCount => _isUnion ? CountLayers(_path!) : 1;

    /// <summary>
    /// A layer as a path of its own, with its outline and fill rule and this path's placement; this path itself when it
    /// has only one.
    /// </summary>
    /// <param name="index">The layer, from zero to less than <see cref="LayerCount"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not a layer's.</exception>
    public PaintPath GetLayer(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, LayerCount);
        if (!_isUnion)
            return this;
        VectorPath path = _path!;
        if (path.ColorData is ColorPath colors)
        {
            colors.GetShape(path, index, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
            return Part(verbs, coordinates, colors.Shapes[index].FillRule);
        }

        for (int i = 0; ; i++)
        {
            path.GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
            if (alpha != 0 && index-- == 0)
                return Part(verbs, coordinates, path.FillRule);
        }
    }

    /// <summary>The number of layers of a path that show anything: those a clip to it consists of.</summary>
    internal static int CountLayers(VectorPath path)
    {
        if (path.ColorData is ColorPath colors)
            return colors.Shapes.Length;
        int count = 0;
        for (int i = 0; i < path.LayerCount; i++)
        {
            path.GetLayer(i, out _, out _, out byte alpha);
            if (alpha != 0)
                count++;
        }

        return count;
    }
}

/// <summary>The kind of fill or stroke paint carried by a <see cref="PaintBrush"/>.</summary>
public enum PaintBrushKind : byte
{
    /// <summary>A single solid colour.</summary>
    Solid,

    /// <summary>A linear gradient in path units (<c>userSpaceOnUse</c>, pad spread).</summary>
    LinearGradient,

    /// <summary>A radial gradient mapped by an affine matrix from the unit circle into path units (<c>userSpaceOnUse</c>, pad spread).</summary>
    RadialGradient,

    /// <summary>
    /// A radial gradient with a focal circle (SVG's <c>fx</c>, <c>fy</c> and <c>fr</c>, Lottie's highlight): see
    /// <see cref="PaintBrush.FocalRadialGradient(Point, float, Point, float, ReadOnlySpan{GradientStop}, float)"/>.
    /// </summary>
    FocalRadialGradient,

    /// <summary>A sweep (conic) gradient: see <see cref="PaintBrush.SweepGradient(Point, float, float, ReadOnlySpan{GradientStop}, float)"/>.</summary>
    SweepGradient,

    /// <summary>
    /// A picture (an image or a repeated pattern) read from a renderer texture: see
    /// <see cref="PaintBrush.Image(TextureId, Size, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>.
    /// </summary>
    Image,
}

/// <summary>What an image brush reads outside the picture, along one axis.</summary>
public enum BrushWrap : byte
{
    /// <summary>The picture's edge texel, as far as the shape reaches.</summary>
    Clamp,

    /// <summary>The picture repeated.</summary>
    Repeat,

    /// <summary>The picture repeated, every other copy mirrored along the axis, so that copies meet edge to edge in the same colour.</summary>
    Mirror,
}

/// <summary>Describes how a <see cref="PaintPath"/> is filled or stroked.</summary>
public readonly ref struct PaintBrush
{
    // What a brush of one kind has shares its place with what one of another kind has, because a brush is made and handed
    // over for every shape painted, and most are a colour.
    private readonly ReadOnlySpan<GradientStop> _stops;
    private readonly Bitmap? _bitmap;
    private readonly AffineTransform _map;  // A linear gradient's start and end; the other gradients' and a picture's transform.
    private readonly Vector4 _values;       // A colour; a focal gradient's point and radius; a sweep's angles; a picture's source.
    private readonly StrokeStyle _stroke;
    private readonly float _opacity;
    private readonly float _blur;
    private readonly TextureId _texture;
    private readonly PaintBrushKind _kind;
    private readonly bool _isStroke;
    private readonly BrushWrap _wrapX;
    private readonly BrushWrap _wrapY;
    private readonly bool _nearest;
    private readonly bool _straightAlpha;

    /// <summary>A colour.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal PaintBrush(Color color, float opacity = 1)
    {
        this = default;
        _values = new Vector4(color.R, color.G, color.B, color.A);
        _opacity = opacity;
    }

    /// <summary>A colour laid along a stroke.</summary>
    internal PaintBrush(Color color, StrokeStyle stroke)
        : this(color)
    {
        _isStroke = true;
        _stroke = stroke;
    }

    /// <summary>A gradient; a linear one's <paramref name="map"/> holds its start and end, x before y, and zeros.</summary>
    internal PaintBrush(PaintBrushKind kind, ReadOnlySpan<GradientStop> stops, float opacity, AffineTransform map, Vector4 values = default)
    {
        _kind = kind;
        _stops = stops;
        _opacity = opacity;
        _map = map;
        _values = values;
    }

    /// <summary>A picture of a bitmap or a texture.</summary>
    private PaintBrush(Bitmap? bitmap, TextureId texture, Rect source, AffineTransform map, BrushWrap wrapX, BrushWrap wrapY,
        bool nearest, bool straightAlpha, float opacity)
    {
        _kind = PaintBrushKind.Image;
        _bitmap = bitmap;
        _texture = texture;
        _values = new Vector4(source.X, source.Y, source.Width, source.Height);
        _map = map;
        _wrapX = wrapX;
        _wrapY = wrapY;
        _nearest = nearest;
        _straightAlpha = straightAlpha;
        _opacity = opacity;
    }

    /// <summary>The paint of a brush as a fill, or laid along a stroke, sharp or blurred.</summary>
    private PaintBrush(scoped in PaintBrush paint, bool isStroke, StrokeStyle stroke, float blur)
    {
        this = paint;
        _isStroke = isStroke;
        _stroke = stroke;
        _blur = blur;
    }

    /// <summary>The brush with its geometry moved: a gradient's points or centre, or a picture's place.</summary>
    internal PaintBrush Moved(float dx, float dy)
    {
        AffineTransform m = _map;
        return new(in this, _kind == PaintBrushKind.LinearGradient
            ? new AffineTransform(m.M11 + dx, m.M12 + dy, m.M21 + dx, m.M22 + dy, 0, 0)
            : new AffineTransform(m.M11, m.M12, m.M21, m.M22, m.OffsetX + dx, m.OffsetY + dy));
    }

    private PaintBrush(scoped in PaintBrush paint, AffineTransform map)
    {
        this = paint;
        _map = map;
    }

    /// <summary>A fill with one colour.</summary>
    /// <param name="color">The colour.</param>
    public static PaintBrush Solid(Color color) => new(color);

    /// <summary>
    /// A fill with a linear gradient in path units (pad spread), for
    /// <see cref="PaintContext.DrawPath(PathBuilder, Point, float, in PaintBrush)"/>: what a shape whose gradient changes
    /// every frame (an animation's) paints with, since it keeps the stops it is given rather than a copy.
    /// </summary>
    /// <param name="start">The point at offset 0.</param>
    /// <param name="end">The point at offset 1.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A point or the opacity is not finite.</exception>
    public static PaintBrush LinearGradient(Point start, Point end, ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        CheckFinite(start.X, nameof(start));
        CheckFinite(start.Y, nameof(start));
        CheckFinite(end.X, nameof(end));
        CheckFinite(end.Y, nameof(end));
        CheckStops(stops);
        return new(PaintBrushKind.LinearGradient, stops, Opacity01(opacity), new AffineTransform(start.X, start.Y, end.X, end.Y, 0, 0));
    }

    /// <summary>How far from the centre, in radii, a focus is kept (SVG 1.1 moves a focus outside the circle onto it).</summary>
    private const float MaxFocusDistance = 0.999f;

    /// <summary>A fill with a circular radial gradient in path units (pad spread); see <see cref="LinearGradient"/>.</summary>
    /// <param name="center">The centre, at offset 0.</param>
    /// <param name="radius">The radius, at offset 1; positive.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The centre or the opacity is not finite, or the radius is not positive.</exception>
    public static PaintBrush RadialGradient(Point center, float radius, ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        if (!float.IsFinite(radius) || !(radius > 0))
            throw new ArgumentOutOfRangeException(nameof(radius), "A radial gradient's radius must be positive and finite.");
        return RadialGradient(new AffineTransform(radius, 0, 0, radius, center.X, center.Y), stops, opacity);
    }

    /// <summary>
    /// A fill with a radial gradient whose unit circle (centre at offset 0, radius 1 at offset 1) <paramref name="transform"/>
    /// maps into path units (pad spread): an elliptical or skewed gradient; see
    /// <see cref="LinearGradient"/>. An affine map keeps offset 0 at the image of the centre, so it cannot move the focus: for a
    /// gradient with its focus off the centre use <see cref="FocalRadialGradient(Point, float, Point, float, ReadOnlySpan{GradientStop}, float)"/>.
    /// </summary>
    /// <param name="transform">The map from the unit circle to path units (SVG <c>gradientTransform</c>).</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The transform or the opacity is not finite.</exception>
    public static PaintBrush RadialGradient(AffineTransform transform, ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        CheckTransform(transform);
        CheckStops(stops);
        return new(PaintBrushKind.RadialGradient, stops, Opacity01(opacity), transform);
    }

    /// <summary>
    /// A fill with a radial gradient that has a focal circle (a two-point conical gradient: SVG's <c>fx</c>, <c>fy</c> and
    /// <c>fr</c>, Lottie's highlight), in path units (pad spread); see <see cref="LinearGradient"/>. Offset 0 is the focal
    /// circle and offset 1 the circle of <paramref name="center"/> and <paramref name="radius"/>; the colour at a point is the
    /// one of the largest offset whose circle (between those two, with a radius that is not negative) passes through it, and a
    /// point no such circle reaches, which is possible when the focal circle is not inside the other, is not painted.
    /// </summary>
    /// <param name="center">The centre of the circle at offset 1.</param>
    /// <param name="radius">The radius of the circle at offset 1; positive.</param>
    /// <param name="focus">
    /// The centre of the focal circle, at offset 0. As SVG 1.1 does, a focus outside the circle at offset 1 (or on its edge) is
    /// moved onto the line to the centre, to 0.999 of the radius from the centre, so that the gradient stays a radial one with no
    /// unpainted cone; a focus inside is kept. For a full two-point conical gradient use the overload that takes a transform.
    /// </param>
    /// <param name="focusRadius">The radius of the focal circle; not negative.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A point or the opacity is not finite, the radius is not positive, or the focal radius is negative.</exception>
    public static PaintBrush FocalRadialGradient(Point center, float radius, Point focus, float focusRadius,
        ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        if (!float.IsFinite(radius) || !(radius > 0))
            throw new ArgumentOutOfRangeException(nameof(radius), "A radial gradient's radius must be positive and finite.");
        CheckFinite(center.X, nameof(center));
        CheckFinite(center.Y, nameof(center));
        CheckFinite(focus.X, nameof(focus));
        CheckFinite(focus.Y, nameof(focus));
        float fx = (focus.X - center.X) / radius, fy = (focus.Y - center.Y) / radius;
        float distance = MathF.Sqrt(fx * fx + fy * fy);
        if (distance > MaxFocusDistance)
        {
            float k = MaxFocusDistance / distance;
            fx *= k;
            fy *= k;
        }

        return FocalRadialGradient(new AffineTransform(radius, 0, 0, radius, center.X, center.Y),
            new Point(fx, fy), focusRadius / radius, stops, opacity);
    }

    /// <summary>
    /// A fill with a focal radial gradient (see
    /// <see cref="FocalRadialGradient(Point, float, Point, float, ReadOnlySpan{GradientStop}, float)"/>) whose unit circle
    /// (the circle at offset 1) <paramref name="transform"/> maps into path units, as for
    /// <see cref="RadialGradient(AffineTransform, ReadOnlySpan{GradientStop}, float)"/>: an elliptical or skewed gradient.
    /// </summary>
    /// <param name="transform">The map from the unit circle to path units (SVG <c>gradientTransform</c>).</param>
    /// <param name="focus">The centre of the focal circle, at offset 0, in the unit circle's space.</param>
    /// <param name="focusRadius">The radius of the focal circle, in the unit circle's space; not negative.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The transform, the focus or the opacity is not finite, or the focal radius is negative.</exception>
    public static PaintBrush FocalRadialGradient(AffineTransform transform, Point focus, float focusRadius,
        ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        CheckTransform(transform);
        CheckFinite(focus.X, nameof(focus));
        CheckFinite(focus.Y, nameof(focus));
        if (!float.IsFinite(focusRadius) || focusRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(focusRadius), "A focal radius must be finite and not negative.");
        CheckStops(stops);
        return new(PaintBrushKind.FocalRadialGradient, stops, Opacity01(opacity), transform, new Vector4(focus.X, focus.Y, focusRadius, 0));
    }

    /// <summary>
    /// A fill with a sweep (conic) gradient in path units (pad spread); see <see cref="LinearGradient"/>. The colour depends on
    /// the angle round <paramref name="center"/>, measured in degrees clockwise from the positive x axis (with y down, 90 is
    /// straight down), from 0 up to 360: offset 0 at <paramref name="startAngle"/> and offset 1 at <paramref name="endAngle"/>,
    /// the first and last stops' colours outside them.
    /// </summary>
    /// <param name="center">The point the angles are measured round.</param>
    /// <param name="startAngle">The angle of offset 0, in degrees.</param>
    /// <param name="endAngle">The angle of offset 1, in degrees; not equal to <paramref name="startAngle"/>.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The centre, an angle or the opacity is not finite, or the angles are equal.</exception>
    public static PaintBrush SweepGradient(Point center, float startAngle, float endAngle, ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        CheckFinite(center.X, nameof(center));
        CheckFinite(center.Y, nameof(center));
        return SweepGradient(new AffineTransform(1, 0, 0, 1, center.X, center.Y), startAngle, endAngle, stops, opacity);
    }

    /// <summary>
    /// A fill with a sweep gradient (see <see cref="SweepGradient(Point, float, float, ReadOnlySpan{GradientStop}, float)"/>)
    /// whose angles are measured in the space <paramref name="transform"/> maps into path units, its origin the centre: an
    /// elliptical or skewed sweep.
    /// </summary>
    /// <param name="transform">The map from the space the angles are measured in to path units.</param>
    /// <param name="startAngle">The angle of offset 0, in degrees.</param>
    /// <param name="endAngle">The angle of offset 1, in degrees; not equal to <paramref name="startAngle"/>.</param>
    /// <param name="stops">The colour stops, at least one, in order of offset.</param>
    /// <param name="opacity">An opacity the whole gradient is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentException">There are no stops, or they are out of order.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The transform, an angle or the opacity is not finite, or the angles are equal.</exception>
    public static PaintBrush SweepGradient(AffineTransform transform, float startAngle, float endAngle,
        ReadOnlySpan<GradientStop> stops, float opacity = 1)
    {
        CheckTransform(transform);
        CheckFinite(startAngle, nameof(startAngle));
        CheckFinite(endAngle, nameof(endAngle));
        if (startAngle == endAngle)
            throw new ArgumentOutOfRangeException(nameof(endAngle), "A sweep gradient's end angle must differ from its start angle.");
        CheckStops(stops);
        return new(PaintBrushKind.SweepGradient, stops, Opacity01(opacity), transform, new Vector4(startAngle, endAngle, 0, 0));
    }

    /// <summary>
    /// A fill with a picture: a texture of the window's renderer (see <see cref="TextureId"/>), in
    /// <see cref="TextureFormat.Rgba8Premultiplied"/> unless <paramref name="straightAlpha"/> says otherwise. The picture is the
    /// whole of the texture's first <paramref name="textureSize"/> texels, its pixel <c>(i, j)</c> lying at
    /// <paramref name="imageToLocal"/> applied to <c>(i, j)</c> in path units, and what lies beyond the picture is read as
    /// <paramref name="wrapX"/> and <paramref name="wrapY"/> say. The picture is filtered (bilinear) where a shape's pixel falls
    /// between its texels, or not (<paramref name="nearest"/>). It paints nothing where the texture does not exist; a texture
    /// that is not RGBA (<see cref="TextureFormat.Alpha8"/>) is read as red. Nothing is allocated; see
    /// <see cref="PaintContext.DrawPath(PathBuilder, Point, float, in PaintBrush)"/>.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="textureSize">The size of the picture, in texels, from the texture's top-left corner; positive.</param>
    /// <param name="imageToLocal">The map from the picture's texels to path units.</param>
    /// <param name="wrapX">What is read left and right of the picture.</param>
    /// <param name="wrapY">What is read above and below the picture.</param>
    /// <param name="nearest">Whether to read the nearest texel instead of mixing the four about the position.</param>
    /// <param name="opacity">An opacity the picture is multiplied by, from 0 to 1.</param>
    /// <param name="straightAlpha">Whether the texture's alpha is straight (<see cref="TextureFormat.Rgba8"/>) rather than premultiplied.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive and finite, the transform or the opacity is not finite, or a wrap is not a defined value.</exception>
    public static PaintBrush Image(TextureId texture, Size textureSize, AffineTransform imageToLocal,
        BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1, bool straightAlpha = false) =>
        Image(texture, new Rect(0, 0, textureSize.Width, textureSize.Height), imageToLocal, wrapX, wrapY, nearest, opacity, straightAlpha);

    /// <summary>
    /// A fill with a picture that is part of a texture (an image in an atlas): as
    /// <see cref="Image(TextureId, Size, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>, the picture being the texels of
    /// <paramref name="source"/>, whose top-left corner is the picture's <c>(0, 0)</c>; wrapping stays inside it.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="source">The rectangle of the texture that holds the picture, in texels; positive size.</param>
    /// <param name="imageToLocal">The map from the picture's texels to path units.</param>
    /// <param name="wrapX">What is read left and right of the picture.</param>
    /// <param name="wrapY">What is read above and below the picture.</param>
    /// <param name="nearest">Whether to read the nearest texel instead of mixing the four about the position.</param>
    /// <param name="opacity">An opacity the picture is multiplied by, from 0 to 1.</param>
    /// <param name="straightAlpha">Whether the texture's alpha is straight rather than premultiplied.</param>
    /// <exception cref="ArgumentOutOfRangeException">The source is not positive and finite, the transform or the opacity is not finite, or a wrap is not a defined value.</exception>
    public static PaintBrush Image(TextureId texture, Rect source, AffineTransform imageToLocal,
        BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1, bool straightAlpha = false)
    {
        CheckPicture(source, imageToLocal, wrapX, wrapY);
        return new(null, texture, source, imageToLocal, wrapX, wrapY, nearest, straightAlpha, Opacity01(opacity));
    }

    /// <summary>
    /// A fill with a picture that is part of a <see cref="Graphics.Bitmap"/>, as
    /// <see cref="Image(TextureId, Rect, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>: the brush keeps the bitmap,
    /// and the paint context that draws it uploads the bitmap to its image atlas (as <see cref="PaintContext.DrawImage(Bitmap, Rect, Rect, CornerRadii, Color, bool)"/>
    /// does) and reads the picture from there, wrapping inside <paramref name="source"/>. The atlas keeps the bitmap while a
    /// frame that draws it is the current or the previous one.
    /// </summary>
    /// <param name="bitmap">The bitmap; it must not be disposed while it is drawn.</param>
    /// <param name="source">The part of the bitmap that is the picture, in the bitmap's pixels; positive size.</param>
    /// <param name="imageToLocal">The map from the picture's pixels (its top-left corner is <c>(0, 0)</c>) to path units.</param>
    /// <param name="wrapX">What is read left and right of the picture.</param>
    /// <param name="wrapY">What is read above and below the picture.</param>
    /// <param name="nearest">Whether to read the nearest pixel instead of mixing the four about the position.</param>
    /// <param name="opacity">An opacity the picture is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="bitmap"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source is not positive and finite, the transform or the opacity is not finite, or a wrap is not a defined value.</exception>
    public static PaintBrush Image(Bitmap bitmap, Rect source, AffineTransform imageToLocal,
        BrushWrap wrapX = BrushWrap.Clamp, BrushWrap wrapY = BrushWrap.Clamp, bool nearest = false, float opacity = 1)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        CheckPicture(source, imageToLocal, wrapX, wrapY);
        return new(bitmap, default, source, imageToLocal, wrapX, wrapY, nearest, straightAlpha: false, Opacity01(opacity));
    }

    /// <summary>
    /// A fill with part of a bitmap repeated both ways as a pattern, such as a sprite cell: <paramref name="tiling"/> maps one
    /// copy (the cell <paramref name="source"/>, in the bitmap's own pixels, its top-left corner at <c>(0, 0)</c>) into path units,
    /// and the copies tile the plane from there. See <see cref="Image(Bitmap, Rect, AffineTransform, BrushWrap, BrushWrap, bool, float)"/>.
    /// </summary>
    /// <param name="bitmap">The bitmap; it must not be disposed while it is drawn.</param>
    /// <param name="source">The cell of the bitmap that is one copy, in its pixels; positive size.</param>
    /// <param name="tiling">The map from the cell's pixels to path units: its scale sizes a copy, its offset places a copy's corner, and it may turn or skew the pattern.</param>
    /// <param name="opacity">An opacity the pattern is multiplied by, from 0 to 1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="bitmap"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source is not positive and finite, or the transform or the opacity is not finite.</exception>
    public static PaintBrush Pattern(Bitmap bitmap, Rect source, AffineTransform tiling, float opacity = 1) =>
        Image(bitmap, source, tiling, BrushWrap.Repeat, BrushWrap.Repeat, false, opacity);

    /// <summary>
    /// A fill with a picture repeated both ways as a pattern: one copy, scaled to <paramref name="tileSize"/> path units, has its top-left
    /// corner at <paramref name="origin"/>, and the copies tile the plane from there.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="textureSize">The size of the picture, in texels, from the texture's top-left corner; positive.</param>
    /// <param name="tileSize">The size of one copy in path units; positive.</param>
    /// <param name="origin">Where a copy's top-left corner is, in path units.</param>
    /// <param name="nearest">Whether to read the nearest texel instead of mixing the four about the position.</param>
    /// <param name="opacity">An opacity the pattern is multiplied by, from 0 to 1.</param>
    /// <param name="straightAlpha">Whether the texture's alpha is straight rather than premultiplied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is not positive and finite, the origin or the opacity is not finite.</exception>
    public static PaintBrush Pattern(TextureId texture, Size textureSize, Size tileSize, Point origin,
        bool nearest = false, float opacity = 1, bool straightAlpha = false)
    {
        if (!(tileSize.Width > 0 && tileSize.Height > 0 && float.IsFinite(tileSize.Width) && float.IsFinite(tileSize.Height)))
            throw new ArgumentOutOfRangeException(nameof(tileSize), "A pattern's tile size must be positive and finite.");
        if (!(textureSize.Width > 0 && textureSize.Height > 0))
            throw new ArgumentOutOfRangeException(nameof(textureSize), "An image's size must be positive and finite.");
        return Image(texture, textureSize,
            new AffineTransform(tileSize.Width / textureSize.Width, 0, 0, tileSize.Height / textureSize.Height, origin.X, origin.Y),
            BrushWrap.Repeat, BrushWrap.Repeat, nearest, opacity, straightAlpha);
    }

    /// <summary>This brush's paint laid along a stroke instead of filling the shape.</summary>
    /// <param name="width">The stroke's width, in path units; a stroke no wider than zero paints nothing.</param>
    /// <param name="join">The shape of corners.</param>
    /// <param name="cap">The shape of open ends.</param>
    /// <param name="miterLimit">The miter limit; at least one.</param>
    public PaintBrush Stroked(float width, StrokeJoin join = StrokeJoin.Miter, StrokeCap cap = StrokeCap.Butt, float miterLimit = 4) =>
        new(in this, isStroke: true, new StrokeStyle(float.IsFinite(width) ? width : 0, join, cap, MathF.Max(1, miterLimit), Dash, IsNonScaling), Blur);

    /// <summary>A gradient's colour at a point in its units; the first stop's where the gradient does not reach.</summary>
    internal Color ColorAt(Point point)
    {
        float t = 0;
        if (_kind == PaintBrushKind.LinearGradient)
        {
            float dx = _map.M21 - _map.M11, dy = _map.M22 - _map.M12;
            t = ((point.X - _map.M11) * dx + (point.Y - _map.M12) * dy) / (dx * dx + dy * dy);
        }
        else if (_map.TryInvert(out AffineTransform inverse))
        {
            Point p = inverse.Map(point);
            if (_kind == PaintBrushKind.SweepGradient)
            {
                float angle = MathF.Atan2(p.Y, p.X) * (180 / MathF.PI);
                t = ((angle < 0 ? angle + 360 : angle) - _values.X) / (_values.Y - _values.X);
            }
            else
            {
                // The largest t whose circle, of centre f (1 - t) and radius r + t (1 - r), passes through the point; a radial
                // gradient is one with its focus at the centre and no focal radius.
                float fx = 0, fy = 0, r = 0;
                if (_kind == PaintBrushKind.FocalRadialGradient)
                    (fx, fy, r) = (_values.X, _values.Y, _values.Z);
                float x = p.X - fx, y = p.Y - fy;
                float a = fx * fx + fy * fy - (1 - r) * (1 - r), b = x * fx + y * fy - r * (1 - r), c = x * x + y * y - r * r;
                float root = MathF.Sqrt(MathF.Max(0, b * b - a * c));
                t = a == 0 ? -c / (2 * b) : MathF.Max((-b - root) / a, (-b + root) / a);
            }
        }

        ReadOnlySpan<GradientStop> stops = _stops;
        if (!(t > stops[0].Offset))
            return stops[0].Color;
        for (int i = 1; i < stops.Length; i++)
        {
            GradientStop from = stops[i - 1], to = stops[i];
            if (t < to.Offset)
                return Theming.Theme.LerpColor(from.Color, to.Color, (t - from.Offset) / (to.Offset - from.Offset));
        }

        return stops[^1].Color;
    }

    /// <summary>This brush's paint filling the shape, without its stroke.</summary>
    internal PaintBrush AsFill() => new(in this, isStroke: false, default, Blur);

    /// <summary>This brush with its stroke cut into dashes; it has no effect on a fill.</summary>
    /// <param name="dash">The dashes, in the stroke width's units, or <see langword="null"/> for a solid stroke.</param>
    public PaintBrush Dashed(DashPattern? dash) =>
        new(in this, IsStroke, new StrokeStyle(StrokeWidth, StrokeJoin, StrokeCap, MiterLimit, dash, IsNonScaling), Blur);

    /// <summary>
    /// This brush with its stroke's width and dashes in the window's logical pixels whatever scales the path, as SVG's
    /// <c>vector-effect: non-scaling-stroke</c> (see <see cref="PaintContext.StrokePath(VectorPath, Point, float, Color, float, StrokeJoin, StrokeCap, float, DashPattern, bool)"/>);
    /// it has no effect on a fill.
    /// </summary>
    /// <param name="nonScaling">Whether the stroke does not scale; <see langword="false"/> gives the stroke in path units back.</param>
    public PaintBrush NonScaling(bool nonScaling = true) =>
        new(in this, IsStroke, new StrokeStyle(StrokeWidth, StrokeJoin, StrokeCap, MiterLimit, Dash, nonScaling), Blur);

    /// <summary>
    /// This brush as a Gaussian-blurred silhouette: a path painted with it (<see cref="PaintContext.DrawPath(PathBuilder, Point, float, in PaintBrush)"/>,
    /// <see cref="PaintContext.FillRect(Rect, CornerRadii, in PaintBrush)"/>) is drawn as a soft copy of itself, at the same place, in
    /// the brush's colour, as a text halo's blur is. The brush's stroke, if it has one, is what blurs.
    /// </summary>
    /// <param name="sigma">
    /// The standard deviation of the blur, in path units like a stroke's width; zero is a sharp brush.
    /// The peak of a blurred shape thinner than the blur is lower than the colour's alpha.
    /// </param>
    /// <exception cref="ArgumentException">The brush is not a solid colour: only solid brushes blur.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sigma"/> is negative or not finite.</exception>
    public PaintBrush Blurred(float sigma)
    {
        if (!float.IsFinite(sigma) || sigma < 0)
            throw new ArgumentOutOfRangeException(nameof(sigma), "A blur's sigma must be finite and not negative.");
        if (sigma > 0 && Kind != PaintBrushKind.Solid)
            throw new ArgumentException("Only a solid brush can be blurred.", nameof(sigma));
        return new(in this, IsStroke, _stroke, sigma);
    }

    private static void CheckPicture(Rect source, AffineTransform imageToLocal, BrushWrap wrapX, BrushWrap wrapY)
    {
        CheckTransform(imageToLocal);
        if (!(source.Width > 0 && source.Height > 0 && float.IsFinite(source.X) && float.IsFinite(source.Y) &&
              float.IsFinite(source.Width) && float.IsFinite(source.Height)))
            throw new ArgumentOutOfRangeException(nameof(source), "An image's size must be positive and finite.");
        if (wrapX > BrushWrap.Mirror)
            throw new ArgumentOutOfRangeException(nameof(wrapX));
        if (wrapY > BrushWrap.Mirror)
            throw new ArgumentOutOfRangeException(nameof(wrapY));
    }

    private static void CheckTransform(AffineTransform transform)
    {
        CheckFinite(transform.M11, nameof(transform));
        CheckFinite(transform.M12, nameof(transform));
        CheckFinite(transform.M21, nameof(transform));
        CheckFinite(transform.M22, nameof(transform));
        CheckFinite(transform.OffsetX, nameof(transform));
        CheckFinite(transform.OffsetY, nameof(transform));
    }

    private static void CheckFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, "A gradient's geometry must be finite.");
    }

    private static float Opacity01(float opacity) =>
        float.IsFinite(opacity) ? Math.Clamp(opacity, 0, 1) : throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be finite.");

    private static void CheckStops(ReadOnlySpan<GradientStop> stops)
    {
        if (stops.IsEmpty)
            throw new ArgumentException("A gradient needs at least one stop.", nameof(stops));
        for (int i = 1; i < stops.Length; i++)
        {
            if (!(stops[i].Offset >= stops[i - 1].Offset))
                throw new ArgumentException("A gradient's stops must be in order of offset.", nameof(stops));
        }
    }

    /// <summary>The paint kind.</summary>
    public PaintBrushKind Kind => _kind;

    /// <summary>The colour for a <see cref="PaintBrushKind.Solid"/> brush.</summary>
    public Color Color => _kind == PaintBrushKind.Solid ? new Color(_values.X, _values.Y, _values.Z, _values.W) : default;

    /// <summary>The colour of a <see cref="PaintBrushKind.Solid"/> brush at its opacity: what it paints.</summary>
    internal Color SolidColor => new(_values.X, _values.Y, _values.Z, _values.W * _opacity);

    /// <summary>The standard deviation, in path units, of the Gaussian blur a solid brush is drawn with (<see cref="Blurred"/>); zero for a sharp brush.</summary>
    public float Blur => _blur;

    /// <summary>An overall opacity multiplier from 0 to 1 applied to the brush.</summary>
    public float Opacity => _opacity;

    /// <summary>The sorted colour stops for a gradient brush; empty for a solid brush.</summary>
    public ReadOnlySpan<GradientStop> Stops => _stops;

    /// <summary>For <see cref="PaintBrushKind.LinearGradient"/>, the start point at offset 0 in path units.</summary>
    public Point GradientStart => _kind == PaintBrushKind.LinearGradient ? new Point(_map.M11, _map.M12) : default;

    /// <summary>For <see cref="PaintBrushKind.LinearGradient"/>, the end point at offset 1 in path units.</summary>
    public Point GradientEnd => _kind == PaintBrushKind.LinearGradient ? new Point(_map.M21, _map.M22) : default;

    /// <summary>
    /// For <see cref="PaintBrushKind.FocalRadialGradient"/>, the centre of the focal circle (offset 0) in the unit circle's
    /// space, the one <see cref="RadialTransform"/> maps to path units.
    /// </summary>
    public Point FocalPoint => _kind == PaintBrushKind.FocalRadialGradient ? new Point(_values.X, _values.Y) : default;

    /// <summary>For <see cref="PaintBrushKind.FocalRadialGradient"/>, the radius of the focal circle in the unit circle's space; not negative.</summary>
    public float FocalRadius => _kind == PaintBrushKind.FocalRadialGradient ? _values.Z : 0;

    /// <summary>
    /// For <see cref="PaintBrushKind.SweepGradient"/>, the angle of offset 0, in degrees clockwise from the positive x axis of
    /// the space <see cref="RadialTransform"/> maps to path units (its origin is the centre).
    /// </summary>
    public float StartAngle => _kind == PaintBrushKind.SweepGradient ? _values.X : 0;

    /// <summary>For <see cref="PaintBrushKind.SweepGradient"/>, the angle of offset 1, in degrees, measured as <see cref="StartAngle"/> is.</summary>
    public float EndAngle => _kind == PaintBrushKind.SweepGradient ? _values.Y : 0;

    /// <summary>
    /// For a <see cref="PaintBrushKind.Image"/> brush made from a <see cref="Graphics.Bitmap"/>, that bitmap; <see langword="null"/>
    /// for one made from a texture. Its <see cref="ImageSource"/> is then in the bitmap's own pixels, and <see cref="Texture"/> is
    /// not set: the paint context finds the bitmap's place in its image atlas when it draws.
    /// </summary>
    public Bitmap? Bitmap => _bitmap;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, the texture the picture is read from.</summary>
    public TextureId Texture => _texture;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, the texels of <see cref="Texture"/> that hold the picture (its size is the picture's).</summary>
    public Rect ImageSource => _kind == PaintBrushKind.Image ? new Rect(_values.X, _values.Y, _values.Z, _values.W) : default;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, the picture's size in texels.</summary>
    public Size TextureSize => new(ImageSource.Width, ImageSource.Height);

    /// <summary>For <see cref="PaintBrushKind.Image"/>, what is read left and right of the picture.</summary>
    public BrushWrap WrapX => _wrapX;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, what is read above and below the picture.</summary>
    public BrushWrap WrapY => _wrapY;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, whether the nearest texel is read instead of a mix of four.</summary>
    public bool Nearest => _nearest;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, whether the texture's alpha is straight rather than premultiplied.</summary>
    public bool StraightAlpha => _straightAlpha;

    /// <summary>For <see cref="PaintBrushKind.Image"/>, the map from the picture's texels to path units (the same value as <see cref="RadialTransform"/>).</summary>
    public AffineTransform ImageTransform => RadialTransform;

    /// <summary>
    /// For <see cref="PaintBrushKind.RadialGradient"/>, <see cref="PaintBrushKind.FocalRadialGradient"/> and
    /// <see cref="PaintBrushKind.SweepGradient"/>, the map from the gradient's unit circle (centre <c>(0, 0)</c>, at
    /// offset 0; radius 1, at offset 1) to path units: the SVG <c>gradientTransform</c> of a <c>userSpaceOnUse</c> gradient.
    /// </summary>
    public AffineTransform RadialTransform => _kind == PaintBrushKind.LinearGradient ? default : _map;

    /// <summary><see langword="true"/> to stroke the path; <see langword="false"/> to fill it with <see cref="PaintPath.FillRule"/>.</summary>
    public bool IsStroke => _isStroke;

    /// <summary>The stroke when <see cref="IsStroke"/> is <see langword="true"/>; without a width for a fill.</summary>
    [UnscopedRef]
    internal ref readonly StrokeStyle Stroke => ref _stroke;

    /// <summary>The stroke width when <see cref="IsStroke"/> is <see langword="true"/>: in path units, or in logical pixels when <see cref="IsNonScaling"/>.</summary>
    public float StrokeWidth => _stroke.Width;

    /// <summary>The corner join style when <see cref="IsStroke"/> is <see langword="true"/>.</summary>
    public StrokeJoin StrokeJoin => _stroke.Join;

    /// <summary>The end cap style when <see cref="IsStroke"/> is <see langword="true"/>.</summary>
    public StrokeCap StrokeCap => _stroke.Cap;

    /// <summary>The miter limit ratio when <see cref="IsStroke"/> is <see langword="true"/>.</summary>
    public float MiterLimit => _stroke.MiterLimit;

    /// <summary>The dashes the stroke is cut into, in the width's units, when <see cref="IsStroke"/> is <see langword="true"/>; <see langword="null"/> for a solid stroke.</summary>
    public DashPattern? Dash => _stroke.Dash;

    /// <summary>
    /// Whether the stroke's width and dashes are in the window's logical pixels instead of path units, whatever transforms
    /// the path, as SVG's <c>vector-effect: non-scaling-stroke</c> (<see cref="NonScaling"/>).
    /// </summary>
    public bool IsNonScaling => _stroke.NonScaling;
}

/// <summary>Describes an isolated compositing layer passed to <see cref="IPaintSink.PushLayer"/>.</summary>
public readonly ref struct PaintLayer
{
    internal PaintLayer(
        bool hasBounds,
        Rect bounds,
        CornerRadii cornerRadii,
        float opacity,
        ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters,
        BlendMode blendMode = BlendMode.Normal,
        LayerOperator? layerOperator = null)
    {
        BlendMode = blendMode;
        Operator = layerOperator;
        HasBounds = hasBounds;
        Bounds = bounds;
        CornerRadii = cornerRadii;
        Opacity = opacity;
        Passes = passes;
        Parameters = parameters;
    }

    /// <summary>A plain layer without bounds.</summary>
    internal PaintLayer(float opacity)
    {
        this = default;
        Opacity = opacity;
    }

    /// <summary>Whether the layer is confined to <see cref="Bounds"/> and <see cref="CornerRadii"/>.</summary>
    public bool HasBounds { get; }

    /// <summary>When <see cref="HasBounds"/> is <see langword="true"/>, the layer bounds relative to the enclosing node in logical pixels.</summary>
    public Rect Bounds { get; }

    /// <summary>When <see cref="HasBounds"/> is <see langword="true"/>, the corner radii confining the layer.</summary>
    public CornerRadii CornerRadii { get; }

    /// <summary>The opacity applied when compositing the layer, from 0 to 1.</summary>
    public float Opacity { get; }

    /// <summary>
    /// How the layer is combined with what is behind it. A layer with a mode other than <see cref="BlendMode.Normal"/>
    /// has <see cref="HasBounds"/> set and no <see cref="Passes"/>: the mode is the whole effect.
    /// </summary>
    public BlendMode BlendMode { get; }

    /// <summary>
    /// The operator that composites the layer with what is behind it, replacing it inside the layer's bounds (see
    /// <see cref="LayerOperator"/>), or <see langword="null"/> for any other layer. A layer with an operator has
    /// <see cref="HasBounds"/> set, <see cref="BlendMode.Normal"/> and no <see cref="Passes"/>: the operator is the
    /// whole effect.
    /// </summary>
    public LayerOperator? Operator { get; }

    /// <summary>The ordered effect passes applied by the layer; empty for a plain opacity group, a blended layer or an operator layer.</summary>
    public ReadOnlySpan<EffectPass> Passes { get; }

    /// <summary>The <see cref="Vector4"/> parameters referenced by shader passes in <see cref="Passes"/>.</summary>
    public ReadOnlySpan<Vector4> Parameters { get; }
}

/// <summary>
/// A shown transform passed to <see cref="IPaintSink.PushTransform"/>: an affine map of the logical coordinates
/// relative to the enclosing node (those every command inside it uses), applied to what the commands up to the matching
/// <see cref="IPaintSink.PopTransform"/> draw.
/// </summary>
public readonly struct PaintTransform : IEquatable<PaintTransform>
{
    /// <summary>Creates a paint transform from its map.</summary>
    /// <param name="matrix">The map, in logical pixels relative to the enclosing node.</param>
    public PaintTransform(AffineTransform matrix) => Matrix = matrix;

    /// <summary>
    /// Creates the paint transform of a translation and a uniform scale about a pivot: a point <c>p</c> is shown at
    /// <c>pivot + scale · (p − pivot) + translation</c>.
    /// </summary>
    /// <param name="translation">The translation in logical pixels.</param>
    /// <param name="scale">The scale factor.</param>
    /// <param name="pivot">The point the scale is applied about, relative to the enclosing node in logical pixels.</param>
    public PaintTransform(Point translation, float scale, Point pivot)
        : this(new AffineTransform(scale, 0, 0, scale,
            pivot.X * (1 - scale) + translation.X, pivot.Y * (1 - scale) + translation.Y))
    {
    }

    /// <summary>The map, in logical pixels relative to the enclosing node.</summary>
    public AffineTransform Matrix { get; }

    /// <inheritdoc/>
    public bool Equals(PaintTransform other) => Matrix.Equals(other.Matrix);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PaintTransform other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Matrix.GetHashCode();

    /// <summary>Whether two transforms are equal.</summary>
    public static bool operator ==(PaintTransform left, PaintTransform right) => left.Equals(right);

    /// <summary>Whether two transforms differ.</summary>
    public static bool operator !=(PaintTransform left, PaintTransform right) => !left.Equals(right);
}
