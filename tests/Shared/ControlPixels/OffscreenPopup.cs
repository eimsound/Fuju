using Fuju.Platform;

namespace Fuju.Tests.ControlPixels;

/// <summary>
/// A popup of an offscreen window: a surface of its own, drawn by the real renderer and read back, so that the overlay
/// controls' pixel tests look at what a popup shows. Placed by <see cref="PopupPositioner"/> on a 1920 x 1080 screen at
/// the window's scale, with the owner's content at the screen's origin.
/// </summary>
internal sealed class OffscreenPopup : IPlatformPopup
{
    private readonly OffscreenWindow _surface;

    private OffscreenPopup(OffscreenWindow owner, in PopupRequest request, IWindowEvents events)
    {
        Owner = owner;
        Request = request;
        Placement = Resolve(request, owner.Scale);
        var size = new Size(Placement.Bounds.Width + (2 * request.Margin), Placement.Bounds.Height + (2 * request.Margin));
        _surface = new OffscreenWindow(new WindowOptions("popup", size), events, owner.Scale);
    }

    /// <summary>Every popup opened by an offscreen window, in order; a test settles and disposes them.</summary>
    public static List<OffscreenPopup> All { get; } = [];

    public OffscreenWindow Owner { get; }

    /// <summary>The popup's own surface: its frames, pointer events and image.</summary>
    public OffscreenWindow Surface => _surface;

    public PopupRequest Request { get; private set; }

    public PopupPlacement Placement { get; private set; }

    public Size Size => _surface.Size;

    public float Scale => _surface.Scale;

    public PixelSize PixelSize => _surface.PixelSize;

    public Fuju.Graphics.IRenderer Renderer => _surface.Renderer;

    public bool IsFocused => false;

    public static IPlatformPopup Create(OffscreenWindow owner, in PopupRequest request, IWindowEvents events)
    {
        var popup = new OffscreenPopup(owner, request, events);
        All.Add(popup);
        return popup;
    }

    private static PopupPlacement Resolve(in PopupRequest request, float scale)
    {
        Rect anchor = new(request.Anchor.X * scale, request.Anchor.Y * scale, request.Anchor.Width * scale, request.Anchor.Height * scale);
        PopupPlacement placed = PopupPositioner.Place(request, anchor, new Rect(0, 0, 1920, 1080), scale);
        Rect b = placed.Bounds;
        return new PopupPlacement(new Rect(b.X / scale, b.Y / scale, b.Width / scale, b.Height / scale), placed.Side);
    }

    public void Place(in PopupRequest request)
    {
        Request = request;
        Placement = Resolve(request, Owner.Scale); // The surface keeps its size: the tests' content does not change size.
    }

    public void RequestFrame() => _surface.RequestFrame();

    public void Close()
    {
        All.Remove(this);
        _surface.Close();
    }

    public void Dispose() => _surface.Dispose();
}
