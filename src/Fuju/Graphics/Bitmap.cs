namespace Fuju.Graphics;

/// <summary>
/// Decoded pixels to draw, such as an image: premultiplied RGBA, rows top to bottom.
/// </summary>
/// <remarks>
/// <para>
/// A bitmap is uploaded to a window's renderer the first time the window draws it, and stays there
/// until the bitmap is disposed or the window closes: small bitmaps share atlas textures (and may be
/// evicted from them when unused, as glyphs are), large ones get a texture of their own. Disposing a
/// bitmap releases its textures in every window at once and repaints the windows that draw it.
/// </para>
/// <para>
/// <see cref="Update"/> changes the pixels in place (an animation's next frame, a video, a canvas drawn on the CPU):
/// the same textures are written again, so changing pixels every frame costs an upload, not a texture.
/// </para>
/// <para>All members must be called on the UI thread.</para>
/// </remarks>
public sealed class Bitmap : IDisposable
{
    private byte[]? _pixels;
    private bool _shared;
    private ImageAtlas[]? _atlases;
    private int _atlasCount;

    /// <summary>Creates a bitmap from premultiplied RGBA pixels, which are copied.</summary>
    /// <param name="width">The width, in pixels.</param>
    /// <param name="height">The height, in pixels.</param>
    /// <param name="premultipliedRgba"><c>width * height * 4</c> bytes: rows top to bottom, red, green, blue, alpha, premultiplied.</param>
    public Bitmap(int width, int height, ReadOnlySpan<byte> premultipliedRgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (premultipliedRgba.Length != width * height * 4)
            throw new ArgumentException("The pixels must be width * height * 4 bytes.", nameof(premultipliedRgba));
        Width = width;
        Height = height;
        _pixels = premultipliedRgba.ToArray();
    }

    /// <summary>
    /// Creates a bitmap that takes over an array of premultiplied RGBA pixels without copying it: for the image
    /// loader, whose decoded frames (up to tens of megabytes) nothing else holds.
    /// </summary>
    internal static Bitmap Adopt(int width, int height, byte[] premultipliedRgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (premultipliedRgba.Length != width * height * 4)
            throw new ArgumentException("The pixels must be width * height * 4 bytes.", nameof(premultipliedRgba));
        return new Bitmap(width, height, premultipliedRgba, adopt: true);
    }

    private Bitmap(int width, int height, byte[] pixels, bool adopt)
    {
        _ = adopt;
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    /// <summary>Creates a bitmap from straight-alpha RGBA pixels, premultiplying them.</summary>
    /// <param name="width">The width, in pixels.</param>
    /// <param name="height">The height, in pixels.</param>
    /// <param name="rgba"><c>width * height * 4</c> bytes: rows top to bottom, red, green, blue, alpha, not premultiplied.</param>
    public static Bitmap FromStraightRgba(int width, int height, ReadOnlySpan<byte> rgba)
    {
        var bitmap = new Bitmap(width, height, rgba);
        byte[] pixels = bitmap._pixels!;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int a = pixels[i + 3];
            pixels[i] = (byte)((pixels[i] * a + 127) / 255);
            pixels[i + 1] = (byte)((pixels[i + 1] * a + 127) / 255);
            pixels[i + 2] = (byte)((pixels[i + 2] * a + 127) / 255);
        }

        return bitmap;
    }

    /// <summary>The width, in pixels.</summary>
    public int Width { get; }

    /// <summary>The height, in pixels.</summary>
    public int Height { get; }

    /// <summary>Whether the bitmap has been disposed.</summary>
    public bool IsDisposed => _pixels is null;

    private WeakReference<WindowHost>[]? _sinkHosts;
    private int _sinkHostCount;

    /// <summary>The pixels: <c>Width * Height * 4</c> bytes, rows top to bottom, red, green, blue, alpha, premultiplied.</summary>
    /// <exception cref="ObjectDisposedException">The bitmap has been disposed.</exception>
    public ReadOnlySpan<byte> Pixels => _pixels ?? throw new ObjectDisposedException(nameof(Bitmap));

    /// <summary>A number that changes whenever the pixels do: what a holder of a copy compares to know its copy is stale.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Replaces the pixels, keeping the size: every window that holds the bitmap writes them into the same texture or
    /// atlas slot, and a window whose last frame drew it renders again. A window that paints into an
    /// <see cref="IPaintSink"/> draws a frame, in which its sink sees the new <see cref="Version"/>, when what its sink
    /// holds draws the bitmap: a node painted or retained in its last frame, or one inside such a node, drew it the
    /// last time it was painted. Nothing allocates.
    /// </summary>
    /// <param name="premultipliedRgba"><c>Width * Height * 4</c> bytes: rows top to bottom, red, green, blue, alpha, premultiplied.</param>
    /// <exception cref="ObjectDisposedException">The bitmap has been disposed.</exception>
    /// <exception cref="ArgumentException">The pixels are not <c>Width * Height * 4</c> bytes.</exception>
    public void Update(ReadOnlySpan<byte> premultipliedRgba)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        if (premultipliedRgba.Length != _pixels.Length)
            throw new ArgumentException("The pixels must be Width * Height * 4 bytes.", nameof(premultipliedRgba));
        if (_shared)
        {
            _pixels = new byte[_pixels.Length]; // Shown from another bitmap's pixels until now: write into its own.
            _shared = false;
        }

        premultipliedRgba.CopyTo(_pixels);
        Upload(render: true);
    }

    /// <summary>
    /// Shows another array of pixels of the same size, without copying them: an animated image shows its decoded
    /// frames in turn through one bitmap, and so one texture. The array is shared and never written to; the caller,
    /// which paints the bitmap, needs no further frame. Nothing allocates.
    /// </summary>
    internal void Show(byte[] pixels)
    {
        ObjectDisposedException.ThrowIf(_pixels is null, this);
        if (pixels.Length != _pixels.Length)
            throw new ArgumentException("The pixels must be Width * Height * 4 bytes.", nameof(pixels));
        if (ReferenceEquals(pixels, _pixels))
            return;
        _pixels = pixels;
        _shared = true;
        Upload(render: false);
    }

    /// <summary>A bitmap that shows another's pixels, shared, until <see cref="Show"/> or <see cref="Update"/> changes them.</summary>
    internal static Bitmap SharingPixelsOf(Bitmap other)
    {
        byte[] pixels = other._pixels ?? throw new ObjectDisposedException(nameof(Bitmap));
        return new Bitmap(other.Width, other.Height, pixels, adopt: true) { _shared = true };
    }

    /// <summary>The pixel array itself, for <see cref="Show"/>.</summary>
    internal byte[] PixelArray => _pixels ?? throw new ObjectDisposedException(nameof(Bitmap));

    private void Upload(bool render)
    {
        Version++;
        if (SceneRendering.IsSupported && _atlases is { } atlases)
        {
            for (int i = 0; i < _atlasCount; i++)
                atlases[i].Update(this, render);
        }

        // A window whose sink holds the bitmap drawn draws a frame, in which its sink sees the new Version; nothing paints
        // again.
        if (render)
        {
            for (int i = 0; i < _sinkHostCount; i++)
            {
                if (_sinkHosts![i].TryGetTarget(out WindowHost? host) && !host.IsClosed && host.ShowsInSink(this))
                    host.RequestPaint();
            }
        }
    }

    /// <summary>
    /// Releases the bitmap's pixels and its textures in every window. Drawing it afterwards throws. A window whose last
    /// frame drew it, or whose <see cref="IPaintSink"/> holds a node that drew it (as for <see cref="Update"/>), paints
    /// everything again.
    /// </summary>
    public void Dispose()
    {
        if (_pixels is null)
            return;
        _pixels = null;
        if (SceneRendering.IsSupported && _atlases is { } atlases)
        {
            for (int i = 0; i < _atlasCount; i++)
                atlases[i].Release(this);
            _atlases = null;
            _atlasCount = 0;
        }

        // As an atlas repaints a scene window that drew it, a window whose sink holds it drawn paints everything again.
        for (int i = 0; i < _sinkHostCount; i++)
        {
            if (_sinkHosts![i].TryGetTarget(out WindowHost? host) && !host.IsClosed && host.ShowsInSink(this))
                host.InvalidatePaint();
        }

        _sinkHosts = null;
        _sinkHostCount = 0;
    }

    /// <summary>
    /// A window that paints into a sink drew the bitmap: <see cref="Update"/> asks it for a frame while its sink holds the
    /// bitmap drawn (<see cref="WindowHost.ShowsInSink"/>). Windows are held weakly, and the entry of one that closed or
    /// was collected is reused, so nothing allocates once a window is known.
    /// </summary>
    internal void DrawnInto(WindowHost host)
    {
        int reusable = -1;
        for (int i = 0; i < _sinkHostCount; i++)
        {
            if (!_sinkHosts![i].TryGetTarget(out WindowHost? known) || known.IsClosed)
                reusable = i;
            else if (ReferenceEquals(known, host))
                return;
        }

        if (reusable >= 0)
        {
            _sinkHosts![reusable].SetTarget(host);
            return;
        }

        if (_sinkHosts is null || _sinkHostCount == _sinkHosts.Length)
            Array.Resize(ref _sinkHosts, _sinkHosts is null ? 2 : _sinkHosts.Length * 2);
        _sinkHosts[_sinkHostCount++] = new WeakReference<WindowHost>(host);
    }

    internal void Register(ImageAtlas atlas)
    {
        for (int i = 0; i < _atlasCount; i++)
        {
            if (_atlases![i] == atlas)
                return;
        }

        if (_atlases is null || _atlasCount == _atlases.Length)
            Array.Resize(ref _atlases, _atlases is null ? 2 : Math.Max(2, _atlases.Length * 2));
        _atlases[_atlasCount++] = atlas;
    }

    internal void Unregister(ImageAtlas atlas)
    {
        if (_atlases is null)
            return;
        for (int i = 0; i < _atlasCount; i++)
        {
            if (_atlases[i] == atlas)
            {
                _atlases[i] = _atlases[--_atlasCount];
                _atlases[_atlasCount] = null!;
                return;
            }
        }
    }
}
