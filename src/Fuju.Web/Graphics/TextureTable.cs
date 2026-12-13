using Fuju.Graphics;

namespace Fuju.Web.Graphics;

/// <summary>What both web renderers record about a texture besides their API's own objects.</summary>
internal struct TextureInfo
{
    public int Width;
    public int Height;
    public TextureFormat Format;
    public bool Live;

    /// <summary>Whether the texture has a full chain of mipmap levels, regenerated after every update.</summary>
    public bool Mipmapped;

    /// <summary>Whether the texture backs an imported external GPU surface.</summary>
    public bool IsExternal;

    /// <summary>Whether the texture backs an NV12 video frame converted on the GPU.</summary>
    public bool IsVideo;

    /// <summary>How a video texture's frames are written.</summary>
    public Fuju.Graphics.VideoPixelFormat VideoFormat;

    public readonly int BytesPerPixel => Format == TextureFormat.Alpha8 ? 1 : 4;

    /// <summary>The number of levels: one, or down to 1 x 1 when mipmapped.</summary>
    public readonly int Levels => Mipmapped ? 32 - System.Numerics.BitOperations.LeadingZeroCount((uint)Math.Max(Width, Height)) : 1;
}

/// <summary>
/// The texture numbers of a renderer: <see cref="TextureId"/> values index an array of entries, zero is never
/// used, and freed numbers are reused. Shared by the two web renderers, which keep their API objects in a
/// parallel array of their own.
/// </summary>
internal sealed class TextureTable
{
    private TextureInfo[] _entries = new TextureInfo[16];
    private int _count = 1; // Entry zero is never used: TextureId zero is invalid.
    private int[] _free = new int[16];
    private int _freeCount;

    /// <summary>One more than the highest number handed out; the parallel arrays must be at least this long.</summary>
    public int Count => _count;

    /// <summary>The current capacity; parallel arrays grow with it.</summary>
    public int Capacity => _entries.Length;

    /// <summary>Validates a size and format and records a new texture; returns its number.</summary>
    public int Add(PixelSize size, TextureFormat format, int maxTextureSize, bool mipmapped = false, bool isExternal = false, bool isVideo = false)
    {
        if (size.Width <= 0 || size.Height <= 0 || size.Width > maxTextureSize || size.Height > maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        if (format != TextureFormat.Alpha8 && format != TextureFormat.Rgba8 && format != TextureFormat.Rgba8Premultiplied)
            throw new ArgumentOutOfRangeException(nameof(format));

        int id;
        if (_freeCount > 0)
        {
            id = _free[--_freeCount];
        }
        else
        {
            if (_count == _entries.Length)
                Array.Resize(ref _entries, _entries.Length * 2);
            id = _count++;
        }

        _entries[id] = new TextureInfo
        {
            Width = size.Width,
            Height = size.Height,
            Format = format,
            Live = true,
            Mipmapped = mipmapped,
            IsExternal = isExternal,
            IsVideo = isVideo,
        };
        return id;
    }

    /// <summary>The entry of a live texture; throws for any other number.</summary>
    public ref TextureInfo Get(TextureId texture)
    {
        if (texture.Value == 0 || texture.Value >= (uint)_count || !_entries[texture.Value].Live)
            throw new ArgumentException("Unknown texture.", nameof(texture));
        return ref _entries[texture.Value];
    }

    /// <summary>Whether a number names a live texture.</summary>
    public bool IsLive(uint id) => id != 0 && id < (uint)_count && _entries[id].Live;

    /// <summary>The entry at a number, live or not.</summary>
    public ref TextureInfo At(int id) => ref _entries[id];

    /// <summary>Frees a live texture's number.</summary>
    public void Remove(TextureId texture)
    {
        Get(texture) = default;
        if (_freeCount == _free.Length)
            Array.Resize(ref _free, _free.Length * 2);
        _free[_freeCount++] = (int)texture.Value;
    }

    /// <summary>Forgets every texture.</summary>
    public void Clear()
    {
        _entries = new TextureInfo[16];
        _count = 1;
        _freeCount = 0;
    }

    /// <summary>Checks the arguments of <see cref="IRenderer.UpdateTexture"/>; returns the row length in bytes, or zero for an empty rectangle.</summary>
    public static int CheckUpdate(in TextureInfo entry, int x, int y, int width, int height, int pixelBytes)
    {
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > entry.Width || y + height > entry.Height)
            throw new ArgumentOutOfRangeException(nameof(width), "The rectangle does not lie inside the texture.");
        if (width == 0 || height == 0)
            return 0;
        int rowBytes = width * entry.BytesPerPixel;
        if (pixelBytes < (long)rowBytes * height)
            throw new ArgumentException("The pixel data is smaller than width * height texels.", "pixels");
        return rowBytes;
    }

    /// <summary>Checks the arguments of <see cref="IRenderer.RenderToPixels"/>.</summary>
    public static void CheckReadback(PixelSize size, int maxTextureSize, int rgbaBytes)
    {
        if (size.Width <= 0 || size.Height <= 0 || size.Width > maxTextureSize || size.Height > maxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (rgbaBytes < (long)size.Width * size.Height * 4)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", "rgba");
    }

    /// <summary>Throws if a batch refers to primitives the scene does not have.</summary>
    public static void CheckRange(in Batch batch, int count)
    {
        if (batch.Start < 0 || batch.Start > count - batch.Count)
            throw new InvalidOperationException("A batch refers to primitives the scene does not have.");
    }
}
