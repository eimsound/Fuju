using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The computer going to sleep and waking, for <see cref="IPlatform.ObserveSuspension"/>: the application is suspended
/// from <c>NSWorkspaceWillSleepNotification</c> to <c>NSWorkspaceDidWakeNotification</c>.
/// </summary>
/// <remarks>
/// macOS does not suspend a running application of its own accord; App Nap only slows one whose windows are all out of
/// sight, which the windows' occlusion already reports. Sleep is the one moment every process stops: the notification
/// comes before it, on the main thread, and the system waits a short while for the application before it sleeps.
/// </remarks>
internal static unsafe class MacSleep
{
    internal const string WillSleep = "NSWorkspaceWillSleepNotification";
    internal const string DidWake = "NSWorkspaceDidWakeNotification";

    private static nint s_observerClass;
    private static nint s_observer;
    private static Action<bool>? s_changed;

    internal static class Sel
    {
        internal static readonly nint FujuWillSleep = ObjC.Sel("fujuWillSleep:"u8);
        internal static readonly nint FujuDidWake = ObjC.Sel("fujuDidWake:"u8);
    }

    /// <summary>The observer's class, <c>FujuSleepObserver</c>; for the signature tests.</summary>
    internal static nint ObserverClass
    {
        get
        {
            EnsureClass();
            return s_observerClass;
        }
    }

    /// <summary>Starts (or, with <see langword="null"/>, stops) reporting sleep and wake. Main thread only.</summary>
    internal static void Observe(Action<bool>? changed)
    {
        s_changed = changed;
        if (changed is not null && s_observer == 0)
        {
            EnsureClass();
            using (ObjC.AutoreleasePool())
            {
                s_observer = Msg.Id(Msg.Id(s_observerClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
                nint center = WorkspaceCenter();
                Subscribe(center, Sel.FujuWillSleep, WillSleep);
                Subscribe(center, Sel.FujuDidWake, DidWake);
            }
        }
        else if (changed is null && s_observer != 0)
        {
            using (ObjC.AutoreleasePool())
                Msg.Void(WorkspaceCenter(), MacAppearance.Sel.RemoveObserver, s_observer);
            ObjC.Release(s_observer);
            s_observer = 0;
        }
    }

    private static nint WorkspaceCenter() =>
        Msg.Id(Msg.Id(ObjC.Class("NSWorkspace"u8), MacAppearance.Sel.SharedWorkspace), MacAppearance.Sel.NotificationCenter);

    private static void Subscribe(nint center, nint selector, string name)
    {
        nint nsName = Foundation.NewString(name);
        Msg.Void(center, MacAppearance.Sel.AddObserverSelectorNameObject, s_observer, selector, nsName, 0);
        ObjC.Release(nsName);
    }

    private static void EnsureClass()
    {
        if (s_observerClass != 0)
            return;
        AppKit.EnsureLoaded();
        ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuSleepObserver"u8);
        builder.AddMethod(Sel.FujuWillSleep, (delegate* unmanaged<nint, nint, nint, void>)&OnWillSleep, "v@:@"u8);
        builder.AddMethod(Sel.FujuDidWake, (delegate* unmanaged<nint, nint, nint, void>)&OnDidWake, "v@:@"u8);
        s_observerClass = builder.Register();
    }

    [UnmanagedCallersOnly]
    private static void OnWillSleep(nint self, nint cmd, nint notification) => Report(true);

    [UnmanagedCallersOnly]
    private static void OnDidWake(nint self, nint cmd, nint notification) => Report(false);

    private static void Report(bool suspended)
    {
        try
        {
            s_changed?.Invoke(suspended);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
