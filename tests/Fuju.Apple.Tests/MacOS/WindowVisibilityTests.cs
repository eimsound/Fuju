using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Hiding, showing and activating real AppKit windows (<see cref="MacWindow"/>), and the Dock's reopen request. Windows
/// are small and closed at once; none activates the application (activation is counted, not performed).
/// </summary>
[TestClass]
public sealed partial class WindowVisibilityTests
{
    [LibraryImport(Libraries.ObjC, EntryPoint = "objc_msgSend")]
    private static partial byte SendReopen(nint self, nint sel, nint app, byte hasVisibleWindows);

    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static class Sel
    {
        internal static readonly nint IsVisible = ObjC.Sel("isVisible"u8);
        internal static readonly nint IsZoomed = ObjC.Sel("isZoomed"u8);
        internal static readonly nint ContentView = ObjC.Sel("contentView"u8);
        internal static readonly nint Delegate = ObjC.Sel("delegate"u8);
        internal static readonly nint ShouldHandleReopen = ObjC.Sel("applicationShouldHandleReopen:hasVisibleWindows:"u8);
    }

    private sealed class Events : IWindowEvents
    {
        public readonly List<WindowState> States = [];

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

    private static bool Visible(MacWindow window) => Msg.Bool(window.NativeWindow, Sel.IsVisible) != 0;

    [TestMethod]
    public void AHiddenWindowLeavesTheScreenAndComesBackWhereItWasWithItsContent()
    {
        bool visibleBefore = false, visibleHidden = true, visibleAgain = false;
        bool sameView = false;
        Point position = default, positionAgain = default;
        Size size = default, sizeAgain = default;
        OnMainThread(platform =>
        {
            var window = (MacWindow)platform.CreateWindow(new WindowOptions("Hidden", new Size(160, 90))
            {
                ShowInactive = true,
                Position = new Point(60, 70),
            }, new Events());
            try
            {
                visibleBefore = Visible(window);
                position = window.Position;
                size = window.Size;
                nint view = Msg.Id(window.NativeWindow, Sel.ContentView);

                window.SetVisible(false);
                visibleHidden = Visible(window);

                window.SetVisible(true);
                visibleAgain = Visible(window);
                positionAgain = window.Position;
                sizeAgain = window.Size;
                sameView = Msg.Id(window.NativeWindow, Sel.ContentView) == view;
            }
            finally
            {
                window.Close();
                window.Dispose();
            }
        });

        Assert.IsTrue(visibleBefore);
        Assert.IsFalse(visibleHidden, "hidden: ordered out, so off the screen and out of the window lists");
        Assert.IsTrue(visibleAgain);
        Assert.AreEqual(position, positionAgain);
        Assert.AreEqual(size, sizeAgain);
        Assert.IsTrue(sameView, "the same content view, with its layer");
    }

    [TestMethod]
    public void AWindowOpenedHiddenShowsInItsInitialStateTheFirstTime()
    {
        bool visibleAtOpen = true, visibleShown = false, zoomed = false;
        WindowState state = default;
        OnMainThread(platform =>
        {
            var events = new Events();
            var window = (MacWindow)platform.CreateWindow(new WindowOptions("Later", new Size(160, 90))
            {
                ShowInactive = true,
                Hidden = true,
                State = WindowState.Maximized,
            }, events);
            try
            {
                visibleAtOpen = Visible(window);
                window.SetVisible(true);
                visibleShown = Visible(window);
                zoomed = Msg.Bool(window.NativeWindow, Sel.IsZoomed) != 0;
                state = window.State;
            }
            finally
            {
                window.Close();
                window.Dispose();
            }
        });

        Assert.IsFalse(visibleAtOpen, "opened hidden: not shown");
        Assert.IsTrue(visibleShown);
        Assert.IsTrue(zoomed, "the state it opens with applies when it first shows");
        Assert.AreEqual(WindowState.Maximized, state);
    }

    [TestMethod]
    public void ActivatingShowsAHiddenWindowAndAsksForTheApplication()
    {
        bool visible = false;
        int requests = 0;
        OnMainThread(platform =>
        {
            var first = (MacWindow)platform.CreateWindow(new WindowOptions("First", new Size(120, 80)) { ShowInactive = true }, new Events());
            var second = (MacWindow)platform.CreateWindow(new WindowOptions("Second", new Size(120, 80)) { ShowInactive = true }, new Events());
            try
            {
                first.SetVisible(false);
                int before = MacWindow.ApplicationActivationRequests;
                first.Activate();
                requests = MacWindow.ApplicationActivationRequests - before;
                visible = Visible(first);
            }
            finally
            {
                second.Close();
                second.Dispose();
                first.Close();
                first.Dispose();
            }
        });

        Assert.IsTrue(visible);
        Assert.AreEqual(1, requests, "the application's activation was asked for (the tests never let it happen)");
    }

    [TestMethod]
    public void TheDocksReopenRequestShowsAHiddenWindowOnlyWhenNoneShows()
    {
        int calls = 0;
        byte withNoneShown = 1, withOneShown = 0;
        bool visibleAfter = false;
        OnMainThread(platform =>
        {
            var window = (MacWindow)platform.CreateWindow(new WindowOptions("Reopen", new Size(120, 80)) { ShowInactive = true }, new Events());
            nint app = MacApplication.Instance.NativeApplication;
            nint appDelegate = Msg.Id(app, Sel.Delegate);
            platform.ObserveReopenRequests(() =>
            {
                calls++;
                window.SetVisible(true);
                return true;
            });
            try
            {
                withOneShown = SendReopen(appDelegate, Sel.ShouldHandleReopen, app, 1);
                window.SetVisible(false);
                withNoneShown = SendReopen(appDelegate, Sel.ShouldHandleReopen, app, 0);
                visibleAfter = Visible(window);
            }
            finally
            {
                platform.ObserveReopenRequests(null);
                window.Close();
                window.Dispose();
            }
        });

        Assert.AreEqual(1, withOneShown, "a window shows: AppKit's own handling");
        Assert.AreEqual(0, withNoneShown, "the core showed the hidden window: nothing more for AppKit");
        Assert.AreEqual(1, calls);
        Assert.IsTrue(visibleAfter);
    }
}
