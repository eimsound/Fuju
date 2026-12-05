using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>A screen of the test platform, in screen units: device pixels, as on Windows.</summary>
public readonly struct TestScreen : IEquatable<TestScreen>
{
    /// <summary>Describes a screen.</summary>
    public TestScreen(Rect Bounds, Rect WorkArea, float Scale)
    {
        this.Bounds = Bounds;
        this.WorkArea = WorkArea;
        this.Scale = Scale;
    }

    /// <summary>The whole screen.</summary>
    public Rect Bounds { get; init; }

    /// <summary>The part windows may use (without the task bar or the menu bar).</summary>
    public Rect WorkArea { get; init; }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale { get; init; }

    /// <inheritdoc/>
    public bool Equals(TestScreen other) => Bounds.Equals(other.Bounds) && WorkArea.Equals(other.WorkArea) && Scale.Equals(other.Scale);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TestScreen other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Bounds, WorkArea, Scale);

    /// <summary>Whether two screens are equal.</summary>
    public static bool operator ==(TestScreen left, TestScreen right) => left.Equals(right);

    /// <summary>Whether two screens differ.</summary>
    public static bool operator !=(TestScreen left, TestScreen right) => !left.Equals(right);
}

public partial class TestWindow
{
    /// <summary>The platform that created the window.</summary>
    public TestPlatform? Platform { get; init; }

    /// <summary>Where the content's top-left corner is, in screen units.</summary>
    public Point Origin { get; set; } = new(100, 100);

    /// <summary>The popups this window has open.</summary>
    public List<TestPopup> Popups { get; } = [];

    /// <inheritdoc/>
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        if (Platform is not { SupportsPopups: true } platform)
            return null;
        TestPopup popup;
        if (!platform.PaintsIntoSink)
            popup = new TestPopup(platform, this, request, events, new TestRenderer(platform.MaxTextureSize));
        else if (platform.NativeTextFields)
            popup = new NativeTextFieldTestPopup(platform, this, request, events, new RecordingPaintSink { MaxImageSize = platform.MaxTextureSize });
        else
            popup = new TestPopup(platform, this, request, events, new RecordingPaintSink { MaxImageSize = platform.MaxTextureSize });
        Popups.Add(popup);
        platform.Windows.Add(popup);
        return popup;
    }

    /// <summary>A point of the content in screen units.</summary>
    public Point ToScreen(Point logical) => new(Origin.X + logical.X * Scale, Origin.Y + logical.Y * Scale);
}

/// <summary>
/// A popup of the test platform, placed by <see cref="PopupPositioner"/> on the screens of <see cref="TestPlatform.Screens"/>
/// the way a platform with screen coordinates places one.
/// </summary>
public class TestPopup : TestWindow, IPlatformPopup
{
    internal TestPopup(TestPlatform platform, TestWindow owner, in PopupRequest request, IWindowEvents events, TestRenderer renderer)
        : base(new WindowOptions("popup", request.Size), events, owner.Scale, owner.FrameInterval, renderer)
    {
        Platform = platform;
        IsFocused = false;
        Owner = owner;
        Apply(request, report: false);
    }

    internal TestPopup(TestPlatform platform, TestWindow owner, in PopupRequest request, IWindowEvents events, RecordingPaintSink sink)
        : base(new WindowOptions("popup", request.Size), events, owner.Scale, owner.FrameInterval, sink)
    {
        Platform = platform;
        IsFocused = false;
        Owner = owner;
        Apply(request, report: false);
    }

    /// <summary>The window that opened the popup.</summary>
    public TestWindow Owner { get; }

    /// <summary>The placement the core asked for last: the anchor rectangle, the content size and the preferred side.</summary>
    public PopupRequest Request { get; private set; }

    /// <inheritdoc/>
    public PopupPlacement Placement { get; private set; }

    /// <summary>The content's bounds in screen units.</summary>
    public Rect ScreenBounds { get; private set; }

    /// <summary>How many times the popup was placed.</summary>
    public int Placements { get; private set; }

    /// <summary>Shown once its first frame has been rendered, as the contract asks.</summary>
    public bool IsShown => HasPresentedFrame && !IsClosed;

    /// <inheritdoc/>
    public void Place(in PopupRequest request) => Apply(request, report: true);

    /// <summary>The system dismisses the popup (a press on the title bar, the owner moved).</summary>
    public void SystemDismiss() => Events.OnCloseRequested();

    /// <inheritdoc/>
    public override void Close()
    {
        if (IsClosed)
            return;
        base.Close();
        Owner.Popups.Remove(this);
        Platform?.Windows.Remove(this);
    }

    private void Apply(in PopupRequest request, bool report)
    {
        Request = request;
        Placements++;
        Point topLeft = Owner.ToScreen(new Point(request.Anchor.X, request.Anchor.Y));
        Rect anchor = new(topLeft.X, topLeft.Y, request.Anchor.Width * Owner.Scale, request.Anchor.Height * Owner.Scale);
        TestScreen screen = Platform!.ScreenAt(new Point(anchor.X + anchor.Width / 2, anchor.Y + anchor.Height / 2));
        PopupPlacement placed = PopupPositioner.Place(request, anchor, screen.WorkArea, screen.Scale);
        ScreenBounds = placed.Bounds;
        Origin = new Point(placed.Bounds.X - request.Margin * screen.Scale, placed.Bounds.Y - request.Margin * screen.Scale);
        Placement = new PopupPlacement(
            new Rect((placed.Bounds.X - Owner.Origin.X) / Owner.Scale, (placed.Bounds.Y - Owner.Origin.Y) / Owner.Scale,
                placed.Bounds.Width / Owner.Scale, placed.Bounds.Height / Owner.Scale),
            placed.Side);
        Size size = new(placed.Bounds.Width / screen.Scale + 2 * request.Margin, placed.Bounds.Height / screen.Scale + 2 * request.Margin);
        if (size == Size && screen.Scale == Scale)
            return;
        Size = size;
        Scale = screen.Scale;
        PixelSize = PixelSizeOf(size, screen.Scale);
        SyncRendererSurfaceSize();
        if (report)
            Events.OnResize(size, screen.Scale);
    }
}

/// <summary>A test popup that provides native text fields, opened when <see cref="TestOptions.NativeTextFields"/> asks for them.</summary>
internal sealed class NativeTextFieldTestPopup(TestPlatform platform, TestWindow owner, in PopupRequest request, IWindowEvents events, RecordingPaintSink sink)
    : TestPopup(platform, owner, request, events, sink), IPlatformNativeTextFields
{
    public IPlatformNativeTextField? CreateTextField(INativeTextFieldClient client) => AddNativeTextField(client);
}
