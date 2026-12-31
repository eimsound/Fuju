using System.Runtime.InteropServices;

namespace Fuju.Graphics;

/// <summary>
/// The kinds of primitive a scene can hold.
/// </summary>
/// <remarks>
/// Within one draw order, kinds are drawn in the order they are declared here: <see cref="ShadowPrimitive"/>,
/// <see cref="Quad"/>, <see cref="Underline"/>, <see cref="MonoSprite"/>, <see cref="PolySprite"/>,
/// <see cref="Layer"/>, <see cref="Path"/>. The numeric values identify the kinds and never change; they are not that order.
/// </remarks>
public enum PrimitiveKind : byte
{
    /// <summary>A blurred rounded rectangle cast by a box, outside it or inside it. See <see cref="ShadowPrimitive"/>.</summary>
    Shadow = 2,

    /// <summary>A filled rectangle with optional rounded corners and border.</summary>
    Quad = 0,

    /// <summary>A straight or wavy line, such as a text decoration. See <see cref="Graphics.Underline"/>.</summary>
    Underline = 3,

    /// <summary>A single-channel coverage mask, such as a glyph, tinted with one colour.</summary>
    MonoSprite = 1,

    /// <summary>A rectangle textured from a colour texture, such as an image or a colour glyph. See <see cref="Graphics.PolySprite"/>.</summary>
    PolySprite = 4,

    /// <summary>An offscreen layer composited back into its parent. See <see cref="LayerComposite"/>.</summary>
    Layer = 5,

    /// <summary>A filled path: triangles the GPU covers with four samples per pixel. See <see cref="PathFill"/>.</summary>
    Path = 6,
}

/// <summary>Identifies a texture owned by a renderer. Zero is never a valid texture.</summary>
public readonly struct TextureId : IEquatable<TextureId>
{
    /// <summary>Wraps a renderer's texture number.</summary>
    /// <param name="Value">The renderer's number for the texture.</param>
    public TextureId(uint Value) => this.Value = Value;

    /// <summary>The renderer's number for the texture.</summary>
    public uint Value { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextureId other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextureId other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Value;

    /// <summary>Whether two ids are equal.</summary>
    public static bool operator ==(TextureId left, TextureId right) => left.Value == right.Value;

    /// <summary>Whether two ids differ.</summary>
    public static bool operator !=(TextureId left, TextureId right) => left.Value != right.Value;
}

/// <summary>The pixel layout of a renderer texture.</summary>
public enum TextureFormat : byte
{
    /// <summary>One 8-bit coverage channel. Used for glyph masks.</summary>
    Alpha8,

    /// <summary>Four 8-bit channels in red, green, blue, alpha order, with straight alpha.</summary>
    Rgba8,

    /// <summary>
    /// Four 8-bit channels in red, green, blue, alpha order, with premultiplied alpha. Stored exactly like
    /// <see cref="Rgba8"/>; only the meaning of the values differs. <see cref="PolySprite"/> samples these.
    /// </summary>
    Rgba8Premultiplied,
}

/// <summary>
/// A filled rectangle. All coordinates are in device pixels with the origin at the top-left of the surface.
/// </summary>
/// <remarks>
/// The layout is shared with every shading language the renderers use: 96 bytes, with each
/// four-float member starting at a multiple of 16 bytes. Renderers copy arrays of this struct
/// straight into GPU buffers, so the layout must not change without changing every shader.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 96)]
public struct Quad : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The layer the quad belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => Bounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => default;

    readonly Rect IScenePrimitive.SampledSource => default;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    private uint _reserved1;

    /// <summary>The rectangle to fill.</summary>
    public Rect Bounds;

    /// <summary>The fill colour.</summary>
    public Color Background;

    /// <summary>The border colour. Ignored where the border width is zero.</summary>
    public Color BorderColor;

    /// <summary>The corner radii.</summary>
    public CornerRadii CornerRadii;

    /// <summary>The border width on each side. The border is drawn inside <see cref="Bounds"/>.</summary>
    public Edges BorderWidths;
}

/// <summary>
/// A rectangle textured with a single-channel coverage mask and tinted with one colour.
/// All coordinates are in device pixels.
/// </summary>
/// <remarks>64 bytes; see <see cref="Quad"/> for the layout rules.</remarks>
[StructLayout(LayoutKind.Sequential, Size = 64)]
public struct MonoSprite : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The texture holding the mask. Sprites are batched per texture.</summary>
    public TextureId Texture;

    /// <summary>The layer the sprite belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => Bounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => Texture;

    readonly Rect IScenePrimitive.SampledSource => Source;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>Where the sprite is drawn.</summary>
    public Rect Bounds;

    /// <summary>The tint. The mask's coverage multiplies its alpha.</summary>
    public Color Color;

    /// <summary>The source rectangle inside the texture, in texels.</summary>
    public Rect Source;
}

/// <summary>
/// The shadow of a rounded box: a rounded rectangle blurred with a Gaussian, drawn outside the box
/// (a drop shadow) or inside it (an inset shadow). All coordinates are in device pixels.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Bounds"/> and <see cref="CornerRadii"/> describe the box that casts the shadow;
/// <see cref="ShapeBounds"/> and <see cref="ShapeRadii"/> the shape that is blurred: the box moved by
/// the shadow's offset and grown (or, for an inset shadow, shrunk) by its spread. A drop shadow is the
/// blurred shape with the box cut out, as in CSS, so it never shows through a translucent box. An inset
/// shadow is the box minus the blurred shape, confined to the box.
/// </para>
/// <para>
/// The blur is computed analytically in the fragment stage, without an offscreen pass: exactly along x,
/// and along y with exact Gaussian weights over narrow bands of the shape's corners.
/// 112 bytes; see <see cref="Quad"/> for the layout rules.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 112)]
public struct ShadowPrimitive : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The layer the shadow belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => PaintBounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => default;

    readonly Rect IScenePrimitive.SampledSource => default;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>Non-zero for an inset shadow.</summary>
    public uint Inset;

    /// <summary>The box that casts the shadow.</summary>
    public Rect Bounds;

    /// <summary>The box's corner radii.</summary>
    public CornerRadii CornerRadii;

    /// <summary>The shape that is blurred: the box offset and spread.</summary>
    public Rect ShapeBounds;

    /// <summary>The corner radii of <see cref="ShapeBounds"/>.</summary>
    public CornerRadii ShapeRadii;

    /// <summary>The shadow's colour, straight alpha.</summary>
    public Color Color;

    /// <summary>The standard deviation of the blur, in device pixels. Zero draws the shape sharp.</summary>
    public float Sigma;

    private float _reserved0;
    private float _reserved1;
    private float _reserved2;

    /// <summary>The rectangle the shadow can colour, which is also the rectangle it is drawn over.</summary>
    /// <remarks>The box for an inset shadow; the shape grown by three standard deviations and a pixel otherwise.</remarks>
    public readonly Rect PaintBounds
    {
        get
        {
            if (Inset != 0)
                return Bounds;
            float margin = 3 * Sigma + 1;
            return new Rect(ShapeBounds.X - margin, ShapeBounds.Y - margin, ShapeBounds.Width + 2 * margin, ShapeBounds.Height + 2 * margin);
        }
    }
}

/// <summary>
/// A straight or wavy line, such as an underline, a strikethrough or a spelling squiggle.
/// All coordinates are in device pixels.
/// </summary>
/// <remarks>
/// A straight line fills <see cref="Bounds"/>. A wavy line is the curve
/// <c>y = c + Amplitude · sin(2π (x − Bounds.X) / Wavelength)</c>, where <c>c</c> is the vertical middle
/// of <see cref="Bounds"/>, stroked <see cref="Thickness"/> wide and confined to <see cref="Bounds"/>,
/// which should be at least <c>2 · Amplitude + Thickness</c> tall.
/// 64 bytes; see <see cref="Quad"/> for the layout rules.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 64)]
public struct Underline : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>Non-zero for a wavy line.</summary>
    public uint Wavy;

    /// <summary>The layer the line belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => Bounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => default;

    readonly Rect IScenePrimitive.SampledSource => default;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>The rectangle the line occupies.</summary>
    public Rect Bounds;

    /// <summary>The line's colour, straight alpha.</summary>
    public Color Color;

    /// <summary>The stroke width of a wavy line, in device pixels. Unused for a straight line.</summary>
    public float Thickness;

    /// <summary>How far a wavy line swings from its centre, in device pixels.</summary>
    public float Amplitude;

    /// <summary>The length of one period of a wavy line, in device pixels.</summary>
    public float Wavelength;

    private float _reserved0;
}

/// <summary>
/// A rectangle textured from a colour texture (an image or a colour glyph), with an optional tint,
/// rounded corners and nearest-texel sampling. All coordinates are in device pixels.
/// </summary>
/// <remarks>
/// The texture holds RGBA, premultiplied unless <see cref="Alpha"/> says otherwise. Each texel is
/// multiplied by <see cref="Tint"/>: its colour channels by the tint's colour and all four by the tint's
/// alpha, so white with alpha <c>a</c> draws the texture at opacity <c>a</c>. Sampling is bilinear
/// (trilinear on textures with mipmaps) and never reads outside <see cref="Source"/>, unless
/// <see cref="Nearest"/> is set.
/// 96 bytes; see <see cref="Quad"/> for the layout rules.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 96)]
public struct PolySprite : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The texture. Sprites are batched per texture.</summary>
    public TextureId Texture;

    /// <summary>The layer the sprite belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => Bounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => Texture;

    readonly Rect IScenePrimitive.SampledSource => Source;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>Where the sprite is drawn.</summary>
    public Rect Bounds;

    /// <summary>The source rectangle inside the texture, in texels.</summary>
    public Rect Source;

    /// <summary>The corner radii of <see cref="Bounds"/>.</summary>
    public CornerRadii CornerRadii;

    /// <summary>The tint, straight alpha. White draws the texture as it is.</summary>
    public Color Tint;

    /// <summary>Non-zero to sample the nearest texel instead of filtering, for pixel art or exact copies.</summary>
    public uint Nearest;

    /// <summary>
    /// How <see cref="Source"/> is turned or mirrored to fill <see cref="Bounds"/>: a quarter turn shows the source's
    /// rows as columns. <see cref="CornerRadii"/> stay on the corners of <see cref="Bounds"/>.
    /// </summary>
    public ImageOrientation Orientation;

    /// <summary>What the texture's fourth channel holds; premultiplied colour by default.</summary>
    public TextureAlpha Alpha;

    private uint _reserved0;
}

/// <summary>What the fourth channel of a texture a sprite draws holds.</summary>
public enum TextureAlpha : uint
{
    /// <summary>Alpha, by which the colour channels are already multiplied.</summary>
    Premultiplied = 0,

    /// <summary>Alpha, by which the colour channels are not multiplied: the renderer multiplies them as it samples.</summary>
    Straight = 1,

    /// <summary>Nothing: the texture is opaque, and whatever the channel holds (the unused byte of RGB32, say) is not read.</summary>
    Opaque = 2,
}

/// <summary>
/// A path: triangles drawn with four samples per pixel, filled with one colour or painted shape by shape. All coordinates
/// are in device pixels.
/// </summary>
/// <remarks>
/// <para>
/// The path is <see cref="PieceCount"/> pieces of <see cref="Scene.PathPieces"/> from <see cref="PieceStart"/>, each a
/// run of triangles filled under its own rule (see <see cref="PathPiece"/>). Their points are consecutive in
/// <see cref="Scene.PathVertices"/> from <see cref="VertexStart"/>, three to a triangle, relative to the top-left corner of
/// <see cref="Bounds"/>, which holds them all.
/// </para>
/// <para>
/// A renderer decides coverage at the four standard sample positions of 4x multisampling, (0.375, 0.125), (0.875, 0.375),
/// (0.125, 0.625) and (0.625, 0.875) of each pixel, after mapping the points through the clip entry's transform.
/// </para>
/// <para>
/// When its pieces have no paints, the path is filled with <see cref="Color"/>: at each sample, every piece in turn makes
/// the coverage <c>alpha + coverage · (1 − alpha)</c> where its triangles fill the sample, and the colour is drawn at the
/// mean of the four. When they have paints (<see cref="PathPiece.PaintCount"/>, from <see cref="PaintStart"/> in
/// <see cref="Scene.PathPaints"/>), the path is a colour path: every piece in turn draws its paints in order where its
/// triangles fill a sample, each blended over what is there (see <see cref="PathPaint"/>), into a picture of the path
/// of its own, which is drawn at the mean of the four samples with the alpha of <see cref="Color"/>.
/// </para>
/// <para>
/// GPU renderers draw the coverage or the picture of every path of a frame into textures of their own first (multisampled
/// passes with a stencil, then a resolve) and then draw each path in the scene's order like a sprite. A renderer's copy
/// holds, in place of <see cref="PieceStart"/>, <see cref="VertexStart"/> and <see cref="PaintStart"/> (which only the
/// scene needs), whether the path is a colour path, the layer of the texture that holds it, and the offset from a pixel of
/// the target to the texel that holds that pixel, in the last two words (see <see cref="PathCoverageLayout"/>). 64 bytes;
/// see <see cref="Quad"/> for the layout rules.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 64)]
public struct PathFill : IScenePrimitive
{
    /// <summary>The draw order. Assigned by the scene; callers leave it zero.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The number of pieces. Assigned by the scene.</summary>
    public uint PieceCount;

    /// <summary>The layer the path belongs to. Assigned by the scene; shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => Bounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    /// <summary>What <see cref="IScenePrimitive.SampledTexture"/> is when the path's paints read several textures: the paints tell which.</summary>
    internal static readonly TextureId SeveralTextures = new(uint.MaxValue);

    // The texture its image paints read, or SeveralTextures, in the scene's copy; a renderer's copy uses the word for its offset (SetCoverage).
    readonly TextureId IScenePrimitive.SampledTexture => new(_rendererY);

    // Any texel of the texture: a path's paints may read any part of it.
    readonly Rect IScenePrimitive.SampledSource => _rendererY == 0 ? default : WholeTexture;

    internal static Rect WholeTexture => new(0, 0, 1e6f, 1e6f);

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>A rectangle that holds every triangle; their points are relative to its top-left corner.</summary>
    public Rect Bounds;

    /// <summary>
    /// The colour, straight alpha, which the path's coverage multiplies the alpha of; of a colour path, only the alpha
    /// counts, multiplying its picture.
    /// </summary>
    public Color Color;

    /// <summary>The index of the first piece in <see cref="Scene.PathPieces"/>. Assigned by the scene.</summary>
    public uint PieceStart;

    /// <summary>The index of the first point in <see cref="Scene.PathVertices"/>. Assigned by the scene.</summary>
    public uint VertexStart;

    /// <summary>The index of the first paint in <see cref="Scene.PathPaints"/>. Assigned by the scene.</summary>
    public uint PaintStart;

    private uint _rendererY;

    /// <summary>
    /// Writes into a renderer's copy whether the path is a colour path, the layer of the texture that holds it and its
    /// offset (see <see cref="PathCoverageLayout"/>).
    /// </summary>
    internal void SetCoverage(bool color, int layer, Point offset)
    {
        PieceStart = color ? 1u : 0u;
        VertexStart = (uint)layer;
        PaintStart = BitConverter.SingleToUInt32Bits(offset.X);
        _rendererY = BitConverter.SingleToUInt32Bits(offset.Y);
    }

    /// <summary>Records in the scene's copy the texture its paints read, or <see cref="SeveralTextures"/>, so that changed texels damage the path (<see cref="IScenePrimitive.SampledTexture"/>).</summary>
    internal void SetSampled(TextureId texture) => _rendererY = texture.Value;
}

/// <summary>
/// One piece of a <see cref="PathFill"/>: a run of triangles filled under one rule, either drawn at one alpha over the
/// pieces before it, as an SVG renderer paints separate paths of one colour, or painted with its paints, as one shape of a
/// colour path.
/// </summary>
/// <remarks>16 bytes.</remarks>
[StructLayout(LayoutKind.Sequential, Size = 16)]
public struct PathPiece : IEquatable<PathPiece>
{
    /// <summary>The bit of <see cref="Flags"/> that fills by the even-odd rule instead of the non-zero rule.</summary>
    public const uint EvenOddFlag = 1;

    /// <summary>The number of points of its triangles, three per triangle.</summary>
    public uint VertexCount;

    /// <summary>How its triangles are filled: <see cref="EvenOddFlag"/> or zero.</summary>
    public uint Flags;

    /// <summary>The coverage it adds where it fills, from 0 to 1, drawn over the pieces before it; unused when it has paints.</summary>
    public float Alpha;

    /// <summary>
    /// The number of its paints, which follow those of the pieces before it in <see cref="Scene.PathPaints"/> from the
    /// path's <see cref="PathFill.PaintStart"/>; zero in a path filled with one colour.
    /// </summary>
    public uint PaintCount;

    /// <summary>Creates a piece.</summary>
    /// <param name="vertexCount">The number of points of its triangles.</param>
    /// <param name="evenOdd">Whether it fills by the even-odd rule.</param>
    /// <param name="alpha">The coverage it adds where it fills.</param>
    public PathPiece(uint vertexCount, bool evenOdd, float alpha)
    {
        VertexCount = vertexCount;
        Flags = evenOdd ? EvenOddFlag : 0;
        Alpha = alpha;
        PaintCount = 0;
    }

    /// <summary>Creates a piece of a colour path.</summary>
    /// <param name="vertexCount">The number of points of its triangles.</param>
    /// <param name="evenOdd">Whether it fills by the even-odd rule.</param>
    /// <param name="paintCount">The number of its paints.</param>
    public PathPiece(uint vertexCount, bool evenOdd, uint paintCount)
    {
        VertexCount = vertexCount;
        Flags = evenOdd ? EvenOddFlag : 0;
        Alpha = 1;
        PaintCount = paintCount;
    }

    /// <inheritdoc/>
    public readonly bool Equals(PathPiece other) =>
        VertexCount == other.VertexCount && Flags == other.Flags && Alpha.Equals(other.Alpha) && PaintCount == other.PaintCount;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is PathPiece other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(VertexCount, Flags, Alpha, PaintCount);

    /// <summary>Whether two pieces are equal.</summary>
    public static bool operator ==(PathPiece left, PathPiece right) => left.Equals(right);

    /// <summary>Whether two pieces differ.</summary>
    public static bool operator !=(PathPiece left, PathPiece right) => !left.Equals(right);
}

/// <summary>What a paint of a <see cref="PathPiece"/> draws where the piece fills (see <see cref="PathPaint"/>).</summary>
public enum PathPaintKind : uint
{
    /// <summary><see cref="PathPaint.Color"/>.</summary>
    Solid = 0,

    /// <summary>A linear gradient: the stops at <c>t = A·x + B·y + C</c>.</summary>
    LinearGradient = 1,

    /// <summary>A radial gradient: the stops at <c>t = |(A·x + C·y + E, B·x + D·y + F)|</c>.</summary>
    RadialGradient = 2,

    /// <summary>
    /// A drop shadow of the piece in <see cref="PathPaint.Color"/>: its silhouette moved by (<see cref="PathPaint.A"/>,
    /// <see cref="PathPaint.B"/>) pixels and blurred with a standard deviation of <see cref="PathPaint.C"/> pixels.
    /// </summary>
    Shadow = 3,

    /// <summary>
    /// A radial gradient with a focal circle (a two-point conical gradient: SVG's <c>fx</c>, <c>fy</c> and <c>fr</c>, Lottie's
    /// highlight). <see cref="PathPaint.A"/> … <see cref="PathPaint.F"/> map a pixel to <c>g</c> as for
    /// <see cref="RadialGradient"/>, whose end circle is the unit circle at the origin; (<see cref="PathPaint.G"/>,
    /// <see cref="PathPaint.H"/>) is the focal circle's centre and <see cref="PathPaint.I"/> its radius, in that space. The
    /// stops are at the largest <c>t</c> whose circle, centred at <c>(G, H) · (1 − t)</c> with radius
    /// <c>I + t · (1 − I)</c> (not negative), passes through <c>g</c>; a pixel no such circle reaches is not painted.
    /// </summary>
    FocalRadialGradient = 4,

    /// <summary>
    /// A sweep (conic) gradient: <see cref="PathPaint.A"/> … <see cref="PathPaint.F"/> map a pixel to <c>g</c> as for
    /// <see cref="RadialGradient"/>, the centre being the origin, and the stops are at
    /// <c>t = (θ − G) / (H − G)</c>, θ being the angle of <c>g</c> from the positive x axis in radians, from 0 up to 2π
    /// (it grows clockwise on the screen, y pointing down), and <see cref="PathPaint.G"/> and <see cref="PathPaint.H"/> the
    /// start and end angles in radians.
    /// </summary>
    SweepGradient = 5,

    /// <summary>
    /// A picture: texels of <see cref="PathPaint.Texture"/> (premultiplied alpha, the format of <see cref="TextureFormat.Rgba8Premultiplied"/>
    /// images and of the image atlas, unless <see cref="PathPaint.I"/> is 1). <see cref="PathPaint.A"/> … <see cref="PathPaint.F"/> map a
    /// pixel <c>(x, y)</c> to a position in the picture's own texels, <c>u = A·x + C·y + E</c> and <c>v = B·x + D·y + F</c>, the
    /// picture being the <see cref="PathPaint.Source"/> rectangle of the texture and <c>(0, 0)</c> its top-left corner. Outside the
    /// picture <see cref="PathPaint.G"/> says what is read, per axis: bits 0 and 1 for <c>u</c>, bits 2 and 3 for <c>v</c>, each
    /// 0 for the nearest edge texel, 1 for the picture repeated and 2 for the picture repeated and mirrored every other time.
    /// <see cref="PathPaint.H"/> is 1 to read the texel the position falls in, and otherwise (bilinear) the four texels
    /// about it, weighted by how near they are; <see cref="PathPaint.I"/> is 1 when the texture's alpha is straight, in which case each texel
    /// is premultiplied before it is weighted. The paint's <see cref="PathPaint.Color"/> alpha multiplies the result. A texture
    /// that does not exist, or a source that is empty, paints nothing.
    /// </summary>
    Image = 6,
}

/// <summary>
/// One paint of a piece of a colour path (see <see cref="PathFill"/>): drawn where the piece fills a sample, blended over
/// what the paints and pieces before it drew there, except a shadow, which is drawn wherever it falls.
/// </summary>
/// <remarks>
/// <para>
/// A gradient's <c>t</c> is computed at the centre of each pixel, from its position <c>(x, y)</c> in device pixels
/// relative to the top-left corner of the path's <see cref="PathFill.Bounds"/> before the clip entry's transform, and
/// takes the colour of the stops (<see cref="StopCount"/> of <see cref="Scene.PathStops"/> from <see cref="StopStart"/>):
/// the first stop's colour up to its offset, the last stop's from its offset on, and between two stops the straight-alpha
/// mix of theirs; its alpha is then multiplied by <see cref="Color"/>'s. A shadow is the piece's silhouette (a pixel any
/// sample of which the piece fills counts as filled, one none of whose samples it fills as empty), moved by its offset and
/// blurred with a normalised Gaussian kernel of radius <c>min(64, ⌈3σ⌉ + 1)</c>, first along rows and then along columns,
/// the offset's fractions moving the kernel; its pixels' alpha is at most 1 and multiplies <see cref="Color"/>.
/// </para>
/// <para>
/// The clip entry's transform scales the shadow's offset and deviation with the path.
/// </para>
/// </remarks>
public struct PathPaint : IEquatable<PathPaint>
{
    /// <summary>What it draws.</summary>
    public PathPaintKind Kind;

    /// <summary>The colour, straight alpha: of a solid paint or a shadow, and the alpha that multiplies a gradient's.</summary>
    public Color Color;

    /// <summary>The index of the gradient's first stop in <see cref="Scene.PathStops"/>. Assigned by the scene.</summary>
    public uint StopStart;

    /// <summary>The number of the gradient's stops, at least one.</summary>
    public uint StopCount;

    /// <summary>A coefficient of the gradient's map (see <see cref="PathPaintKind"/>), or the shadow's x offset.</summary>
    public float A;

    /// <summary>A coefficient of the gradient's map, or the shadow's y offset.</summary>
    public float B;

    /// <summary>A coefficient of the gradient's map, or the shadow's standard deviation.</summary>
    public float C;

    /// <summary>A coefficient of a radial gradient's map.</summary>
    public float D;

    /// <summary>A coefficient of a radial gradient's map.</summary>
    public float E;

    /// <summary>A coefficient of a radial gradient's map.</summary>
    public float F;

    /// <summary>The x of a focal radial gradient's focal circle's centre, a sweep gradient's start angle in radians, or an image's wrap (see <see cref="PathPaintKind.Image"/>).</summary>
    public float G;

    /// <summary>The y of a focal radial gradient's focal circle's centre, a sweep gradient's end angle in radians, or 1 for an image read at the nearest texel.</summary>
    public float H;

    /// <summary>A focal radial gradient's focal radius, not negative, or 1 for an image whose alpha is straight.</summary>
    public float I;

    /// <summary>The texture an image paint reads; none for the other kinds. Damages the path's tiles when its texels change.</summary>
    public TextureId Texture;

    /// <summary>The rectangle of <see cref="Texture"/>, in texels, that holds an image paint's picture.</summary>
    public Rect Source;

    /// <summary>Whether a paint of this kind has stops.</summary>
    internal static bool IsGradient(PathPaintKind kind) => kind is PathPaintKind.LinearGradient or PathPaintKind.RadialGradient
        or PathPaintKind.FocalRadialGradient or PathPaintKind.SweepGradient;

    /// <inheritdoc/>
    public readonly bool Equals(PathPaint other) =>
        Kind == other.Kind && Color == other.Color && StopStart == other.StopStart && StopCount == other.StopCount &&
        A.Equals(other.A) && B.Equals(other.B) && C.Equals(other.C) && D.Equals(other.D) && E.Equals(other.E) && F.Equals(other.F) &&
        G.Equals(other.G) && H.Equals(other.H) && I.Equals(other.I) && Texture == other.Texture && Source == other.Source;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is PathPaint other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine((uint)Kind, Color, StopStart, StopCount, HashCode.Combine(A, B, C, D, E, F), HashCode.Combine(G, H, I, Texture, Source));

    /// <summary>Whether two paints are equal.</summary>
    public static bool operator ==(PathPaint left, PathPaint right) => left.Equals(right);

    /// <summary>Whether two paints differ.</summary>
    public static bool operator !=(PathPaint left, PathPaint right) => !left.Equals(right);
}

/// <summary>
/// Draws an offscreen layer's content back into the layer it was painted in: with one opacity for the
/// whole group, optionally confined to a rounded shape, and optionally running a backdrop/effect chain over
/// what is already behind it or its own content. All coordinates are in device pixels. Created by
/// <see cref="Scene.PopLayer"/>.
/// </summary>
/// <remarks>
/// <para>
/// For built-in composites in premultiplied colour, the result at a pixel is <c>(content + backdrop · (1 − content.a)) · Opacity ·
/// coverage</c>, blended over the target like every other primitive. <c>content</c> is the layer's
/// texture; <c>backdrop</c> is the target's own contents, as drawn so far (optionally processed through
/// <see cref="Effect"/>); <c>coverage</c> is the anti-aliased coverage of the shape (one without
/// <see cref="ShapeFlag"/>) times that of the clip.
/// </para>
/// <para>80 bytes; see <see cref="Quad"/> for the layout rules.</para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 80)]
public struct LayerComposite : IScenePrimitive
{
    /// <summary>Flag: <see cref="Bounds"/> and <see cref="CornerRadii"/> are a shape the result is confined to.</summary>
    public const uint ShapeFlag = 1;

    /// <summary>Flag: the composite reads the enclosing layer's backdrop.</summary>
    public const uint BackdropFlag = 2;

    /// <summary>Flag: the composite executes an effect chain in <see cref="Scene.LayerEffects"/>.</summary>
    public const uint EffectFlag = 4;

    /// <summary>Flag: the composite is masked by its layer's <see cref="LayerInfo.Mask"/> coverage.</summary>
    public const uint PathMaskFlag = 8;

    /// <summary>The draw order. Assigned by the scene.</summary>
    public uint Order;

    /// <summary>Index into the scene's clip table. Zero means not clipped.</summary>
    public uint Clip;

    /// <summary>The layer this composite is drawn into. Shaders ignore it.</summary>
    internal uint Layer;

    readonly uint IScenePrimitive.SortOrder => Order;

    readonly uint IScenePrimitive.SortLayer => Layer;

    readonly Rect IScenePrimitive.DrawnBounds => PaintBounds;

    readonly Rect IScenePrimitive.Anchor => Bounds;

    readonly uint IScenePrimitive.ClipIndex => Clip;

    readonly TextureId IScenePrimitive.SampledTexture => default;

    readonly Rect IScenePrimitive.SampledSource => default;

    void IScenePrimitive.Place(uint order, uint layer, uint clip)
    {
        Order = order;
        Layer = layer;
        Clip = clip;
    }

    /// <summary>The index in <see cref="Scene.Layers"/> of the layer whose content this draws.</summary>
    public uint Source;

    /// <summary>The region drawn: the shape if there is one, otherwise the content's bounds.</summary>
    public Rect Bounds;

    /// <summary>The corner radii of the shape; zero without one.</summary>
    public CornerRadii CornerRadii;

    /// <summary>
    /// The bounds of the layer's content, on whole device pixels. A renderer may make the layer's texture
    /// smaller by intersecting this with the target it is composited into.
    /// </summary>
    public Rect ContentBounds;

    /// <summary>The opacity applied to the whole group, from 0 to 1.</summary>
    public float Opacity;

    /// <summary>Total device-pixel margin outside <see cref="Bounds"/> read from the backdrop, when <see cref="BackdropFlag"/> is set.</summary>
    public float BackdropReach;

    /// <summary><see cref="ShapeFlag"/>, <see cref="BackdropFlag"/>, <see cref="EffectFlag"/> and <see cref="PathMaskFlag"/>.</summary>
    public uint Flags;

    /// <summary>One-based index into <see cref="Scene.LayerEffects"/> for the layer's effect chain, or zero for none.</summary>
    public uint Effect;

    /// <summary>The rectangle the composite reads or writes: <see cref="Bounds"/> (expanded to whole pixels when <see cref="PathMaskFlag"/> is set), grown by <see cref="BackdropReach"/> when it reads its backdrop.</summary>
    public readonly Rect PaintBounds
    {
        get
        {
            Rect b = Bounds;
            if ((Flags & PathMaskFlag) != 0 && !b.IsEmpty)
            {
                float left = MathF.Floor(b.X), top = MathF.Floor(b.Y);
                b = new Rect(left, top, MathF.Ceiling(b.Right) - left, MathF.Ceiling(b.Bottom) - top);
            }

            if ((Flags & BackdropFlag) == 0 || !(BackdropReach > 0))
                return b;
            float margin = BackdropReach;
            return new Rect(b.X - margin, b.Y - margin, b.Width + 2 * margin, b.Height + 2 * margin);
        }
    }

    /// <summary>
    /// How far, in device pixels, outside the region it covers a backdrop blur of standard deviation
    /// <paramref name="sigma"/> reads what is behind it, in every renderer: what the scene orders a blurring composite by.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The renderers (MetalRenderer.EncodeBackdrop and its ports, and the software renderer) blur at a reduced size
    /// above 8 pixels: by a factor f of 2 up to 16, 4 up to 32 and 8 beyond, with the Gaussian of the reduced size's
    /// sigma' = sqrt(sigma² − f²/4) / f cut at r' = min(ceil(3 sigma'), 62) texels, and sample the result bilinearly. A
    /// pixel is then reached from (r' + 1) texels of the reduced grid, half a texel's offset, and the half pixel of a
    /// shape's anti-aliased edge: (r' + 1.5) f + 1 pixels, which ceil(3 sigma) + 1 (enough without reduction) falls short of
    /// by 2 pixels at sigma 16, 5 at 24 and 11 at 40. The region is the composite's bounds, a pixel wider, within its clip.
    /// </para>
    /// <para>A renderer must not read farther; one that blurs otherwise must make this match what it reads.</para>
    /// </remarks>
    internal static float ComputeBlurReach(float sigma)
    {
        if (!(sigma > 0))
            return 0;
        int factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        if (factor == 1)
            return MathF.Ceiling(3 * sigma) + 1;
        float reduced = MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int radius = Math.Min((int)MathF.Ceiling(3 * reduced), 62);
        return MathF.Ceiling((radius + 1.5f) * factor + 1);
    }
}

/// <summary>How a layer is composited back; the argument of <see cref="Scene.PushLayer"/>. Device pixels.</summary>
public struct LayerOptions
{
    /// <summary>The clip the composite is drawn with: an index in the scene's clip table, zero for none.</summary>
    public uint Clip;

    /// <summary>
    /// Whether all the content is drawn under <see cref="Clip"/>, or clips inside it, as a paint context's is. A composite
    /// without an effect then only keeps to the clip's box: its shape, applied again, would thin the edges it covers in part.
    /// </summary>
    internal bool IsContentClipped;

    /// <summary>The opacity applied to the whole group, from 0 to 1.</summary>
    public float Opacity;

    /// <summary>Whether <see cref="Shape"/> confines the result.</summary>
    public bool HasShape;

    /// <summary>The rounded rectangle the result is confined to.</summary>
    public ClipRect Shape;

    /// <summary>One-based index into <see cref="Scene.LayerEffects"/>, or zero for a plain opacity/shape layer.</summary>
    public uint Effect;

    /// <summary>One-based index into <see cref="Scene.LayerMasks"/> for an arbitrary path clip mask, or zero for none.</summary>
    public uint Mask;
}

/// <summary>
/// A path mask confining an offscreen layer's composite (see <see cref="LayerOptions.Mask"/>), rasterised alongside
/// <see cref="PathFill"/> into the frame's coverage texture (<see cref="PathCoverageLayout"/>). CPU-only metadata.
/// </summary>
public struct LayerMask
{
    /// <summary>The tight bounds of the mask's triangles, in painted device pixels before <see cref="Transform"/>.</summary>
    public Rect Bounds;

    /// <summary>The composite's clip bounds in target pixels, filled when the layer's composite is emitted.</summary>
    public Rect VisibleClip;

    /// <summary>Index of the first piece in <see cref="Scene.PathPieces"/>.</summary>
    public uint PieceStart;

    /// <summary>The number of pieces in <see cref="Scene.PathPieces"/>.</summary>
    public uint PieceCount;

    /// <summary>Index of the first vertex in <see cref="Scene.PathVertices"/>.</summary>
    public uint VertexStart;

    /// <summary>The transform mapping painted pixels to target pixels when composited under a <see cref="DrawTransform"/>.</summary>
    public DrawTransform Transform;

    /// <summary>Whether this layer emitted a <see cref="LayerComposite"/> and therefore needs coverage rasterised.</summary>
    public bool IsEmitted;
}

/// <summary>A layer of a scene: content drawn into its own target and composited back by a <see cref="LayerComposite"/>.</summary>
/// <remarks>
/// Layer zero is the scene itself, drawn into the surface. Every other layer has a higher index than
/// the layer it is composited into, so drawing layers from the last to the first draws every layer's
/// content before it is composited.
/// </remarks>
public readonly struct LayerInfo : IEquatable<LayerInfo>
{
    /// <summary>Describes a layer.</summary>
    /// <param name="Parent">The layer this one is composited into; zero for layer zero.</param>
    /// <param name="Composite">The index of its composite in <see cref="Scene.LayerComposites"/>; -1 for layer zero and for a layer that is not drawn.</param>
    /// <param name="BatchStart">The index of its first batch in <see cref="Scene.Batches"/>.</param>
    /// <param name="BatchCount">The number of its batches.</param>
    /// <param name="HasBackdrop">Whether a composite drawn into this layer blurs its backdrop, so that the layer's target must be readable.</param>
    public LayerInfo(int Parent, int Composite, int BatchStart, int BatchCount, bool HasBackdrop)
    {
        this.Parent = Parent;
        this.Composite = Composite;
        this.BatchStart = BatchStart;
        this.BatchCount = BatchCount;
        this.HasBackdrop = HasBackdrop;
    }

    /// <summary>The layer this one is composited into; zero for layer zero.</summary>
    public int Parent { get; init; }

    /// <summary>The index of its composite in <see cref="Scene.LayerComposites"/>; -1 for layer zero and for a layer that is not drawn.</summary>
    public int Composite { get; init; }

    /// <summary>The index of its first batch in <see cref="Scene.Batches"/>.</summary>
    public int BatchStart { get; init; }

    /// <summary>The number of its batches.</summary>
    public int BatchCount { get; init; }

    /// <summary>Whether a composite drawn into this layer blurs its backdrop, so that the layer's target must be readable.</summary>
    public bool HasBackdrop { get; init; }

    /// <summary>One-based index into <see cref="Scene.LayerMasks"/> for this layer's path clip mask, or zero for none.</summary>
    public uint Mask { get; init; }

    /// <inheritdoc/>
    public bool Equals(LayerInfo other) =>
        Parent == other.Parent && Composite == other.Composite && BatchStart == other.BatchStart &&
        BatchCount == other.BatchCount && HasBackdrop == other.HasBackdrop && Mask == other.Mask;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is LayerInfo other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Parent, Composite, BatchStart, BatchCount, HasBackdrop, Mask);

    /// <summary>Whether two descriptions are equal.</summary>
    public static bool operator ==(LayerInfo left, LayerInfo right) => left.Equals(right);

    /// <summary>Whether two descriptions differ.</summary>
    public static bool operator !=(LayerInfo left, LayerInfo right) => !left.Equals(right);
}

/// <summary>
/// An entry of a scene's clip table: where the primitives that reference it are drawn (<see cref="Transform"/>), and
/// what confines them (<see cref="Bounds"/>, a shape and the entries it chains to).
/// </summary>
/// <remarks>
/// <para>
/// Clips live in a table rather than inline in each primitive, so that what a clip can describe may grow without
/// changing the primitive layouts.
/// </para>
/// <para>
/// The primitives' own coordinates are mapped to the target's pixels by <see cref="Transform"/> (the identity outside a
/// transformed subtree). What they may cover is the intersection of <see cref="Bounds"/>, a box in the target's pixels,
/// with the entry's shape (<see cref="Shape"/> with <see cref="CornerRadii"/>, a rounded rectangle in the coordinates
/// <see cref="Frame"/> maps the target's pixels to) and with the shape of every entry <see cref="Outer"/> chains to. A
/// clip pushed in the target's frame (no transform, or one that keeps rectangles axis-aligned and corners round) has
/// <see cref="Frame"/> the identity and its shape intersected with the clips around it, as nested rectangles are; one
/// pushed in a turned, skewed or unevenly scaled frame keeps its shape in that frame and chains to the clip around it.
/// <see cref="Bounds"/> holds everything the chain lets through, so that culling, damage and a renderer's scissor and
/// quad clamping read the box alone.
/// </para>
/// <para>
/// <see cref="Scene.AddClip"/> fills what is left default: a zero transform or frame is the identity, and an empty
/// shape is <see cref="Bounds"/>.
/// </para>
/// <para>128 bytes; see <see cref="Quad"/> for the layout rules.</para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 128)]
public struct ClipRect
{
    /// <summary>
    /// A box in the target's pixels holding everything the entry lets through: its shape (mapped) and its chain cut by
    /// one another, on whole pixels outwards. For a clip in the target's frame without a chain whose edges lie between
    /// pixels, the clip rectangle itself.
    /// </summary>
    public Rect Bounds;

    /// <summary>The corner radii of the shape, in the shape's coordinates. Zero for a plain rectangle.</summary>
    public CornerRadii CornerRadii;

    /// <summary>
    /// How the coordinates of the primitives that reference this entry map to the target's pixels. A default value (all
    /// zero) is the identity: <see cref="Scene.AddClip"/> stores it as one.
    /// </summary>
    public DrawTransform Transform;

    /// <summary>The clip's rounded rectangle, in the coordinates <see cref="Frame"/> maps to. Empty: <see cref="Bounds"/>.</summary>
    public Rect Shape;

    /// <summary>
    /// The map from the target's pixels to the coordinates of <see cref="Shape"/>: the identity (and a default value) for
    /// a shape in the target's pixels, otherwise the inverse of the transform it was pushed under.
    /// </summary>
    public DrawTransform Frame;

    /// <summary>
    /// The index of another entry whose shape confines the primitives too, or zero: always an earlier entry than this one,
    /// so that a renderer follows the chain to its end, however long, and the walk ends within the table.
    /// </summary>
    public uint Outer;

    private uint _reserved0;
    private uint _reserved1;
    private uint _reserved2;

    /// <summary>
    /// Whether the entry's shapes must be evaluated at each pixel: its shape is rounded, has an edge inside a pixel
    /// (<see cref="Bounds"/> is then the whole pixels around it), is in another frame than the target's, or is chained.
    /// Otherwise <see cref="Bounds"/> alone is the clip.
    /// </summary>
    public readonly bool NeedsShape =>
        Outer != 0 || !Frame.IsIdentity || Shape != Bounds ||
        CornerRadii.TopLeft != 0 || CornerRadii.TopRight != 0 || CornerRadii.BottomRight != 0 || CornerRadii.BottomLeft != 0;
}

/// <summary>
/// An affine map from the device pixels a primitive was painted in to the pixels of the target it is drawn into:
/// <c>target = (M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)</c>, as <see cref="AffineTransform"/>. The
/// transform of a subtree shown otherwise than it was painted: turned, skewed, mirrored, or moved and scaled while it
/// animates, so that what it painted is drawn transformed without being painted again.
/// </summary>
/// <remarks>
/// <para>
/// A renderer shades a primitive whose transform is the identity or a positive uniform scale with an offset
/// (<see cref="IsScaleTranslate"/>) in the target's pixels, with its lengths scaled; under any other it shades it in its
/// own coordinates and measures anti-aliasing in the target's pixels (see <c>shaders/metal/PORTING.md</c>,
/// "Transforms").
/// </para>
/// <para>32 bytes; see <see cref="Quad"/> for the layout rules.</para>
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = 32)]
public struct DrawTransform : IEquatable<DrawTransform>
{
    /// <summary>The identity.</summary>
    public static DrawTransform Identity => new(1, 0, 0);

    /// <summary>Creates a uniform scale followed by an offset.</summary>
    public DrawTransform(float scale, float offsetX, float offsetY)
        : this(scale, 0, 0, scale, offsetX, offsetY)
    {
    }

    /// <summary>Creates a transform from its six coefficients (see <see cref="AffineTransform"/>).</summary>
    public DrawTransform(float m11, float m12, float m21, float m22, float offsetX, float offsetY)
    {
        M11 = m11;
        M12 = m12;
        M21 = m21;
        M22 = m22;
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    /// <summary>Creates the transform of an <see cref="AffineTransform"/>.</summary>
    public DrawTransform(in AffineTransform t)
        : this(t.M11, t.M12, t.M21, t.M22, t.OffsetX, t.OffsetY)
    {
    }

    /// <summary>How much x changes per unit of the source's x.</summary>
    public float M11;

    /// <summary>How much y changes per unit of the source's x.</summary>
    public float M12;

    /// <summary>How much x changes per unit of the source's y.</summary>
    public float M21;

    /// <summary>How much y changes per unit of the source's y.</summary>
    public float M22;

    /// <summary>The horizontal offset, in target pixels.</summary>
    public float OffsetX;

    /// <summary>The vertical offset, in target pixels.</summary>
    public float OffsetY;

    private float _reserved0;
    private float _reserved1;

    /// <summary>The same map as an <see cref="AffineTransform"/>.</summary>
    public readonly AffineTransform Affine => new(M11, M12, M21, M22, OffsetX, OffsetY);

    /// <summary>Whether this is the identity.</summary>
    public readonly bool IsIdentity => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1 && OffsetX == 0 && OffsetY == 0;

    /// <summary>Whether every coefficient is zero: a default value, which <see cref="Scene.AddClip"/> takes for the identity.</summary>
    internal readonly bool IsZero => M11 == 0 && M12 == 0 && M21 == 0 && M22 == 0 && OffsetX == 0 && OffsetY == 0;

    /// <summary>
    /// Whether the map is a positive uniform scale followed by an offset, under which a primitive is shaded in the
    /// target's pixels with its lengths scaled by <see cref="Scale"/>.
    /// </summary>
    public readonly bool IsScaleTranslate => M12 == 0 && M21 == 0 && M11 == M22 && M11 > 0;

    /// <summary>Whether the map keeps rectangles axis-aligned (see <see cref="AffineTransform.IsRectilinear"/>).</summary>
    public readonly bool IsRectilinear => (M12 == 0 && M21 == 0) || (M11 == 0 && M22 == 0);

    /// <summary>
    /// Whether the map keeps rectangles axis-aligned and circles round: a uniform scale with mirrors and quarter turns,
    /// and an offset.
    /// </summary>
    internal readonly bool IsRectilinearSimilarity =>
        (M12 == 0 && M21 == 0 && MathF.Abs(M11) == MathF.Abs(M22)) || (M11 == 0 && M22 == 0 && MathF.Abs(M12) == MathF.Abs(M21));

    /// <summary>
    /// The scale lengths are multiplied by: exact for a uniform scale with turns and mirrors; for any other map, the
    /// square root of the area factor.
    /// </summary>
    public readonly float Scale => IsScaleTranslate ? M11 : MathF.Sqrt(MathF.Abs((M11 * M22) - (M12 * M21)));

    /// <summary>The largest factor any length is multiplied by.</summary>
    internal readonly float MaxScale => IsScaleTranslate ? M11 : AffineTransform.MaxScaleOf(M11, M12, M21, M22);

    /// <summary>A point mapped to the target.</summary>
    public readonly Point Map(Point p) => new(M11 * p.X + M21 * p.Y + OffsetX, M12 * p.X + M22 * p.Y + OffsetY);

    /// <summary>
    /// The smallest axis-aligned rectangle holding a rectangle mapped to the target; exactly the rectangle mapped when the
    /// map keeps rectangles axis-aligned.
    /// </summary>
    public readonly Rect Map(in Rect r)
    {
        if (M12 == 0 && M21 == 0)
        {
            if (M11 > 0 && M22 > 0)
                return new Rect(M11 * r.X + OffsetX, M22 * r.Y + OffsetY, M11 * r.Width, M22 * r.Height);
            float x0 = M11 * r.X + OffsetX, x1 = M11 * (r.X + r.Width) + OffsetX;
            float y0 = M22 * r.Y + OffsetY, y1 = M22 * (r.Y + r.Height) + OffsetY;
            return new Rect(MathF.Min(x0, x1), MathF.Min(y0, y1), MathF.Abs(x1 - x0), MathF.Abs(y1 - y0));
        }

        if (M11 == 0 && M22 == 0)
        {
            float x0 = M21 * r.Y + OffsetX, x1 = M21 * (r.Y + r.Height) + OffsetX;
            float y0 = M12 * r.X + OffsetY, y1 = M12 * (r.X + r.Width) + OffsetY;
            return new Rect(MathF.Min(x0, x1), MathF.Min(y0, y1), MathF.Abs(x1 - x0), MathF.Abs(y1 - y0));
        }

        return AffineTransform.BoundsOf(M11, M12, M21, M22, OffsetX, OffsetY, r);
    }

    /// <summary>The smallest rectangle of the primitives' coordinates whose map holds a rectangle of the target.</summary>
    public readonly Rect Unmap(in Rect r)
    {
        if (IsScaleTranslate)
        {
            float inv = 1 / M11;
            return new Rect((r.X - OffsetX) * inv, (r.Y - OffsetY) * inv, r.Width * inv, r.Height * inv);
        }

        return Inverse().Map(r);
    }

    /// <summary>This transform applied after <paramref name="inner"/>.</summary>
    public readonly DrawTransform After(in DrawTransform inner)
    {
        if (IsScaleTranslate && inner.IsScaleTranslate)
            return new DrawTransform(M11 * inner.M11, M11 * inner.OffsetX + OffsetX, M11 * inner.OffsetY + OffsetY);
        return new DrawTransform(
            M11 * inner.M11 + M21 * inner.M12,
            M12 * inner.M11 + M22 * inner.M12,
            M11 * inner.M21 + M21 * inner.M22,
            M12 * inner.M21 + M22 * inner.M22,
            M11 * inner.OffsetX + M21 * inner.OffsetY + OffsetX,
            M12 * inner.OffsetX + M22 * inner.OffsetY + OffsetY);
    }

    /// <summary>The transform that undoes this one; the identity for one that cannot be undone.</summary>
    public readonly DrawTransform Inverse()
    {
        if (IsScaleTranslate)
        {
            float inv = 1 / M11;
            return new DrawTransform(inv, -OffsetX * inv, -OffsetY * inv);
        }

        return Affine.TryInvert(out AffineTransform inverse) ? new DrawTransform(inverse) : Identity;
    }

    /// <inheritdoc/>
    public readonly bool Equals(DrawTransform other) =>
        M11.Equals(other.M11) && M12.Equals(other.M12) && M21.Equals(other.M21) && M22.Equals(other.M22) &&
        OffsetX.Equals(other.OffsetX) && OffsetY.Equals(other.OffsetY);

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is DrawTransform other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(M11, M12, M21, M22, OffsetX, OffsetY);

    /// <summary>Whether two transforms are equal.</summary>
    public static bool operator ==(DrawTransform left, DrawTransform right) => left.Equals(right);

    /// <summary>Whether two transforms differ.</summary>
    public static bool operator !=(DrawTransform left, DrawTransform right) => !left.Equals(right);
}

/// <summary>
/// A run of consecutive primitives of one kind that a renderer draws with a single instanced call.
/// </summary>
public readonly struct Batch : IEquatable<Batch>
{
    /// <summary>Creates a batch in layer zero.</summary>
    /// <param name="Kind">The primitive kind.</param>
    /// <param name="Start">
    /// Index of the first primitive in the scene's list for that kind. For <see cref="PrimitiveKind.Layer"/>,
    /// the index of the composite in <see cref="Scene.LayerComposites"/>; such a batch always has a count of one.
    /// </param>
    /// <param name="Count">The number of primitives.</param>
    /// <param name="Texture">The texture to bind; default for kinds that do not sample one.</param>
    public Batch(PrimitiveKind Kind, int Start, int Count, TextureId Texture)
    {
        this.Kind = Kind;
        this.Start = Start;
        this.Count = Count;
        this.Texture = Texture;
    }

    /// <summary>The primitive kind.</summary>
    public PrimitiveKind Kind { get; init; }

    /// <summary>Index of the first primitive in the scene's list for that kind.</summary>
    public int Start { get; init; }

    /// <summary>The number of primitives.</summary>
    public int Count { get; init; }

    /// <summary>The texture to bind; default for kinds that do not sample one.</summary>
    public TextureId Texture { get; init; }

    /// <summary>The layer the batch is drawn into, an index in <see cref="Scene.Layers"/>. Zero without layers.</summary>
    public int Layer { get; init; }

    /// <inheritdoc/>
    public bool Equals(Batch other) =>
        Kind == other.Kind && Start == other.Start && Count == other.Count && Texture == other.Texture && Layer == other.Layer;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Batch other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, Start, Count, Texture.Value, Layer);

    /// <summary>Whether two batches are equal.</summary>
    public static bool operator ==(Batch left, Batch right) => left.Equals(right);

    /// <summary>Whether two batches differ.</summary>
    public static bool operator !=(Batch left, Batch right) => !left.Equals(right);
}
