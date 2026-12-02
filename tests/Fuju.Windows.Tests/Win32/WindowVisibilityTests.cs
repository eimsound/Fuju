using System.Runtime.Versioning;
using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Hiding, showing and activating real windows (<see cref="Win32Window"/>). Every window opens inactive, and the
/// platform shows and restores without activating (<see cref="WindowsPlatform.OpensWindowsInactive"/>): activation is
/// counted, not performed.
/// </summary>
[TestClass]
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowVisibilityTests
{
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

    private static RECT Bounds(Win32Window window)
    {
        RECT rect;
        User32.GetWindowRect(window.NativeWindow, &rect);
        return rect;
    }

    [TestMethod]
    public void AHiddenWindowLeavesTheScreenAndTheTaskbarAndComesBackWhereItWasInItsState()
    {
        bool visibleBefore = false, visibleHidden = true, visibleAgain = false, iconicAgain = false;
        RECT before = default, again = default;
        Size size = default, sizeAgain = default;
        nint handle = 0, handleAgain = 0;
        With(new WindowOptions("Hidden", new Size(160, 90)) { Position = new Point(60, 70) }, new Events(), (_, window) =>
        {
            visibleBefore = User32.IsWindowVisible(window.NativeWindow) != 0;
            before = Bounds(window);
            size = window.Size;
            handle = window.NativeWindow;
            window.SetVisible(false);
            visibleHidden = User32.IsWindowVisible(window.NativeWindow) != 0;
            window.SetVisible(true);
            visibleAgain = User32.IsWindowVisible(window.NativeWindow) != 0;
            again = Bounds(window);
            sizeAgain = window.Size;
            handleAgain = window.NativeWindow;

            window.SetState(WindowState.Minimized);
            window.SetVisible(false);
            window.SetVisible(true);
            iconicAgain = User32.IsIconic(window.NativeWindow) != 0;
        });

        Assert.IsTrue(visibleBefore);
        Assert.IsFalse(visibleHidden, "hidden: not visible, so neither on the taskbar nor in Alt+Tab");
        Assert.IsTrue(visibleAgain);
        Assert.AreEqual(before.Left, again.Left);
        Assert.AreEqual(before.Top, again.Top);
        Assert.AreEqual(before.Right, again.Right);
        Assert.AreEqual(before.Bottom, again.Bottom);
        Assert.AreEqual(size, sizeAgain);
        Assert.AreEqual(handle, handleAgain, "the same window, with its swap chain");
        Assert.IsTrue(iconicAgain, "a window hidden minimised shows minimised");
    }

    [TestMethod]
    public void FramesWaitWhileTheWindowIsHidden()
    {
        bool deliveredWhileHidden = true, pendingAfterShow = true;
        With(new WindowOptions("Frames", new Size(120, 80)), new Events(), (platform, window) =>
        {
            window.SetVisible(false);
            window.RequestFrame();
            window.DeliverFrame(TimeSpan.FromSeconds(1));
            deliveredWhileHidden = !window.FrameRequested;
            window.SetVisible(true);
            window.DeliverFrame(TimeSpan.FromSeconds(2));
            pendingAfterShow = window.FrameRequested;
        });

        Assert.IsFalse(deliveredWhileHidden, "a hidden window keeps its frame request");
        Assert.IsFalse(pendingAfterShow, "delivered once it shows");
    }

    [TestMethod]
    public void AWindowOpenedHiddenShowsInItsInitialStateTheFirstTime()
    {
        bool visibleAtOpen = true, visibleShown = false, iconic = false;
        With(new WindowOptions("Later", new Size(120, 80)) { Hidden = true, State = WindowState.Minimized }, new Events(), (_, window) =>
        {
            visibleAtOpen = User32.IsWindowVisible(window.NativeWindow) != 0;
            window.SetVisible(true);
            visibleShown = User32.IsWindowVisible(window.NativeWindow) != 0;
            iconic = User32.IsIconic(window.NativeWindow) != 0;
        });

        Assert.IsFalse(visibleAtOpen);
        Assert.IsTrue(visibleShown);
        Assert.IsTrue(iconic, "the state it opens with applies when it first shows");
    }

    [TestMethod]
    public void ActivatingShowsAndRestoresTheWindowAndAsksForTheForeground()
    {
        bool visible = false, iconic = true;
        int requests = 0;
        var events = new Events();
        With(new WindowOptions("Activate", new Size(120, 80)), events, (_, window) =>
        {
            window.SetState(WindowState.Minimized);
            window.SetVisible(false);
            int before = Win32Window.ForegroundRequests;
            window.Activate();
            requests = Win32Window.ForegroundRequests - before;
            visible = User32.IsWindowVisible(window.NativeWindow) != 0;
            iconic = User32.IsIconic(window.NativeWindow) != 0;
        });

        Assert.IsTrue(visible);
        Assert.IsFalse(iconic, "restored");
        Assert.AreEqual(WindowState.Normal, events.States[^1], "the restore is reported");
        Assert.AreEqual(1, requests, "the foreground was asked for (the tests never take it)");
    }
}
