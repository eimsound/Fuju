using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Window options and state on real AppKit windows: inactive opening, size limits, position, level, zoom, remembered
/// placement, backdrops and the custom title bar's frame. Windows are small and closed at once; none activates the
/// application.
/// </summary>
[TestClass]
public sealed unsafe class WindowFeatureTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static readonly nint SelIsKeyWindow = ObjC.Sel("isKeyWindow"u8);
    private static readonly nint SelLevel = ObjC.Sel("level"u8);
    private static readonly nint SelIsOpaque = ObjC.Sel("isOpaque"u8);
    private static readonly nint SelContentView = ObjC.Sel("contentView"u8);
    private static readonly nint SelIsKindOfClass = ObjC.Sel("isKindOfClass:"u8);
    private static readonly nint SelIsZoomed = ObjC.Sel("isZoomed"u8);
    private static readonly nint SelStyleMask = ObjC.Sel("styleMask"u8);
    private static readonly nint SelStandardUserDefaults = ObjC.Sel("standardUserDefaults"u8);
    private static readonly nint SelRemoveObjectForKey = ObjC.Sel("removeObjectForKey:"u8);

    private sealed class Events : IWindowEvents
    {
        public readonly List<WindowState> States = [];
        public readonly List<Point> Moves = [];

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

        public void OnStateChanged(WindowState state) => States.Add(state);

        public void OnMoved(Point position) => Moves.Add(position);
    }

    private static void OnMainThread(Action<ApplePlatform> body)
    {
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            using (ObjC.AutoreleasePool())
                body(platform);
        }, TestTimeout);
    }

    private static void Forget(string key)
    {
        nint defaults = Msg.Id(ObjC.Class("NSUserDefaults"u8), SelStandardUserDefaults);
        foreach (string name in new[] { "NSWindow Frame " + key, "Fuju Window State " + key })
        {
            nint text = Foundation.NewString(name);
            Msg.Void(defaults, SelRemoveObjectForKey, text);
            ObjC.Release(text);
        }
    }

    [TestMethod]
    public void AnInactiveWindowIsNotKeyAndOptionsApply()
    {
        bool key = true;
        long level = -1;
        Point position = default;
        Size size = default;
        Size clamped = default;
        OnMainThread(platform =>
        {
            MacWindow window = (MacWindow)platform.CreateWindow(new WindowOptions("Inactive", new Size(200, 120))
            {
                ShowInactive = true,
                AlwaysOnTop = true,
                Position = new Point(40, 50),
                MinSize = new Size(150, 100),
                MaxSize = new Size(400, 300),
            }, new Events());
            key = Msg.Bool(window.NativeWindow, SelIsKeyWindow) != 0;
            level = Msg.Int(window.NativeWindow, SelLevel);
            position = window.Position;
            size = window.Size;
            window.SetContentSize(new Size(900, 900));
            clamped = window.Size;
            window.Close();
            window.Dispose();
        });

        Assert.IsFalse(key, "ShowInactive: not the key window");
        Assert.AreEqual(3L, level, "always on top is the floating level");
        Assert.AreEqual(new Point(40, 50), position);
        Assert.AreEqual(new Size(200, 120), size);
        Assert.AreEqual(new Size(400, 300), clamped, "the content stays within the maximum size");
    }

    [TestMethod]
    public void ZoomingIsMaximisingAndIsReported()
    {
        WindowState afterZoom = default, afterRestore = default;
        bool zoomed = false;
        Events events = new();
        OnMainThread(platform =>
        {
            MacWindow window = (MacWindow)platform.CreateWindow(new WindowOptions("Zoom", new Size(200, 120)) { ShowInactive = true }, events);
            window.SetState(WindowState.Maximized);
            zoomed = Msg.Bool(window.NativeWindow, SelIsZoomed) != 0;
            afterZoom = window.State;
            window.SetState(WindowState.Normal);
            afterRestore = window.State;
            window.Close();
            window.Dispose();
        });

        Assert.IsTrue(zoomed);
        Assert.AreEqual(WindowState.Maximized, afterZoom);
        Assert.AreEqual(WindowState.Normal, afterRestore);
        CollectionAssert.AreEqual(new[] { WindowState.Maximized, WindowState.Normal }, events.States);
    }

    [TestMethod]
    public void APlacementKeyRemembersWhereTheWindowWas()
    {
        string key = "FujuTest " + Guid.NewGuid().ToString("N");
        Point reopened = default;
        Size reopenedSize = default;
        using var domain = UserDefaultsDomain.Track();
        try
        {
            OnMainThread(platform =>
            {
                MacWindow first = (MacWindow)platform.CreateWindow(new WindowOptions("Remember", new Size(220, 140)) { ShowInactive = true, PlacementKey = key }, new Events());
                first.SetContentSize(new Size(260, 150));
                first.SetPosition(new Point(70, 80));
                first.Close();
                first.Dispose();

                MacWindow second = (MacWindow)platform.CreateWindow(new WindowOptions("Remember", new Size(220, 140)) { ShowInactive = true, PlacementKey = key }, new Events());
                reopened = second.Position;
                reopenedSize = second.Size;
                second.Close();
                second.Dispose();
            });
        }
        finally
        {
            MainThread.Invoke(() => Forget(key), TestTimeout);
        }

        Assert.AreEqual(new Point(70, 80), reopened);
        Assert.AreEqual(new Size(260, 150), reopenedSize);
    }

    [TestMethod]
    public void BackdropsMakeTheWindowTransparentAndMaterialsSitBehindTheContent()
    {
        bool opaque = true, layerTransparent = false, effect = false, solidAgain = false, effectGone = false;
        bool transparentOpaque = true, transparentEffect = true, windowsOnlyOpaque = false, glass = false, glassContent = false;
        long material = 0, blending = -1, glassStyle = -1;
        OnMainThread(platform =>
        {
            var vibrant = new Backdrop
            {
                Windows = WindowsBackdrop.Mica,
                MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.Sidebar, MacBlendingMode.BehindWindow),
            };
            MacWindow mica = (MacWindow)platform.CreateWindow(new WindowOptions("Sidebar", new Size(200, 120)) { ShowInactive = true, Backdrop = vibrant }, new Events());
            opaque = Msg.Bool(mica.NativeWindow, SelIsOpaque) != 0;
            layerTransparent = ((MetalRenderer)mica.Renderer).IsTransparent;
            nint content = Msg.Id(mica.NativeWindow, SelContentView);
            effect = Msg.Bool(content, SelIsKindOfClass, ObjC.Class("NSVisualEffectView"u8)) != 0;
            material = Msg.Int(content, ObjC.Sel("material"u8));
            blending = Msg.Int(content, ObjC.Sel("blendingMode"u8));
            mica.SetBackdrop(Backdrop.Solid);
            solidAgain = Msg.Bool(mica.NativeWindow, SelIsOpaque) != 0 && !((MetalRenderer)mica.Renderer).IsTransparent;
            effectGone = Msg.Id(mica.NativeWindow, SelContentView) == mica.NativeView;
            mica.Close();
            mica.Dispose();

            MacWindow windowsOnly = (MacWindow)platform.CreateWindow(new WindowOptions("Windows", new Size(200, 120)) { ShowInactive = true, Backdrop = new Backdrop { Windows = WindowsBackdrop.Mica } }, new Events());
            windowsOnlyOpaque = Msg.Bool(windowsOnly.NativeWindow, SelIsOpaque) != 0 && windowsOnly.GetMaterialSupport(new Backdrop { Windows = WindowsBackdrop.Mica }) == MaterialSupport.None;
            windowsOnly.Close();
            windowsOnly.Dispose();

            MacWindow liquid = (MacWindow)platform.CreateWindow(new WindowOptions("Glass", new Size(200, 120)) { ShowInactive = true, Backdrop = new Backdrop { MacOS = MacBackdrop.Glass(MacGlassStyle.Clear) } }, new Events());
            nint glassView = Msg.Id(liquid.NativeWindow, SelContentView);
            glass = Msg.Bool(glassView, SelIsKindOfClass, ObjC.Class("NSGlassEffectView"u8)) != 0;
            glassContent = glass && Msg.Id(glassView, SelContentView) == liquid.NativeView;
            glassStyle = glass ? Msg.Int(glassView, ObjC.Sel("style"u8)) : -1;
            liquid.Close();
            liquid.Dispose();

            MacWindow clear = (MacWindow)platform.CreateWindow(new WindowOptions("Clear", new Size(200, 120)) { ShowInactive = true, Backdrop = Backdrop.Transparent }, new Events());
            transparentOpaque = Msg.Bool(clear.NativeWindow, SelIsOpaque) != 0;
            transparentEffect = Msg.Id(clear.NativeWindow, SelContentView) != clear.NativeView;
            clear.Close();
            clear.Dispose();
        });

        Assert.IsFalse(opaque);
        Assert.IsTrue(layerTransparent);
        Assert.IsTrue(effect, "a visual effect view behind the Metal view");
        Assert.IsTrue(solidAgain);
        Assert.IsTrue(effectGone);
        Assert.IsFalse(transparentOpaque);
        Assert.IsFalse(transparentEffect, "no material for a transparent window");
        Assert.AreEqual(7L, material, "NSVisualEffectMaterialSidebar, as stated");
        Assert.AreEqual(0L, blending, "NSVisualEffectBlendingModeBehindWindow");
        Assert.IsTrue(windowsOnlyOpaque, "a backdrop stated for Windows only is solid on macOS");
        Assert.IsTrue(glass, "Liquid Glass is an NSGlassEffectView as the content view");
        Assert.IsTrue(glassContent, "with the Metal view embedded as its content view");
        Assert.AreEqual(1L, glassStyle, "NSGlassEffectViewStyleClear");
    }

    [TestMethod]
    public void ACustomTitleBarReachesTheTopAndKeepsTheTrafficLights()
    {
        nuint mask = 0;
        Rect controls = default;
        Size size = default;
        OnMainThread(platform =>
        {
            MacWindow window = (MacWindow)platform.CreateWindow(new WindowOptions("Custom", new Size(300, 160)) { ShowInactive = true, TitleBar = TitleBarStyle.Custom }, new Events());
            mask = Msg.UInt(window.NativeWindow, SelStyleMask);
            controls = window.SystemTitleBarControls;
            size = window.Size;
            window.Close();
            window.Dispose();
        });

        Assert.AreNotEqual((nuint)0, mask & (1 << 15), "a full-size content view");
        Assert.AreEqual(new Size(300, 160), size, "the content is the whole window");
        Assert.IsTrue(controls.Width > 40 && controls.Width < 120, "the traffic lights' area: " + controls.Width);
        Assert.IsTrue(controls.Height > 10 && controls.Height < 60, "and its height: " + controls.Height);
    }
}
