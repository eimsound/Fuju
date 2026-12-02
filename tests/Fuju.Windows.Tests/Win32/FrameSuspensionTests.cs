using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Minimised, cloaked and occluded windows get no frames, and get them again when they can be seen.
/// </summary>
/// <remarks>
/// Each test drives a window that asks for a frame from every frame, as an animation does, and changes only that
/// window: it is minimised and restored without activation, cloaked by the desktop window manager (which hides it
/// as it hides windows on another virtual desktop), or covered by a second window of the test's own.
/// </remarks>
[TestClass]
public sealed partial class FrameSuspensionTests
{
    public TestContext TestContext { get; set; } = null!;

    [LibraryImport("dwmapi")]
    private static unsafe partial int DwmSetWindowAttribute(nint window, uint attribute, void* value, uint size);

    private const uint DWMWA_CLOAK = 13;

    private static unsafe void Cloak(nint window, bool cloak)
    {
        int value = cloak ? 1 : 0;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(window, DWMWA_CLOAK, &value, sizeof(int)));
    }

    /// <summary>
    /// Runs an animating window through steps at the given times (milliseconds after the window opened); each
    /// step receives the window and the number of frames delivered so far.
    /// </summary>
    private static void Animate(params (int Milliseconds, Action<Win32Window, WindowsPlatform, int> Step)[] steps)
    {
        InteractiveSession.Require();
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Scene scene = new();
            List<Timer> timers = [];
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                events.Frame = _ =>
                {
                    WindowTests.DrawSomething(window, scene);
                    window.RequestFrame();
                };
                window.RequestFrame();
                foreach ((int milliseconds, Action<Win32Window, WindowsPlatform, int> step) in steps)
                    timers.Add(Loop.After(platform, milliseconds, () => step(window, platform, events.Frames.Count)));
            });
            foreach (Timer timer in timers)
                timer.Dispose();
            window!.Dispose();
        });
    }

    [TestMethod]
    public void AMinimisedWindowGetsNoFramesUntilItIsRestored()
    {
        int beforeMinimise = 0, atMinimise = 0, whileMinimised = 0, afterRestore = 0;
        bool minimisedFlag = false, pending = false, restoredFlag = true;
        Animate(
            (250, (window, _, frames) =>
            {
                beforeMinimise = frames;
                NativeWindows.ShowWindow(window.NativeWindow, NativeWindows.SW_SHOWMINNOACTIVE);
            }),
            (300, (window, _, frames) => atMinimise = frames),
            (700, (window, _, frames) =>
            {
                whileMinimised = frames;
                minimisedFlag = window.IsMinimized;
                pending = window.FrameRequested;
                NativeWindows.ShowWindow(window.NativeWindow, NativeWindows.SW_SHOWNOACTIVATE);
                restoredFlag = window.IsMinimized;
            }),
            (1100, (window, _, frames) =>
            {
                afterRestore = frames;
                window.Close();
            }));

        TestContext.WriteLine($"frames: {beforeMinimise} before minimising, {atMinimise} shortly after, {whileMinimised} after 400 ms minimised, {afterRestore} 400 ms after restoring");
        Assert.IsTrue(beforeMinimise > 5, "the window animated");
        Assert.AreEqual(atMinimise, whileMinimised, "no frames while minimised");
        Assert.IsTrue(minimisedFlag);
        Assert.IsTrue(pending, "the request is kept");
        Assert.IsFalse(restoredFlag);
        Assert.IsTrue(afterRestore > whileMinimised + 5, "frames resume after restoring");
    }

    [TestMethod]
    public void ACloakedWindowGetsNoFramesUntilItCanBeSeenAgain()
    {
        int atCloak = 0, whileCloaked = 0, afterUncloak = 0;
        bool occluded = false, cloaked = false, suspendedAfter = true;
        Animate(
            (250, (window, _, frames) => Cloak(window.NativeWindow, true)),
            (450, (window, _, frames) => atCloak = frames),
            (850, (window, _, frames) =>
            {
                whileCloaked = frames;
                occluded = window.IsOccluded;
                cloaked = window.IsCloaked;
                Cloak(window.NativeWindow, false);
            }),
            (1500, (window, _, frames) =>
            {
                afterUncloak = frames;
                suspendedAfter = window.IsOccluded || window.IsCloaked;
                window.Close();
            }));

        TestContext.WriteLine($"frames: {atCloak} 200 ms after cloaking, {whileCloaked} 400 ms later, {afterUncloak} 650 ms after uncloaking");
        Assert.IsTrue(cloaked, "the cloak event arrived");
        Assert.AreEqual(atCloak, whileCloaked, "no frames while cloaked");
        Assert.IsFalse(suspendedAfter);
        Assert.IsTrue(afterUncloak > whileCloaked + 5, "frames resume once a test present finds the window visible");
    }

    [TestMethod]
    public void ACoveredWindowIsReportedAsTheSystemReportsIt()
    {
        // Whether a flip-model window that another window covers completely counts as occluded is the system's
        // decision; this records it, and checks that frames come back when the cover goes.
        bool occluded = false, occludedAfter = true;
        int whileCovered = 0, atCover = 0, afterUncover = 0;
        Win32Window? cover = null;
        Animate(
            (250, (window, platform, frames) =>
            {
                cover = (Win32Window)platform.CreateWindow(new WindowOptions("Fuju cover", new Size(320, 240)) { ShowInactive = true }, new Recorder());
                unsafe
                {
                    Fuju.Windows.Interop.RECT rect;
                    NativeWindows.GetWindowRect(window.NativeWindow, &rect);
                    NativeWindows.SetWindowPos(cover.NativeWindow, 0, rect.Left - 40, rect.Top - 40,
                        rect.Right - rect.Left + 80, rect.Bottom - rect.Top + 80, NativeWindows.SWP_NOACTIVATE);
                }
            }),
            (500, (window, _, frames) => atCover = frames),
            (900, (window, _, frames) =>
            {
                whileCovered = frames;
                occluded = window.IsOccluded;
                cover!.Close();
                cover.Dispose();
            }),
            (1500, (window, _, frames) =>
            {
                afterUncover = frames;
                occludedAfter = window.IsOccluded;
                window.Close();
            }));

        TestContext.WriteLine($"covered: occluded {occluded}; frames {atCover} then {whileCovered} while covered, {afterUncover} after");
        if (occluded)
            Assert.AreEqual(atCover, whileCovered, "no frames while covered");
        Assert.IsFalse(occludedAfter);
        Assert.IsTrue(afterUncover > whileCovered + 5, "frames go on once the cover is gone");
    }
}
