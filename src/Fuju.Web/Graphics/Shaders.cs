using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;

namespace Fuju.Web.Graphics;

/// <summary>
/// The shaders of both web renderers (generated into <c>Shaders.g.cs</c> from <c>shaders/wgsl/web</c>) and the
/// layouts they share with the C# side.
/// </summary>
internal static partial class Shaders
{
    /// <summary>Strides of the instance arrays: the C# struct sizes and the WGSL struct sizes.</summary>
    public const int QuadStride = 96;
    public const int MonoSpriteStride = 64;
    public const int ClipStride = 128;
    public const int ShadowStride = 112;
    public const int UnderlineStride = 64;
    public const int PolySpriteStride = 96;
    public const int CompositeStride = 80;
    public const int PathStride = 64;

    /// <summary>Texels of 16 bytes per record in the WebGL 2 instance textures.</summary>
    public const int QuadTexels = QuadStride / 16;
    public const int MonoSpriteTexels = MonoSpriteStride / 16;
    public const int ClipTexels = ClipStride / 16;
    public const int ShadowTexels = ShadowStride / 16;
    public const int UnderlineTexels = UnderlineStride / 16;
    public const int PolySpriteTexels = PolySpriteStride / 16;
    public const int CompositeTexels = CompositeStride / 16;
    public const int PathTexels = PathStride / 16;

    /// <summary>Bytes per point of the paths' triangles (two floats), the coverage pass's vertex stride.</summary>
    public const int PathVertexStride = 8;

    /// <summary>Samples per pixel of the paths' coverage pass.</summary>
    public const int PathSampleCount = 4;

    /// <summary>The most taps of one blur pass (<c>max_blur_taps</c> in <c>blur.wgsl</c>).</summary>
    public const int MaxBlurTaps = 32;

    /// <summary>Matches <c>struct Uniforms</c> in <c>fuju_common.wgsl</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Uniforms
    {
        public float ViewportWidth;
        public float ViewportHeight;
        public uint ClipCount;
        public float TextContrast;
        public float OriginX;
        public float OriginY;
        public float Reserved1;
        public float Reserved2;
        public Vector4 TextGamma;
    }

    /// <summary>Matches <c>struct CompositeUniforms</c> in <c>fuju_common.wgsl</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CompositeUniforms
    {
        public float ContentX;
        public float ContentY;
        public float ContentWidth;
        public float ContentHeight;
        public float BackdropX;
        public float BackdropY;
        public float BackdropScale;
        public float Reserved0;
        public float BackdropWidth;
        public float BackdropHeight;
        public float MaskOffsetX;
        public float MaskOffsetY;
        public uint MaskLayer;
        public uint FlipY;
        public float Reserved1;
        public float Reserved2;
    }

    /// <summary>Matches <c>struct BlurUniforms</c> in <c>blur.wgsl</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct BlurUniforms
    {
        public float SourceOffsetX;
        public float SourceOffsetY;
        public float SourceScaleX;
        public float SourceScaleY;
        public float InverseSourceWidth;
        public float InverseSourceHeight;
        public float DirectionX;
        public float DirectionY;
        public uint TapCount;
        public uint Reserved0;
        public uint Reserved1;
        public uint Reserved2;

        /// <summary>Four floats per tap: offset in texels, weight, unused, unused.</summary>
        public fixed float Taps[MaxBlurTaps * 4];
    }

    /// <summary>Matches <c>struct YuvUniforms</c> in <c>yuv.wgsl</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct YuvUniforms
    {
        public float InverseWidth;
        public float InverseHeight;

        /// <summary>The frames' <see cref="Fuju.Graphics.VideoPixelFormat"/>: 0 NV12, 1 YUY2.</summary>
        public uint Format;
        public float Reserved1;
        public fixed float Matrix[12];
    }

    /// <summary>
    /// Fills in the taps of a Gaussian of standard deviation <paramref name="sigma"/> (in texels), cut at three
    /// standard deviations and normalised: the centre, then one tap per pair of neighbouring texels, placed between
    /// them so that one bilinear fetch weighs both. Returns the number of taps. The Metal renderer's BlurTaps.
    /// </summary>
    public static unsafe uint BlurTaps(float sigma, ref BlurUniforms uniforms)
    {
        int radius = Math.Min((int)MathF.Ceiling(3 * sigma), 2 * (MaxBlurTaps - 1));
        float twoSigmaSquared = 2 * sigma * sigma;
        float total = 1;
        for (int i = 1; i <= radius; i++)
            total += 2 * MathF.Exp(-i * i / twoSigmaSquared);

        uniforms.Taps[0] = 0;
        uniforms.Taps[1] = 1 / total;
        uint count = 1;
        for (int i = 1; i <= radius; i += 2)
        {
            float a = MathF.Exp(-i * i / twoSigmaSquared) / total;
            float b = i + 1 <= radius ? MathF.Exp(-(i + 1) * (i + 1) / twoSigmaSquared) / total : 0;
            uniforms.Taps[count * 4] = (i * a + (i + 1) * b) / (a + b);
            uniforms.Taps[count * 4 + 1] = a + b;
            count++;
        }

        return count;
    }
}

/// <summary>A rectangle of whole device pixels.</summary>
internal readonly struct PixelRect(int x, int y, int width, int height)
{
    public int X { get; } = x;

    public int Y { get; } = y;

    public int Width { get; } = width;

    public int Height { get; } = height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>The smallest pixel rectangle covering <paramref name="rect"/>, empty when it has no area.</summary>
    public static PixelRect Cover(Rect rect)
    {
        if (rect.IsEmpty)
            return default;
        float left = MathF.Max(MathF.Floor(rect.X), -1e7f), top = MathF.Max(MathF.Floor(rect.Y), -1e7f);
        float right = MathF.Min(MathF.Ceiling(rect.Right), 1e7f), bottom = MathF.Min(MathF.Ceiling(rect.Bottom), 1e7f);
        return new PixelRect((int)left, (int)top, (int)(right - left), (int)(bottom - top));
    }

    public PixelRect Intersect(PixelRect other)
    {
        int x0 = Math.Max(X, other.X), y0 = Math.Max(Y, other.Y);
        int x1 = Math.Min(X + Width, other.X + other.Width), y1 = Math.Min(Y + Height, other.Y + other.Height);
        return x1 > x0 && y1 > y0 ? new PixelRect(x0, y0, x1 - x0, y1 - y0) : default;
    }

    public PixelRect Inflate(int amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
}

/// <summary>
/// The layer passes of a scene, shared by both web renderers: each layer's rectangle (the part of the window its
/// texture covers) and the backdrop blur's geometry, after the Metal renderer (shaders/metal/PORTING.md).
/// </summary>
internal sealed class LayerPlan
{
    private PixelRect[] _rects = new PixelRect[4];

    /// <summary>Each layer's rectangle, after <see cref="Plan"/>; empty for layers that are not drawn.</summary>
    public ReadOnlySpan<PixelRect> Rects => _rects;

    /// <summary>
    /// Computes each layer's rectangle: cover(content bounds) ∩ cover(bounds) ∩ cover(clip bounds) ∩ the parent's
    /// rectangle; layer zero is the surface. Layers without a composite are empty.
    /// </summary>
    public void Plan(Scene scene, PixelSize surface)
    {
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        if (_rects.Length < layers.Length)
            _rects = new PixelRect[Math.Max(layers.Length, _rects.Length * 2)];
        ReadOnlySpan<LayerComposite> composites = scene.LayerComposites;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        _rects[0] = new PixelRect(0, 0, surface.Width, surface.Height);
        for (int l = 1; l < layers.Length; l++)
        {
            LayerInfo info = layers[l];
            PixelRect rect = default;
            if (info.Composite >= 0 && info.Parent >= 0 && info.Parent < l && !_rects[info.Parent].IsEmpty)
            {
                ref readonly LayerComposite composite = ref composites[info.Composite];
                Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
                rect = PixelRect.Cover(composite.ContentBounds)
                    .Intersect(PixelRect.Cover(composite.Bounds))
                    .Intersect(PixelRect.Cover(clipBounds))
                    .Intersect(_rects[info.Parent]);
            }
            _rects[l] = rect;
        }
    }

    /// <summary>
    /// The geometry of a backdrop blur: the region of the pass's target the composite reads (its bounds and a pixel
    /// of anti-aliasing, within the pass and the clip), the reduction factor (1, 2, 4 or 8 for sigma up to 8, 16, 32,
    /// beyond), the reduced sigma and the extent blurred (the region grown by ceil(3 sigma) + factor). False when
    /// the composite shows nothing.
    /// </summary>
    public static bool Backdrop(in LayerComposite composite, Rect clipBounds, PixelRect pass, float sigma,
        out PixelRect extent, out int factor, out float reducedSigma)
    {
        PixelRect region = PixelRect.Cover(composite.Bounds).Inflate(1).Intersect(pass).Intersect(PixelRect.Cover(clipBounds));
        factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        reducedSigma = factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = (int)MathF.Ceiling(3 * sigma) + factor;
        extent = region.IsEmpty ? default : region.Inflate(margin);
        return !region.IsEmpty;
    }
}
