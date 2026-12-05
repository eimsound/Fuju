using System.Runtime.InteropServices;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Cloaked windows get no frames, and get them again when they can be seen.
/// </summary>
[TestClass]
public sealed partial class FrameSuspensionTests
{
    [LibraryImport("dwmapi")]
    private static unsafe partial int DwmSetWindowAttribute(nint window, uint attribute, void* value, uint size);

    private const uint DWMWA_CLOAK = 13;

    private static unsafe void Cloak(nint window, bool cloak)
    {
        int value = cloak ? 1 : 0;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(window, DWMWA_CLOAK, &value, sizeof(int)));
    }

    [TestMethod]
    public void ACloakedWindowGetsNoFramesUntilItCanBeSeenAgain()
    {
        InteractiveSession.Require();
        int framesBefore = -1, framesWhileCloaked = -1, framesAfterUncloak = -1;
        bool cloaked = false, pending = false, cloakedAfter = true, pendingAfter = true, polling = true;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            IDisposable? waitUncloak = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                window.RequestFrame();
                window.DeliverFrame(TimeSpan.FromSeconds(1));
                framesBefore = events.Frames.Count;

                // Delivered at once, before the cloak event can have arrived, as a tick of the pacer may be.
                window.RequestFrame();
                Cloak(window.NativeWindow, true);
                window.DeliverFrame(TimeSpan.FromSeconds(2));
                framesWhileCloaked = events.Frames.Count;
                pending = window.FrameRequested;
                cloaked = window.IsCloaked;
                polling = window.CloakTimerArmed;

                Cloak(window.NativeWindow, false);
                waitUncloak = Loop.When(platform, () => !window.IsCloaked, () =>
                {
                    cloakedAfter = window.IsCloaked;
                    window.DeliverFrame(TimeSpan.FromSeconds(3));
                    framesAfterUncloak = events.Frames.Count;
                    pendingAfter = window.FrameRequested;
                    window.Close();
                });
            });
            waitUncloak?.Dispose();
            window!.Dispose();
        });

        Assert.AreEqual(1, framesBefore);
        Assert.AreEqual(framesBefore, framesWhileCloaked, "no frames while cloaked");
        Assert.IsTrue(pending, "the request is kept");
        Assert.IsTrue(cloaked, "the window knows it is cloaked");
        Assert.IsFalse(polling, "with the hook, a cloaked window with a frame waiting sleeps until the event");
        Assert.IsFalse(cloakedAfter, "the uncloak event arrived");
        Assert.AreEqual(2, framesAfterUncloak, "frames resume once uncloaked");
        Assert.IsFalse(pendingAfter);
    }

    [TestMethod]
    public void TheCloakEventAloneTellsAWindowItIsCloaked()
    {
        InteractiveSession.Require();
        bool cloaked = false;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            IDisposable? waitCloak = null, waitUncloak = null;
            Loop.Run(platform, () =>
            {
                // No frame is requested, so no frame reads the cloaked state: only the event can set it.
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                Cloak(window.NativeWindow, true);
                waitCloak = Loop.When(platform, () => window.IsCloaked, () =>
                {
                    cloaked = true;
                    Cloak(window.NativeWindow, false);
                    waitUncloak = Loop.When(platform, () => !window.IsCloaked, window.Close);
                });
            });
            waitUncloak?.Dispose();
            waitCloak?.Dispose();
            window!.Dispose();
        });

        Assert.IsTrue(cloaked, "the cloak event arrived");
    }

    [TestMethod]
    public void ACloakedWindowResumesWithoutTheUncloakEvent()
    {
        InteractiveSession.Require();
        int framesWhileCloaked = -1, framesAfter = -1;
        bool cloaked = false, cloakedAfter = true;
        Recorder events = new();
        UiThread.Run(() =>
        {
            // No WinEvent hook, as where SetWinEventHook fails: the uncloak event never comes.
            using WindowsPlatform platform = new(null, SystemFallbacks.CloakEvents);
            Win32Window? window = null;
            IDisposable? waitFrame = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                window.RequestFrame();
                window.DeliverFrame(TimeSpan.FromSeconds(1));

                window.RequestFrame();
                Cloak(window.NativeWindow, true);
                window.DeliverFrame(TimeSpan.FromSeconds(2));
                framesWhileCloaked = events.Frames.Count;
                cloaked = window.IsCloaked;

                // The pending frame comes from the platform's own pacer once the window has resumed.
                Cloak(window.NativeWindow, false);
                waitFrame = Loop.When(platform, () => events.Frames.Count > framesWhileCloaked, () =>
                {
                    framesAfter = events.Frames.Count;
                    cloakedAfter = window.IsCloaked;
                    window.Close();
                });
            });
            waitFrame?.Dispose();
            window!.Dispose();
        });

        Assert.AreEqual(1, framesWhileCloaked, "no frame while cloaked");
        Assert.IsTrue(cloaked, "the window read that it is cloaked");
        Assert.IsFalse(cloakedAfter, "the window found the cloak gone");
        Assert.AreEqual(2, framesAfter, "the held frame is delivered");
    }
}
