using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Apple.Typography;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// A platform whose windows have no surface: everything else is real. The text system is a
/// <see cref="CoreTextSystem"/>, and each window's renderer is an offscreen <see cref="MetalRenderer"/>
/// whose every frame is read back, so a test sees exactly what the window would have presented.
/// </summary>
/// <remarks>
/// The event loop is the test: it delivers frames and pointer events through <see cref="OffscreenWindow"/>.
/// Nothing here needs the main thread.
/// </remarks>
internal sealed class OffscreenPlatform : IPlatform, IDisposable
{
    private readonly CoreTextSystem _text = new();
    private readonly Queue<Action> _posted = new();

    /// <summary>Device pixels per logical pixel of the windows this platform opens.</summary>
    public float Scale { get; init; } = 1;

    public CoreTextSystem CoreText => _text;

    public ITextSystem TextSystem => _text;

    public List<OffscreenWindow> Windows { get; } = [];

    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        var window = new OffscreenWindow(options, events, Scale);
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

    /// <summary>The image decoder: none unless a test gives one.</summary>
    public Fuju.Imaging.IImageDecoder? ImageDecoder { get; init; }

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
        _text.Dispose();
    }
}

/// <summary>A window without a surface. Its frames are rendered offscreen and read back.</summary>
internal sealed partial class OffscreenWindow : IPlatformWindow
{
    private readonly CapturingRenderer _renderer;
    private TimeSpan _time;
    private bool _framePending;
    private bool _disposed;

    public OffscreenWindow(WindowOptions options, IWindowEvents events, float scale)
    {
        Events = events;
        Size = options.Size;
        Scale = scale;
        PixelSize = new PixelSize((int)MathF.Round(Size.Width * scale), (int)MathF.Round(Size.Height * scale));
        _renderer = new CapturingRenderer(MetalRenderer.CreateOffscreen(), this);
        _renderer.Inner.ContentsLost = () => Events.OnRendererReset();
    }

    /// <summary>The renderer's textures lose their contents, as on a new device; the window reports the reset.</summary>
    public void SimulateRendererReset() => _renderer.Inner.SimulateContentsLoss();

    public IWindowEvents Events { get; }

    public Size Size { get; }

    public float Scale { get; }

    public PixelSize PixelSize { get; }

    public IRenderer Renderer => _renderer;

    /// <summary>What the last frame that rendered drew.</summary>
    public Image Image => _renderer.Last ?? throw new InvalidOperationException("Nothing has been rendered.");

    /// <summary>The number of frames that rendered.</summary>
    public int RenderedFrames => _renderer.Frames;

    public bool IsClosed { get; private set; }

    public void RequestFrame() => _framePending = true;

    /// <summary>Opens a popup with a surface of its own (the overlay controls' pixel tests).</summary>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events) =>
        Fuju.Tests.ControlPixels.OffscreenPopup.Create(this, request, events);

    /// <summary>Delivers frames until the window stops asking for them; returns how many were delivered.</summary>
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

    public void Down(Point point) => Events.OnPointer(new PointerEvent(PointerEventKind.Down, point, PointerButton.Primary));

    public void Up(Point point) => Events.OnPointer(new PointerEvent(PointerEventKind.Up, point, PointerButton.Primary));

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
/// Forwards everything to an offscreen <see cref="MetalRenderer"/>, turning each <see cref="Render"/> into
/// a <see cref="MetalRenderer.RenderToPixels"/> of the window's pixel size.
/// </summary>
internal sealed class CapturingRenderer(MetalRenderer inner, OffscreenWindow window) : IRenderer
{
    public Image? Last { get; private set; }

    public int Frames { get; private set; }

    public int MaxTextureSize => inner.MaxTextureSize;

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
        {
            Frames++;
            return;
        }

        if (_kept > 0 && damage.TryGetSince(_kept, out ReadOnlySpan<PixelRect> rects) && !rects.IsEmpty)
            Present(scene, clear, rects);
        else
            Present(scene, clear, default);
        _kept = damage.Frame;
    }

    private long _kept; // The number of the frame the renderer's kept frame holds.

    private void Present(Scene scene, Color clear, ReadOnlySpan<PixelRect> damage)
    {
        PixelSize size = window.PixelSize;
        byte[] pixels = new byte[size.Width * size.Height * 4];
        inner.RenderKeptToPixels(scene, size, clear, damage, pixels);
        Last = new Image(size.Width, size.Height, pixels);
        Frames++;
    }

    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => inner.RenderToPixels(scene, size, clear, rgba);

    public TextureId CreateTexture(PixelSize size, TextureFormat format) => inner.CreateTexture(size, format);

    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) =>
        inner.UpdateTexture(texture, x, y, width, height, pixels);

    public void DestroyTexture(TextureId texture) => inner.DestroyTexture(texture);

    public bool SupportsMipmaps => inner.SupportsMipmaps;

    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped) => inner.CreateTexture(size, format, mipmapped);

    public MetalRenderer Inner => inner;

    public void Dispose() => inner.Dispose();
}
