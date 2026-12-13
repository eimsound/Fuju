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
    /// <param name="pixelFormat">The order of each texel's four bytes.</param>
    /// <param name="alpha">What the fourth byte holds.</param>
    public SoftwareSurface(int width, int height, ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm,
        TextureAlpha alpha = TextureAlpha.Premultiplied)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        PixelFormat = pixelFormat;
        Alpha = alpha;
        Stride = (width * 4 + 63) & ~63;
        _pixels = (byte*)NativeMemory.AlignedAlloc((nuint)Stride * (nuint)height, 64);
        new Span<byte>(_pixels, Stride * height).Clear();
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

    /// <summary>The descriptor that imports the surface.</summary>
    public ExternalTextureDescriptor Descriptor
    {
        get
        {
            ObjectDisposedException.ThrowIf(_pixels is null, this);
            return new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, (nint)_pixels, Width, Height, PixelFormat, stride: Stride, alpha: Alpha);
        }
    }

    /// <summary>A row's texels, four bytes each in <see cref="PixelFormat"/>.</summary>
    /// <param name="y">The row, from the top.</param>
    public Span<byte> Row(int y)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return new Span<byte>(_pixels + ((nint)y * Stride), Width * 4);
    }

    /// <summary>Sets every texel to one colour, given as red, green, blue and the fourth byte, in <see cref="PixelFormat"/>'s order.</summary>
    public void Fill(byte red, byte green, byte blue, byte fourth)
    {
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
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        Set(Row(y).Slice(x * 4, 4), red, green, blue, fourth);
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
