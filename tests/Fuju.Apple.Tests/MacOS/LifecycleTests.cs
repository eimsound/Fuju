using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// What the platform tells the core's lifecycle on macOS: a window's occlusion, the computer's sleep and the system's
/// memory pressure.
/// </summary>
[TestClass]
public sealed class LifecycleTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static class Sel
    {
        internal static readonly nint Delegate = ObjC.Sel("delegate"u8);
        internal static readonly nint OcclusionChanged = ObjC.Sel("windowDidChangeOcclusionState:"u8);
        internal static readonly nint PostNotificationNameObject = ObjC.Sel("postNotificationName:object:"u8);
    }

    private sealed class Events : IWindowEvents
    {
        public readonly List<bool> Occlusions = [];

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

        public void OnOcclusionChanged(bool occluded) => Occlusions.Add(occluded);
    }

    [TestMethod]
    public void AWindowOrderedOutIsOccludedWhenAppKitSaysItsOcclusionChanged()
    {
        bool occluded = false;
        List<bool> reported = [];
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            using (ObjC.AutoreleasePool())
            {
                var events = new Events();
                var window = (MacWindow)platform.CreateWindow(new WindowOptions("Occluded", new Size(160, 90)) { ShowInactive = true }, events);
                try
                {
                    window.SetVisible(false);
                    // AppKit sends this to the delegate on its own, a moment after the window leaves the screen.
                    nint windowDelegate = Msg.Id(window.NativeWindow, Sel.Delegate);
                    Msg.Void(windowDelegate, Sel.OcclusionChanged, 0);
                    Msg.Void(windowDelegate, Sel.OcclusionChanged, 0); // Nothing changed: not reported twice.
                    occluded = window.IsOccluded;
                    reported.AddRange(events.Occlusions);
                }
                finally
                {
                    window.Close();
                    window.Dispose();
                }
            }
        }, TestTimeout);

        Assert.IsTrue(occluded);
        CollectionAssert.AreEqual(new[] { true }, reported);
    }

    [TestMethod]
    public void TheApplicationIsSuspendedFromTheWorkspacesSleepToItsWakeAndWatchesMemoryWhileAsked()
    {
        List<bool> reported = [];
        bool watching = false, watchingAfter = true;
        ApplePlatform platform = new();
        MainThread.Invoke(() =>
        {
            using (ObjC.AutoreleasePool())
            {
                platform.ObserveSuspension(reported.Add);
                try
                {
                    Post(MacSleep.WillSleep);
                    Post(MacSleep.DidWake);
                }
                finally
                {
                    platform.ObserveSuspension(null);
                }

                Post(MacSleep.WillSleep); // No longer observed.

                platform.ObserveMemoryPressure(static _ => { });
                watching = MemoryPressure.IsWatching;
                platform.ObserveMemoryPressure(null);
                watchingAfter = MemoryPressure.IsWatching;
            }
        }, TestTimeout);

        CollectionAssert.AreEqual(new[] { true, false }, reported);
        Assert.IsTrue(watching, "the dispatch source of memory pressure was created");
        Assert.IsFalse(watchingAfter);
    }

    private static void Post(string name)
    {
        nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), MacAppearance.Sel.SharedWorkspace);
        nint center = Msg.Id(workspace, MacAppearance.Sel.NotificationCenter);
        nint nsName = Foundation.NewString(name);
        Msg.Void(center, Sel.PostNotificationNameObject, nsName, 0);
        ObjC.Release(nsName);
    }
}
