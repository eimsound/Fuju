using System.Numerics;
using Fuju.Styling;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using TransformState = Fuju.Graphics.PaintContext.TransformState;

namespace Fuju.Graphics;

/// <summary>
/// The paint target of a window a renderer draws: turns what nodes paint into scene primitives. It applies the
/// accumulated translation, the logical-to-device scale and the current clip, snaps to device pixels (the rules are on
/// <see cref="PaintContext"/>) and appends to the <see cref="Scene"/> in back-to-front order.
/// </summary>
/// <remarks>
/// <b>Retained paint.</b> Each node's paint is recorded as a range of the scene's record. A node whose
/// subtree is not marked as needing paint does not run its paint code: its range from the previous
/// frame is replayed into the new scene, through draw-order assignment, moved by a whole number of
/// device pixels if the node moved by that much. The rules are on <see cref="Node"/>.
/// </remarks>
internal sealed partial class ScenePaintTarget : PaintTarget
{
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
    private ClipState[] _clips = new ClipState[8];
    private ClipState _clip;
    private float _k = 1; // Paint-time scale of the current node's coordinates (styling transforms).

    // The current origin in device pixels, as a whole number of pixels and a fraction in [0, 1). Each translation adds
    // its whole and fractional parts separately, so that a node's fraction depends only on its parents' fractions and the
    // positions down to it: when a node moves by whole device pixels, every fraction in its subtree stays the same bit for
    // bit; everything it paints is computed from those and its own coordinates (LocalX and the like), so it paints exactly
    // what it painted before, moved by whole pixels. That is what lets its range be replayed, moved.
    private float _ix;
    private float _fx;
    private float _iy;
    private float _fy;
    private bool _subpixel;
    private Scene _scene = null!;
    private Scene? _previous;

    private Frame[] _frames = new Frame[32];
    private int _frameDepth;
    private ulong _versions;
    private int _incomplete;
    private Scene? _lastScene;
    private float _lastScale;
    private PixelSize _lastSurface;
    private ulong _lastFrameVersion;
    private bool _surfaceChanged;
    private bool _lastReducesTransparency;

    private readonly ImageAtlas? _images;
    private readonly IRenderer? _renderer;

    internal ScenePaintTarget(GlyphAtlas atlas, ImageAtlas? images = null, IRenderer? renderer = null)
    {
        if (!SceneRendering.IsSupported)
            throw new NotSupportedException("Scene rendering is disabled (FujuSceneRendering=false).");
        _atlas = atlas;
        _images = images;
        _renderer = renderer;
    }

    private PaintEnvironment? Environment => Context.Environment;

    private bool ReducesTransparency => Context.ReducesTransparency;

    internal override bool Supports(EffectShader shader) => _renderer?.SupportsEffect(shader) ?? false;

    internal override bool StrokesGlyphsAcrossRuns => SceneRendering.IsSupported;

    /// <summary>
    /// Paints a tree into a scene, which must be open. With <paramref name="reuse"/>, nodes that need no
    /// paint replay their ranges from <paramref name="previous"/>, which must be the scene this target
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
            root.PaintTree(Context);
            layers?.Paint(Context);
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

    internal override void FillQuad(Rect bounds, Color background, Color borderColor, Edges borderWidths, CornerRadii cornerRadii)
    {
        if (!SceneRendering.IsSupported)
            return;

        // A quad without a border comes with no widths, which scale and snap to none.
        float s = Scale * _k;
        Rect quadBounds = _subpixel ? TransformRect(bounds) : SnapRect(bounds);
        _scene.Add(new Quad
        {
            Clip = _clip.Index,
            Bounds = quadBounds,
            Background = background,
            BorderColor = borderColor,
            BorderWidths = _subpixel
                ? new Edges(borderWidths.Left * s, borderWidths.Top * s, borderWidths.Right * s, borderWidths.Bottom * s)
                : new Edges(SnapWidth(borderWidths.Left * s), SnapWidth(borderWidths.Top * s), SnapWidth(borderWidths.Right * s), SnapWidth(borderWidths.Bottom * s)),
            CornerRadii = cornerRadii.Scale(s).Clamp(quadBounds.Width, quadBounds.Height),
        });
    }

    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, in PaintBrush brush, Color first)
    {
        if (!SceneRendering.IsSupported)
            return;
        PaintContext context = Context;
        if (!Supports(LayerOperators.Shader))
        {
            context.DrawGlyphs(glyphs, baselineOrigin, fontSize, first);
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
        context.PushLayer(bounds, default(CornerRadii), 1);
        context.DrawGlyphs(glyphs, baselineOrigin, fontSize, Color.White);
        context.PushLayer(bounds, LayerOperator.SourceIn);
        context.FillRect(bounds, in brush);
        context.PopLayer();
        context.PopLayer();
    }

    internal override void DrawGlyphs(ReadOnlySpan<ShapedGlyph> glyphs, Point baselineOrigin, float fontSize, Color color, bool colorGlyphs, float opacity,
        ReadOnlySpan<char> text, int textStart, float advance, bool isRightToLeft, FontFeatures? features, in TextStroke stroke, bool stroked)
    {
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

    /// <summary>Draws glyphs from the atlas.</summary>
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

    internal override void DrawShadow(Rect bounds, CornerRadii cornerRadii, in BoxShadow shadow)
    {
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

    internal override void DrawUnderline(float x, float y, float width, float thickness, Color color, bool wavy)
    {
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

    internal override void DrawImage(Bitmap bitmap, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest)
    {
        if (!SceneRendering.IsSupported)
            return;

        if (_images is null)
            throw new InvalidOperationException("This paint target has no image atlas.");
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

    internal override void DrawExternalTexture(ExternalTexture texture, Rect bounds, CornerRadii cornerRadii, float opacity, bool nearest,
        ImageOrientation orientation)
    {
        if (!SceneRendering.IsSupported)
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

    internal override void DrawExternalTexture(ExternalTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint, bool nearest,
        ImageOrientation orientation)
    {
        if (!SceneRendering.IsSupported)
            return;
        if (tint.A <= 0)
            return;
        if (!texture.TryGetDrawable(out TextureId textureId, out _, out _))
            return;
        if (source.Width <= 0 || source.Height <= 0)
            return;

        DrawTexture(textureId, source, bounds, cornerRadii, tint, nearest, orientation, texture.SampledAlpha);
    }

    internal override void DrawVideoTexture(VideoTexture texture, Rect source, Rect bounds, CornerRadii cornerRadii, Color tint,
        ImageOrientation orientation)
    {
        if (!SceneRendering.IsSupported)
            return;
        if (tint.A <= 0 || source.Width <= 0 || source.Height <= 0 || !texture.TryGetDrawable(out TextureId textureId))
            return;

        DrawTexture(textureId, source, bounds, cornerRadii, tint, nearest: false, orientation, TextureAlpha.Opaque);
    }

    internal override void EnsureStroker()
    {
        if (SceneRendering.IsSupported)
            _stroker ??= new PathStroker();
    }

    internal override void DrawPath(PathBuilder path, Point origin, float scale, Color color, in StrokeStyle stroke, bool snap, Rect extent)
    {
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

    internal override void DrawPath(PathBuilder path, Point origin, float scale, in PaintBrush brush, in StrokeStyle stroke)
    {
        if (!SceneRendering.IsSupported)
            return;

        // A bitmap's place in the atlas: found (and uploaded, and kept for this frame) before anything is built.
        TextureId imageTexture = brush.Texture;
        Rect imageSource = brush.ImageSource;
        if (brush.Bitmap is { } patternBitmap)
        {
            if (_images is null)
                throw new InvalidOperationException("This paint target has no image atlas.");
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

    internal override void DrawBlurredPath(PathBuilder path, Point origin, float scale, Color color, float blur, in StrokeStyle stroke)
    {
        if (!SceneRendering.IsSupported)
            return;

        if (stroke.Width > 0)
            _stroker ??= new PathStroker();
        PathOrigin(origin, scale, float.NaN, snap: false, out float s, out float ox, out float oy);
        float sigma = blur * s;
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

    internal override void DrawPath(VectorPath path, Point origin, float scale, Color color, in StrokeStyle stroke, float mirrorAxis, bool snap)
    {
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

    internal override void DrawColorPath(VectorPath path, ColorPath colors, Point origin, float scale, float alpha, float mirrorAxis, bool snap)
    {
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

    internal override void PushLayer(float opacity)
    {
        if (!SceneRendering.IsSupported)
            return;

        _scene.PushLayer(new LayerOptions { Clip = _clip.Index, Opacity = opacity });
        _layerDepth++;
        StateChanged();
    }

    internal override void PushLayer(Rect bounds, CornerRadii cornerRadii, float opacity)
    {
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

    internal override void PushBlendLayer(Rect bounds, CornerRadii cornerRadii, BlendMode mode, float opacity)
    {
        if (mode == BlendMode.PlusLighter)
        {
            Context.PushLayer(bounds, cornerRadii, LayerOperator.Plus, opacity);
            return;
        }

        if (!SceneRendering.IsSupported || !Supports(BlendModes.Shader))
        {
            PushLayer(bounds, cornerRadii, opacity);
            return;
        }

        PushEffectLayer(bounds, cornerRadii, BlendModes.Passes,
            BlendModes.Parameters.AsSpan((int)mode, 1), opacity);
    }

    internal override void PushOperatorLayer(Rect bounds, CornerRadii cornerRadii, LayerOperator op, float opacity)
    {
        if (!SceneRendering.IsSupported || !Supports(LayerOperators.Shader))
        {
            PushLayer(bounds, cornerRadii, opacity);
            return;
        }

        PushEffectLayer(bounds, cornerRadii, LayerOperators.Passes,
            LayerOperators.Parameters.AsSpan((int)op, 1), opacity);
    }

    internal override void PushEffectLayer(Rect bounds, CornerRadii cornerRadii, ReadOnlySpan<EffectPass> passes,
        ReadOnlySpan<Vector4> parameters, float opacity)
    {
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

    internal override void PopLayer()
    {
        _layerDepth--;
        if (!SceneRendering.IsSupported)
            return;

        StateChanged();
        _scene.PopLayer();
    }

    internal override void Translate(float dx, float dy)
    {
        _x += dx * _k;
        _y += dy * _k;
        if (!SceneRendering.IsSupported)
            return;
        Advance(dx * _k * Scale, ref _ix, ref _fx);
        Advance(dy * _k * Scale, ref _iy, ref _fy);
        StateChanged();
    }

    internal override TransformState EnterNode(Node node, ref PaintRecord record, Point position)
    {
        NoteEntry(node, ref record, position);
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

    internal override TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY, bool subpixel)
    {
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (!SceneRendering.IsSupported)
            return saved;

        Translate(translateX + pivotX * (1 - scale), translateY + pivotY * (1 - scale));
        _k *= scale;
        _subpixel = _subpixel || subpixel || MathF.Abs(scale - 1f) > 1e-5f;
        StateChanged();
        return saved;
    }

    internal override TransformState PushTransform(float translateX, float translateY, float scale, float pivotX, float pivotY,
        float shownTranslateX, float shownTranslateY, float shownScale)
    {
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

    internal override TransformState PushTransform(in AffineTransform painted, in AffineTransform shown)
    {
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (!SceneRendering.IsSupported || !shown.IsInvertible || !painted.IsInvertible)
            return saved;

        // Painted upright at sigma times the current scale, about the node's origin O; shown through the map R from what is
        // painted to the coordinates around: a node point q is painted at O + s·sigma·q and shown at O + s·M(q), so
        // R(y) = O + (L / sigma)(y − O) + s·m for the shown map M(q) = L·q + m.
        float sigma = PaintContext.PaintedScaleOf(painted);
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

    internal override void PopTransform(in TransformState saved)
    {
        _x = saved.X;
        _y = saved.Y;
        _k = saved.K;
        _ix = saved.Ix;
        _fx = saved.Fx;
        _iy = saved.Iy;
        _fy = saved.Fy;
        _subpixel = saved.Subpixel;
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

    internal override bool PushSubpixel(bool subpixel)
    {
        bool previous = _subpixel;
        _subpixel = _subpixel || subpixel;
        if (SceneRendering.IsSupported)
            StateChanged();
        return previous;
    }

    internal override void PopSubpixel(bool previous)
    {
        _subpixel = previous;
        if (SceneRendering.IsSupported)
            StateChanged();
    }

    internal override TransformState PushAlignedVerticalCenter(float logicalHeight, bool subpixel)
    {
        var saved = new TransformState(_x, _y, _k, _ix, _fx, _iy, _fy, _subpixel);
        if (!SceneRendering.IsSupported)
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

    internal override bool PushClip(Rect bounds, CornerRadii cornerRadii)
    {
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

    internal override bool PushClipPath(VectorPath path, Point origin, float scale, float mirrorAxis, bool snap)
    {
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

    internal override bool PushClipPath(PathBuilder path, Point origin, float scale, bool snap)
    {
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

    internal override bool MarkClipVanished()
    {
        if (SceneRendering.IsSupported)
        {
            _incomplete++;
            _scene.NoteVanished();
        }

        return false;
    }

    internal override void PopClip()
    {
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
    internal override bool RetainNode(Node node, ref PaintRecord record, Point position)
    {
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

    /// <summary>Starts recording a node that paints afresh. The origin must already be translated to the node.</summary>
    internal override void BeginNode(Node node, ref PaintRecord record, Point position, bool anew)
    {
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

    /// <summary>Ends the recording started by <see cref="BeginNode"/>.</summary>
    internal override void EndNode(ref PaintRecord record)
    {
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

/// <summary>A clip of a scene window as painting holds it: its box in the coordinates painted in, and its entry in the scene's clip table.</summary>
internal struct ClipState
{
    public Rect Bounds;
    public uint Index;
    public bool HasLayer;
}
