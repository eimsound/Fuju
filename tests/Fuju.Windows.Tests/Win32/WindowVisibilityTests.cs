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
