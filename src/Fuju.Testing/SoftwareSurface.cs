using System.Runtime.InteropServices;
using Fuju.Graphics;

namespace Fuju.Testing;

/// <summary>
/// Pixels in native memory that a test window imports as an external texture (<see cref="ExternalTextureKind.SoftwarePixels"/>),
/// as a camera or a decoder shares a GPU surface with a window: written in place, and read where they are when the window
/// is captured. What a component that draws external textures tests its pixels and its steady frames with.
/// </summary>
/// <remarks>
/// The rows are <see cref="Stride"/> bytes apart, more than four bytes a texel, as a GPU surface's rows usually are. Write
/// the next picture, then call <see cref="ExternalTexture.NotifyUpdated"/>; or keep a few and
/// <see cref="ExternalTexture.Replace"/> one with another's <see cref="Descriptor"/>, as a camera cycles through a pool.
/// Dispose it only after the texture that reads it.
/// </remarks>
public sealed unsafe class SoftwareSurface : IDisposable
{
    private byte* _pixels;

    /// <summary>Allocates a surface, every byte zero.</summary>
    /// <param name="width">The width in texels.</param>
    /// <param name="height">The height in texels.</param>
    /// <param name="pixelFormat">
    /// The order of each texel's four bytes, or <see cref="ExternalTexturePixelFormat.Nv12"/> or
    /// <see cref="ExternalTexturePixelFormat.Yuy2"/> for a video surface, whose samples are written through
    /// <see cref="LumaRow"/> and <see cref="ChromaRow"/> or <see cref="Row"/>.
    /// </param>
    /// <param name="alpha">What the fourth byte holds; a video surface is opaque.</param>
    public SoftwareSurface(int width, int height, ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm,
        TextureAlpha alpha = TextureAlpha.Premultiplied)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        PixelFormat = pixelFormat;
        Alpha = IsYuv ? TextureAlpha.Opaque : alpha;
        int rowBytes = pixelFormat switch
        {
            ExternalTexturePixelFormat.Nv12 => width,
            ExternalTexturePixelFormat.Yuy2 => (width + 1) / 2 * 4,
            _ => width * 4,
        };
        Stride = (rowBytes + 63) & ~63;
        // NV12's chroma plane follows the luma plane: half as many rows, of the same stride.
        int rows = pixelFormat == ExternalTexturePixelFormat.Nv12 ? height + ((height + 1) / 2) : height;
        _pixels = (byte*)NativeMemory.AlignedAlloc((nuint)Stride * (nuint)rows, 64);
        new Span<byte>(_pixels, Stride * rows).Clear();
    }

    /// <summary>The width in texels.</summary>
    public int Width { get; }

    /// <summary>The height in texels.</summary>
    public int Height { get; }

    /// <summary>Bytes from one row to the next.</summary>
    public int Stride { get; }

    /// <summary>The order of each texel's four bytes.</summary>
    public ExternalTexturePixelFormat PixelFormat { get; }

    /// <summary>What each texel's fourth byte holds.</summary>
    public TextureAlpha Alpha { get; }

    /// <summary>Whether the surface is video (<see cref="ExternalTexturePixelFormat.Nv12"/> or <see cref="ExternalTexturePixelFormat.Yuy2"/>).</summary>
    public bool IsYuv => PixelFormat is ExternalTexturePixelFormat.Nv12 or ExternalTexturePixelFormat.Yuy2;

    /// <summary>How a video surface's samples map to RGB, in the next <see cref="Descriptor"/>.</summary>
    public VideoColorimetry Colorimetry { get; set; }

    /// <summary>The descriptor that imports the surface.</summary>
    public ExternalTextureDescriptor Descriptor
    {
        get
        {
            ObjectDisposedException.ThrowIf(_pixels is null, this);
            return new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, (nint)_pixels, Width, Height, PixelFormat, stride: Stride, alpha: Alpha, colorimetry: Colorimetry);
        }
    }

    /// <summary>A row's texels, four bytes each in <see cref="PixelFormat"/>; a YUY2 row's pairs (Y'0, Cb, Y'1, Cr).</summary>
    /// <param name="y">The row, from the top.</param>
    public Span<byte> Row(int y)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        if (PixelFormat == ExternalTexturePixelFormat.Nv12)
            throw new InvalidOperationException("An NV12 surface has planes: use LumaRow and ChromaRow.");
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        int bytes = PixelFormat == ExternalTexturePixelFormat.Yuy2 ? (Width + 1) / 2 * 4 : Width * 4;
        return new Span<byte>(_pixels + ((nint)y * Stride), bytes);
    }

    /// <summary>An NV12 surface's luma row: one Y' byte a texel.</summary>
    /// <param name="y">The row, from the top.</param>
    public Span<byte> LumaRow(int y)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        RequireNv12();
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return new Span<byte>(_pixels + ((nint)y * Stride), Width);
    }

    /// <summary>An NV12 surface's chroma row, interleaved Cb and Cr bytes, one pair for every two texels across and every two rows down.</summary>
    /// <param name="y">The chroma row, from the top, below (<see cref="Height"/> + 1) / 2.</param>
    public Span<byte> ChromaRow(int y)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        RequireNv12();
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, (Height + 1) / 2);
        return new Span<byte>(_pixels + ((nint)(Height + y) * Stride), (Width + 1) / 2 * 2);
    }

    private void RequireNv12()
    {
        if (PixelFormat != ExternalTexturePixelFormat.Nv12)
            throw new InvalidOperationException("Only an NV12 surface has luma and chroma rows.");
    }

    /// <summary>Sets every texel to one colour, given as red, green, blue and the fourth byte, in <see cref="PixelFormat"/>'s order.</summary>
    public void Fill(byte red, byte green, byte blue, byte fourth)
    {
        RequireRgb();
        for (int y = 0; y < Height; y++)
        {
            Span<byte> row = Row(y);
            for (int x = 0; x < row.Length; x += 4)
                Set(row.Slice(x, 4), red, green, blue, fourth);
        }
    }

    /// <summary>Sets one texel, given as red, green, blue and the fourth byte, in <see cref="PixelFormat"/>'s order.</summary>
    public void Set(int x, int y, byte red, byte green, byte blue, byte fourth)
    {
        RequireRgb();
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        Set(Row(y).Slice(x * 4, 4), red, green, blue, fourth);
    }

    private void RequireRgb()
    {
        if (IsYuv)
            throw new InvalidOperationException("A video surface is written as samples, through its rows.");
    }

    private void Set(Span<byte> texel, byte red, byte green, byte blue, byte fourth)
    {
        bool bgra = PixelFormat == ExternalTexturePixelFormat.Bgra8Unorm;
        texel[0] = bgra ? blue : red;
        texel[1] = green;
        texel[2] = bgra ? red : blue;
        texel[3] = fourth;
    }

    /// <summary>Frees the surface's memory.</summary>
    public void Dispose()
    {
        if (_pixels is null)
            return;
        NativeMemory.AlignedFree(_pixels);
        _pixels = null;
    }
}
