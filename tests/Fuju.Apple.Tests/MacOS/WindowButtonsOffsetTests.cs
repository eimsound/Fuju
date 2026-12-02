using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// <see cref="WindowOptions.WindowButtonsOffset"/> on real AppKit windows: the traffic lights move by the offset, stay
/// moved after a resize, and the rectangle and insets the application reads follow them. Windows are small, opened
/// without taking the focus and closed at once.
/// </summary>
[TestClass]
public sealed class WindowButtonsOffsetTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
    private static readonly Point Offset = new(20, 12);

    private static readonly nint SelStandardWindowButton = ObjC.Sel("standardWindowButton:"u8);
    private static readonly nint SelFrame = ObjC.Sel("frame"u8);
    private static readonly nint SelConvertRectToView = ObjC.Sel("convertRect:toView:"u8);

    private sealed class Events : IWindowEvents
    {
        public void OnFrame(TimeSpan timestamp)
        {
        }

        public void OnResize(Size size, float scale)
        {
        }

        public void OnPointer(in PointerEvent pointerEvent)
        {
        }

        public void OnCloseRequested()
        {
        }

        public void OnClosed()
        {
        }
    }

    /// <summary>The close, minimise and zoom buttons' frames in window coordinates (bottom-left origin).</summary>
    private static CGRect[] ButtonFrames(MacWindow window)
    {
        CGRect[] frames = new CGRect[3];
        for (nuint kind = 0; kind < 3; kind++)
        {
            nint button = Msg.Id(window.NativeWindow, SelStandardWindowButton, kind);
            CGRect own = Msg.Rect(button, SelFrame);
            frames[kind] = Msg.Rect(button, SelConvertRectToView, new CGRect(0, 0, own.Size.Width, own.Size.Height), 0);
        }

        return frames;
    }

    private static MacWindow Open(ApplePlatform platform, Point offset) =>
        (MacWindow)platform.CreateWindow(new WindowOptions("Buttons", new Size(300, 160))
        {
            ShowInactive = true,
            TitleBar = TitleBarStyle.Custom,
            WindowButtonsOffset = offset,
        }, new Events());

    private static void AssertMoved(CGRect[] defaults, CGRect[] moved, string when)
    {
        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(defaults[i].Origin.X + Offset.X, moved[i].Origin.X, 0.01, when + ": button " + i + " moves inward by the offset");
            Assert.AreEqual(defaults[i].Origin.Y - Offset.Y, moved[i].Origin.Y, 0.01, when + ": button " + i + " moves down by the offset");
            Assert.AreEqual(defaults[i].Size.Width, moved[i].Size.Width, 0.01);
        }
    }

    [TestMethod]
    public void TheTrafficLightsMoveByTheOffsetAndStayMovedAfterAResize()
    {
        ApplePlatform platform = new();
        CGRect[] defaults = [], moved = [], resized = [];
        Rect defaultControls = default, movedControls = default;
        MacWindow? plain = null, offset = null;
        MainThread.Invoke(() =>
        {
            using (ObjC.AutoreleasePool())
            {
                plain = Open(platform, default);
                offset = Open(platform, Offset);
            }
        }, TestTimeout);
        try
        {
            // Between the calls the main run loop runs, and AppKit with it: what it lays out has been laid out.
            MainThread.Invoke(() =>
            {
                using (ObjC.AutoreleasePool())
                {
                    defaults = ButtonFrames(plain!);
                    moved = ButtonFrames(offset!);
                    defaultControls = plain!.SystemTitleBarControls;
                    movedControls = offset!.SystemTitleBarControls;
                    offset!.SetContentSize(new Size(360, 200));
                }
            }, TestTimeout);
            MainThread.Invoke(() =>
            {
                using (ObjC.AutoreleasePool())
                    resized = ButtonFrames(offset!);
            }, TestTimeout);
        }
        finally
        {
            MainThread.Invoke(() =>
            {
                plain?.Close();
                plain?.Dispose();
                offset?.Close();
                offset?.Dispose();
            }, TestTimeout);
        }

        AssertMoved(defaults, moved, "opened");
        Assert.AreEqual(defaults[1].Origin.X - defaults[0].Origin.X, moved[1].Origin.X - moved[0].Origin.X, 0.01, "the spacing stays");

        // After the resize the window is 40 points taller: the same distance from the top means 40 more from the bottom.
        CGRect[] shifted = new CGRect[3];
        for (int i = 0; i < 3; i++)
            shifted[i] = new CGRect(defaults[i].Origin.X, defaults[i].Origin.Y + 40, defaults[i].Size.Width, defaults[i].Size.Height);
        AssertMoved(shifted, resized, "resized");

        Assert.AreEqual(defaultControls.Width + Offset.X, movedControls.Width, 0.01, "the controls' area reaches as far past the moved lights");
        Assert.AreEqual(defaultControls.Height + Offset.Y, movedControls.Height, 0.01, "and as far below them");
        Assert.AreEqual(0f, movedControls.X);
    }

    /// <summary>The window is given its control, which is attached before its host holds the platform window.</summary>
    private sealed class InsetsApp(Point offset) : App
    {
        private readonly AppWindow _control = new();
        public Insets Insets;
        public Insets MirroredInsets;
        public Insets ChangedInsets;

        protected override Window MainWindow() => new("Insets", new Size(320, 120), () => Stack())
        {
            ShowInactive = true,
            TitleBar = TitleBarStyle.Custom,
            WindowButtonsOffset = offset,
            Control = _control,
        };

        protected override void OnStarted()
        {
            AppWindow window = _control;
            Insets = window.TitleBarInsets;
            window.Direction = LayoutDirection.RightToLeft;
            MirroredInsets = window.TitleBarInsets;
            window.WindowButtonsOffset = default;
            ChangedInsets = window.TitleBarInsets;
            _ = Quit();
        }
    }

    private static InsetsApp Run(Point offset)
    {
        using var platform = new ApplePlatform();
        var app = new InsetsApp(offset);
        MainThread.Invoke(() =>
        {
            using IDisposable watchdog = RunLoopTimer.After(10, platform.Quit);
            App.Run(app, platform);
        }, TestTimeout);
        return app;
    }

    [TestMethod]
    public void TheTitleBarInsetsFollowTheMovedLightsMirroredAndWhenTheOffsetChanges()
    {
        InsetsApp plain = Run(default);
        InsetsApp moved = Run(Offset);

        Assert.IsGreaterThan(40f, plain.Insets.Start, "read as the window opens");
        Assert.AreEqual(plain.Insets.Start + Offset.X, moved.Insets.Start, 0.01, "the start inset grows by the horizontal offset");
        Assert.AreEqual(0f, moved.Insets.End);
        Assert.AreEqual(plain.MirroredInsets.End + Offset.X, moved.MirroredInsets.End, 0.01,
            "mirrored, the lights' edge is the end, and the offset is measured from it");
        Assert.AreEqual(0f, moved.MirroredInsets.Start);
        Assert.AreEqual(plain.MirroredInsets.End, moved.ChangedInsets.End, 0.01, "set back to zero while open, the lights return");
    }
}
