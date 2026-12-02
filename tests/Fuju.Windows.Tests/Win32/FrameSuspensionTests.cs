using System.Runtime.InteropServices;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Minimised and cloaked windows get no frames, and get them again when they can be seen.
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
    public void AMinimisedWindowGetsNoFramesUntilItIsRestored()
    {
        InteractiveSession.Require();
        int framesBefore = -1, framesWhileMinimised = -1, framesAfterRestore = -1;
        bool minimisedFlag = false, pending = false, restoredFlag = true, pendingAfterRestore = true;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                window.RequestFrame();
                window.DeliverFrame(TimeSpan.FromSeconds(1));
                framesBefore = events.Frames.Count;

                window.RequestFrame();
                NativeWindows.ShowWindow(window.NativeWindow, NativeWindows.SW_SHOWMINNOACTIVE);
                minimisedFlag = window.IsMinimized;
                window.DeliverFrame(TimeSpan.FromSeconds(2));
                framesWhileMinimised = events.Frames.Count;
                pending = window.FrameRequested;

                NativeWindows.ShowWindow(window.NativeWindow, NativeWindows.SW_SHOWNOACTIVATE);
                restoredFlag = window.IsMinimized;
                window.DeliverFrame(TimeSpan.FromSeconds(3));
                framesAfterRestore = events.Frames.Count;
                pendingAfterRestore = window.FrameRequested;
                window.Close();
            });
            window!.Dispose();
        });

        Assert.AreEqual(1, framesBefore);
        Assert.IsTrue(minimisedFlag);
        Assert.AreEqual(framesBefore, framesWhileMinimised, "no frames while minimised");
        Assert.IsTrue(pending, "the request is kept");
        Assert.IsFalse(restoredFlag);
        Assert.AreEqual(2, framesAfterRestore, "frames resume after restoring");
        Assert.IsFalse(pendingAfterRestore);
    }

    [TestMethod]
    public void ACloakedWindowGetsNoFramesUntilItCanBeSeenAgain()
    {
        InteractiveSession.Require();
        int framesBefore = -1, framesWhileCloaked = -1, framesAfterUncloak = -1;
        bool cloaked = false, pending = false, cloakedAfter = true, pendingAfter = true;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            IDisposable? waitCloak = null, waitUncloak = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(WindowTests.SmallWindow, events);
                window.RequestFrame();
                window.DeliverFrame(TimeSpan.FromSeconds(1));
                framesBefore = events.Frames.Count;

                window.RequestFrame();
                Cloak(window.NativeWindow, true);
                waitCloak = Loop.When(platform, () => window.IsCloaked, () =>
                {
                    cloaked = window.IsCloaked;
                    window.DeliverFrame(TimeSpan.FromSeconds(2));
                    framesWhileCloaked = events.Frames.Count;
                    pending = window.FrameRequested;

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
            });
            waitUncloak?.Dispose();
            waitCloak?.Dispose();
            window!.Dispose();
        });

        Assert.AreEqual(1, framesBefore);
        Assert.IsTrue(cloaked, "the cloak event arrived");
        Assert.AreEqual(framesBefore, framesWhileCloaked, "no frames while cloaked");
        Assert.IsTrue(pending, "the request is kept");
        Assert.IsFalse(cloakedAfter);
        Assert.AreEqual(2, framesAfterUncloak, "frames resume once uncloaked");
        Assert.IsFalse(pendingAfter);
    }
}
