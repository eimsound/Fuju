using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;
using Microsoft.Win32;
using static Fuju.Windows.Tests.Support.NativeWindows;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Window options and state on real windows: size limits, position, always on top, minimising and restoring without
/// activation, full screen, remembered placement, backdrops and the custom title bar's hit testing. Every window opens
/// inactive; nothing here activates a window.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WindowFeatureTests
{
    [LibraryImport("user32")]
    private static partial nint GetWindowLongPtrW(nint window, int index);

    private sealed class Events : IWindowEvents
    {
        public readonly List<WindowState> States = [];
        public readonly List<PointerEvent> Pointers = [];
        public Func<Point, FrameHit>? Frame;
        public int CloseRequests;

        public void OnFrame(TimeSpan timestamp)
        {
        }

        public void OnResize(Size size, float scale)
        {
        }

        public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

        public void OnCloseRequested() => CloseRequests++;

        public void OnClosed()
        {
        }

        public void OnStateChanged(WindowState state) => States.Add(state);

        public FrameHit HitTestFrame(Point position) => Frame?.Invoke(position) ?? FrameHit.Client;
    }

    private static void With(WindowOptions options, Events events, Action<WindowsPlatform, Win32Window> body)
    {
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new() { OpensWindowsInactive = true };
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(options with { ShowInactive = true }, events);
                try
                {
                    body(platform, window);
                }
                finally
                {
                    window.Close();
                }
            });
            window?.Dispose();
        });
    }

    [TestMethod]
    public void SizeLimitsPositionAndAlwaysOnTopApply()
    {
        Point position = default;
        Size clamped = default, small = default;
        bool topmost = false;
        With(new WindowOptions("Limits", new Size(200, 120)) { Position = new Point(40, 50), MinSize = new Size(150, 100), MaxSize = new Size(400, 300), AlwaysOnTop = true },
            new Events(), (_, window) =>
            {
                position = window.Position;
                topmost = (GetWindowLongPtrW(window.NativeWindow, User32.GWL_EXSTYLE) & (nint)User32.WS_EX_TOPMOST) != 0;
                window.SetContentSize(new Size(900, 900));
                clamped = window.Size;
                window.SetContentSize(new Size(20, 20));
                small = window.Size;
            });

        Assert.AreEqual(40f, position.X, 0.6f);
        Assert.AreEqual(50f, position.Y, 0.6f);
        Assert.IsTrue(topmost);
        Assert.AreEqual(400f, clamped.Width, 0.6f, "the maximum size holds");
        Assert.AreEqual(300f, clamped.Height, 0.6f);
        Assert.AreEqual(150f, small.Width, 0.6f, "so does the minimum");
        Assert.AreEqual(100f, small.Height, 0.6f);
    }

    [TestMethod]
    public void MinimisingRestoringAndFullScreenAreReported()
    {
        Events events = new();
        WindowState minimized = default, restored = default, full = default, back = default;
        RECT fullRect = default, monitor = default;
        With(new WindowOptions("State", new Size(200, 120)), events, (_, window) =>
        {
            ShowWindow(window.NativeWindow, SW_SHOWMINNOACTIVE);
            minimized = window.State;
            ShowWindow(window.NativeWindow, SW_SHOWNOACTIVATE);
            restored = window.State;
            window.SetState(WindowState.FullScreen);
            full = window.State;
            RECT r;
            GetWindowRect(window.NativeWindow, &r);
            fullRect = r;
            MONITORINFO info = new() { Size = (uint)sizeof(MONITORINFO) };
            User32.GetMonitorInfoW(User32.MonitorFromWindow(window.NativeWindow, User32.MONITOR_DEFAULTTONEAREST), &info);
            monitor = info.Monitor;
            window.SetState(WindowState.Normal);
            back = window.State;
        });

        Assert.AreEqual(WindowState.Minimized, minimized);
        Assert.AreEqual(WindowState.Normal, restored);
        Assert.AreEqual(WindowState.FullScreen, full);
        Assert.AreEqual(monitor.Left, fullRect.Left, "full screen covers the monitor");
        Assert.AreEqual(monitor.Right, fullRect.Right);
        Assert.AreEqual(monitor.Bottom, fullRect.Bottom);
        Assert.AreEqual(WindowState.Normal, back);
        CollectionAssert.AreEqual(new[] { WindowState.Minimized, WindowState.Normal, WindowState.FullScreen, WindowState.Normal }, events.States);
    }

    [TestMethod]
    public void APlacementKeyRemembersWhereTheWindowWasInTheRegistry()
    {
        string key = "FujuTest " + Guid.NewGuid().ToString("N");
        Point reopened = default;
        Size reopenedSize = default;
        bool written = false;
        string subKey = Win32Window.PlacementKeyPath;
        try
        {
            With(new WindowOptions("Remember", new Size(220, 140)) { PlacementKey = key }, new Events(), (_, window) =>
            {
                window.SetContentSize(new Size(260, 150));
                window.SetPosition(new Point(70, 80));
            });
            using (RegistryKey? placements = Registry.CurrentUser.OpenSubKey(subKey))
                written = placements?.GetValue(key) is byte[];
            With(new WindowOptions("Remember", new Size(220, 140)) { PlacementKey = key }, new Events(), (_, window) =>
            {
                reopened = window.Position;
                reopenedSize = window.Size;
            });
        }
        finally
        {
            using (RegistryKey? placements = Registry.CurrentUser.OpenSubKey(subKey, writable: true))
                placements?.DeleteValue(key, throwOnMissingValue: false);
            RegistryCleanup.DeleteEmpty(subKey, ApplicationIdentity.RegistryKey);
        }

        Assert.IsTrue(written, "a value under " + subKey);
        Assert.AreEqual(70f, reopened.X, 0.6f);
        Assert.AreEqual(80f, reopened.Y, 0.6f);
        Assert.AreEqual(260f, reopenedSize.Width, 0.6f);
        Assert.AreEqual(150f, reopenedSize.Height, 0.6f);
    }

    [TestMethod]
    public void ABackdropMakesATransparentSurfaceAndAsksForTheMaterial()
    {
        uint type = 0;
        bool noRedirection = false, transparent = false, macOnlySolid = false;
        With(new WindowOptions("Mac only", new Size(200, 120)) { Backdrop = new Backdrop { MacOS = MacBackdrop.Glass() } }, new Events(), (_, window) =>
        {
            // Stated for macOS only: solid here, with no transparent surface and no system backdrop.
            macOnlySolid = (GetWindowLongPtrW(window.NativeWindow, User32.GWL_EXSTYLE) & (nint)User32.WS_EX_NOREDIRECTIONBITMAP) == 0 &&
                !((D3D11Renderer)window.Renderer).IsTransparent && window.GetMaterialSupport(new Backdrop { MacOS = MacBackdrop.Glass() }) == MaterialSupport.None;
        });
        With(new WindowOptions("Mica", new Size(200, 120)) { Backdrop = new Backdrop { Windows = WindowsBackdrop.Mica, Linux = LinuxBackdrop.Blur } }, new Events(), (_, window) =>
        {
            noRedirection = (GetWindowLongPtrW(window.NativeWindow, User32.GWL_EXSTYLE) & (nint)User32.WS_EX_NOREDIRECTIONBITMAP) != 0;
            transparent = ((D3D11Renderer)window.Renderer).IsTransparent;
            uint value = 0;
            Dwmapi.DwmGetWindowAttribute(window.NativeWindow, Dwmapi.DWMWA_SYSTEMBACKDROP_TYPE, &value, sizeof(uint));
            type = value;
            window.SetBackdrop(new Backdrop { Windows = WindowsBackdrop.Acrylic });
            Dwmapi.DwmGetWindowAttribute(window.NativeWindow, Dwmapi.DWMWA_SYSTEMBACKDROP_TYPE, &value, sizeof(uint));
            type = type * 10 + value;
        });

        Assert.IsTrue(noRedirection);
        Assert.IsTrue(transparent);
        Assert.AreEqual(Dwmapi.DWMSBT_MAINWINDOW * 10 + Dwmapi.DWMSBT_TRANSIENTWINDOW, type, "Mica, then Acrylic");
        Assert.IsTrue(macOnlySolid, "a backdrop stated for macOS only is solid on Windows");
    }

    [TestMethod]
    public void ACustomTitleBarGivesTheClientTheTopAndAsksTheCoreWhatIsWhat()
    {
        Events events = new()
        {
            Frame = p => p.Y >= 32 ? FrameHit.Client : p.X >= 150 ? FrameHit.CloseButton : p.X >= 100 ? FrameHit.MaximizeButton : FrameHit.Caption,
        };
        nint caption = 0, maximize = 0, client = 0, top = 0;
        int clientTop = -1, windowTop = 0, closeRequests = 0;
        int downs = 0;
        With(new WindowOptions("Custom", new Size(200, 120)) { TitleBar = TitleBarStyle.Custom }, events, (_, window) =>
        {
            POINT origin = ToScreen(window.NativeWindow, 0, 0);
            RECT rect;
            GetWindowRect(window.NativeWindow, &rect);
            clientTop = origin.Y;
            windowTop = rect.Top;
            float s = window.Scale;
            nint At(float x, float y) => Position(origin.X + (int)(x * s), origin.Y + (int)(y * s));
            caption = SendMessageW(window.NativeWindow, User32.WM_NCHITTEST, 0, At(20, 16));
            maximize = SendMessageW(window.NativeWindow, User32.WM_NCHITTEST, 0, At(120, 16));
            client = SendMessageW(window.NativeWindow, User32.WM_NCHITTEST, 0, At(50, 80));
            top = SendMessageW(window.NativeWindow, User32.WM_NCHITTEST, 0, At(50, 0));
            SendMessageW(window.NativeWindow, User32.WM_NCLBUTTONDOWN, User32.HTCLOSE, At(170, 16));
            SendMessageW(window.NativeWindow, User32.WM_NCLBUTTONUP, User32.HTCLOSE, At(170, 16));
            closeRequests = events.CloseRequests;
            downs = events.Pointers.Count(p => p.Kind == PointerEventKind.Down);
        });

        Assert.AreEqual(windowTop, clientTop, "the client area reaches the top of the window");
        Assert.AreEqual(User32.HTCAPTION, caption);
        Assert.AreEqual(User32.HTMAXBUTTON, maximize, "the maximise button, for snap layouts");
        Assert.AreEqual(User32.HTCLIENT, client);
        Assert.AreEqual(User32.HTTOP, top, "the top resize border");
        Assert.AreEqual(1, closeRequests, "a release on the close button is a close request");
        Assert.AreEqual(1, downs, "the press was reported for the button's pressed look");
    }
}
