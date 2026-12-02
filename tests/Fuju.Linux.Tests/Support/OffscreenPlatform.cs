using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Support;

/// <summary>
/// A platform whose windows have no surface: everything else is the real core. Each window's renderer is an offscreen
/// <see cref="WgpuRenderer"/> whose every frame is read back, so a test sees exactly what the window would have
/// presented. The Linux counterpart of <c>Fuju.Apple.Tests/EndToEnd/OffscreenPlatform</c>. Created with an adapter, its
/// text system is a stand-in (<see cref="BoxTextSystem"/>) unless one is given; created without one, as the shared tests
/// (<c>tests/Shared</c>) create it, it renders on Vulkan with the real <see cref="Typography.LinuxTextSystem"/>, which it
/// disposes with itself.
/// </summary>
internal sealed class OffscreenPlatform(string adapter) : IPlatform, IDisposable
{
    private readonly IDisposable? _ownTextSystem;
    private readonly Queue<Action> _posted = new();

    /// <summary>Vulkan and the real text system, as the Apple and Windows offscreen platforms have their own.</summary>
    public OffscreenPlatform()
        : this(OffscreenRenderer.Vulkan)
    {
        var text = new Fuju.Linux.Typography.LinuxTextSystem();
        TextSystem = text;
        _ownTextSystem = text;
    }

    /// <summary>Device pixels per logical pixel of the windows this platform opens.</summary>
    public float Scale { get; init; } = 1;

    public ITextSystem TextSystem { get; init; } = new BoxTextSystem();

    public List<OffscreenWindow> Windows { get; } = [];

    /// <summary>A context of the test's own for the windows' renderers (one whose device a test loses), instead of the shared one.</summary>
    public WgpuContext? Context { get; init; }

    /// <summary>The image decoder: none unless a test gives one.</summary>
    public Fuju.Imaging.IImageDecoder? ImageDecoder { get; init; }

    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        var window = new OffscreenWindow(options, events, Scale, Context is null ? OffscreenRenderer.Create(adapter) : WgpuRenderer.CreateOffscreen(Context));
        Windows.Add(window);
        return window;
    }

    public void Run(Action onReady) => onReady();

    public void Quit()
    {
    }

    public void Post(Action action)
    {
        lock (_posted)
        {
            _posted.Enqueue(action);
            Monitor.PulseAll(_posted);
        }
    }

    /// <summary>Runs posted actions, including ones they post, until none is left; returns how many ran.</summary>
    public int DrainPosted()
    {
        int count = 0;
        while (true)
        {
            Action action;
            lock (_posted)
            {
                if (!_posted.TryDequeue(out action!))
                    return count;
            }

            action();
            count++;
        }
    }

    /// <summary>Runs posted work and frames until a condition holds, waiting for work other threads post.</summary>
    public void PumpUntil(Func<bool> condition, int timeoutSeconds = 10)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            int ran;
            do
            {
                ran = DrainPosted();
                foreach (OffscreenWindow window in Windows)
                    ran += window.Settle();
            }
            while (ran > 0);
            if (condition())
                return;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("The condition did not become true.");
            lock (_posted)
            {
                if (_posted.Count == 0)
                    Monitor.Wait(_posted, 50);
            }
        }
    }

    public void Dispose()
    {
        foreach (OffscreenWindow window in Windows)
            window.Dispose();
        _ownTextSystem?.Dispose();
    }
}

/// <summary>
/// A text system that shapes every character as a box half the font size wide; enough for layout. With
/// <see cref="Solid"/>, each glyph's mask is a fully covered box (0.4 × 0.6 of the size, on the baseline), so a label
/// is drawn in exactly its colour somewhere; otherwise glyphs are empty.
/// </summary>
internal sealed class BoxTextSystem : ITextSystem
{
    public bool Solid { get; init; }

    public FontId ResolveFont(in FontDescriptor descriptor) => new(1);

    public FontMetrics GetFontMetrics(FontId font, float size) =>
        new(size * 0.8f, size * 0.2f, 0, size * 0.1f, size / 14, size * 0.3f, size / 14);

    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        output.Reserve(run.Length);
        for (int k = 0; k < run.Length; k++)
        {
            int i = run.IsRightToLeft ? run.Start + run.Length - 1 - k : run.Start + k;
            output.Add(new ShapedGlyph { Font = run.Font, Glyph = text[i], X = k * run.Size * 0.5f, Y = 0, Cluster = i });
        }

        output.EndRun(run.Length * run.Size * 0.5f);
    }

    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX)
    {
        if (!Solid || glyph == ' ')
            return new(0, 0, 0, 0, []);
        int width = Math.Max(1, (int)(size * 0.4f * scale));
        int height = Math.Max(1, (int)(size * 0.6f * scale));
        byte[] coverage = new byte[width * height];
        Array.Fill(coverage, (byte)255);
        return new(width, height, 0, -height, coverage);
    }
}

/// <summary>A window without a surface. Its frames are rendered offscreen and read back.</summary>
internal sealed class OffscreenWindow : IPlatformWindow
{
    private readonly CapturingRenderer _renderer;
    private TimeSpan _time;
    private bool _framePending;
    private bool _disposed;

    public OffscreenWindow(WindowOptions options, IWindowEvents events, float scale)
        : this(options, events, scale, OffscreenRenderer.Create(OffscreenRenderer.Vulkan))
    {
    }

    public OffscreenWindow(WindowOptions options, IWindowEvents events, float scale, WgpuRenderer renderer)
    {
        Events = events;
        Size = options.Size;
        Scale = scale;
        PixelSize = new PixelSize((int)MathF.Round(Size.Width * scale), (int)MathF.Round(Size.Height * scale));
        _renderer = new CapturingRenderer(renderer, this);
        renderer.ContentsLost = () => Events.OnRendererReset(); // As a window does.
    }

    /// <summary>Reads every frame back into one image (see <see cref="CapturingRenderer.ReuseImage"/>).</summary>
    public bool ReuseImage
    {
        get => _renderer.ReuseImage;
        set => _renderer.ReuseImage = value;
    }

    public IWindowEvents Events { get; }

    public Size Size { get; }

    public float Scale { get; }

    public PixelSize PixelSize { get; }

    public IRenderer Renderer => _renderer;

    /// <summary>What the last frame that rendered drew.</summary>
    public Image Image => _renderer.Last ?? throw new InvalidOperationException("Nothing has been rendered.");

    /// <summary>The layers of the last scene rendered.</summary>
    public int LastLayerCount => _renderer.LastLayerCount;

    public bool IsClosed { get; private set; }

    public void RequestFrame() => _framePending = true;

    /// <summary>Opens a popup with a surface of its own (the overlay controls' pixel tests).</summary>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events) =>
        Fuju.Tests.ControlPixels.OffscreenPopup.Create(this, request, events);

    /// <summary>Delivers frames, 8 ms apart, until the window stops asking for them; returns how many were delivered.</summary>
    public int Settle(int limit = 40)
    {
        int frames = 0;
        while (_framePending)
        {
            if (++frames > limit)
                throw new InvalidOperationException("The window kept requesting frames.");
            _framePending = false;
            _time += TimeSpan.FromMilliseconds(8);
            Events.OnFrame(_time);
        }

        return frames;
    }

    /// <summary>Delivers at most <paramref name="count"/> frames, for content that keeps animating (a blinking caret).</summary>
    public void Frames(int count)
    {
        for (int i = 0; i < count && _framePending; i++)
        {
            _framePending = false;
            _time += TimeSpan.FromMilliseconds(8);
            Events.OnFrame(_time);
        }
    }

    public void Move(Point point) => Events.OnPointer(new PointerEvent(PointerEventKind.Move, point, PointerButton.None));

    public void Down(Point point) => Events.OnPointer(new PointerEvent(PointerEventKind.Down, point, PointerButton.Primary) { ClickCount = 1 });

    public void Up(Point point) => Events.OnPointer(new PointerEvent(PointerEventKind.Up, point, PointerButton.Primary) { ClickCount = 1 });

    public void Leave() => Events.OnPointer(new PointerEvent(PointerEventKind.Leave, default, PointerButton.None));

    /// <summary>Moves to a point, presses and releases there, and delivers the frames that follow.</summary>
    public void Click(Point point)
    {
        Move(point);
        Down(point);
        Up(point);
        Settle();
    }

    public void Close()
    {
        if (IsClosed)
            return;
        IsClosed = true;
        Events.OnClosed();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Close();
        _renderer.Dispose();
    }
}

/// <summary>
/// Forwards everything to an offscreen <see cref="WgpuRenderer"/>, turning each <see cref="Render"/> into a
/// <see cref="WgpuRenderer.RenderToPixels"/> of the window's pixel size. Unlike the Apple tests' version it forwards the
/// mipmap members too, so images take the renderer's mipmapped path.
/// </summary>
internal sealed class CapturingRenderer(WgpuRenderer inner, OffscreenWindow window) : IRenderer
{
    public Image? Last { get; private set; }

    /// <summary>Whether frames of the same size are read back into one image instead of a new one each.</summary>
    public bool ReuseImage { get; set; }

    public int LastLayerCount { get; private set; }

    public int MaxTextureSize => inner.MaxTextureSize;

    public bool SupportsMipmaps => inner.SupportsMipmaps;

    public void Resize(PixelSize size) =>
        throw new InvalidOperationException("The core must not resize a window's surface; the platform owns it.");

    public void Render(Scene scene, Color clear)
    {
        Present(scene, clear, default);
        _kept = 0;
    }

    /// <summary>
    /// Draws only what changed since the frame the renderer keeps, as a window's renderer does, so that every test of a
    /// window's pixels sees frames drawn that way; a frame that changes nothing keeps the last image.
    /// </summary>
    public void Render(Scene scene, Color clear, FrameDamage damage)
    {
        if (damage.Frame != 0 && damage.Frame == _kept)
            return;
        if (_kept > 0 && damage.TryGetSince(_kept, out ReadOnlySpan<PixelRect> rects) && !rects.IsEmpty)
            Present(scene, clear, rects);
        else
            Present(scene, clear, default);
        _kept = damage.Frame;
    }

    private long _kept; // The number of the frame the renderer's kept frame holds.

    private void Present(Scene scene, Color clear, ReadOnlySpan<PixelRect> damage)
    {
        // With ReuseImage the image is reused while the size stays the same, so that allocation tests count only what
        // the core, the text system and the renderer allocate; otherwise each frame gets its own, which tests compare.
        PixelSize size = window.PixelSize;
        if (Last is null || !ReuseImage || Last.Width != size.Width || Last.Height != size.Height)
            Last = new Image(size.Width, size.Height, new byte[size.Width * size.Height * 4]);
        inner.RenderKeptToPixels(scene, size, clear, damage, Last.Bytes);
        LastLayerCount = scene.Layers.Length;
    }

    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => inner.RenderToPixels(scene, size, clear, rgba);

    public TextureId CreateTexture(PixelSize size, TextureFormat format) => inner.CreateTexture(size, format);

    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped) => inner.CreateTexture(size, format, mipmapped);

    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) =>
        inner.UpdateTexture(texture, x, y, width, height, pixels);

    public void DestroyTexture(TextureId texture) => inner.DestroyTexture(texture);

    public void Dispose() => inner.Dispose();
}
