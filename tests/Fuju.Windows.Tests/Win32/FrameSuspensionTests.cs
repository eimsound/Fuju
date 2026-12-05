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
        bool cloaked = false, pending = false, cloakedAfter = true, pendingAfter = true;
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
        Assert.IsFalse(cloakedAfter, "the uncloak event arrived");
        Assert.AreEqual(2, framesAfterUncloak, "frames resume once uncloaked");
        Assert.IsFalse(pendingAfter);
    }
}
