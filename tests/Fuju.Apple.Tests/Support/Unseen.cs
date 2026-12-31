using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Support;

/// <summary>
/// Keeps the test process out of the sight of the person at the machine, whatever a test opens, and out of their
/// preferences, whatever a test remembers: AppKit does what it is asked, and none of it shows or stays.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="MainThread.Run"/> installs it before the first test, by replacing AppKit's own methods, so that it holds
/// for every window of the process, AppKit's included, and no test has to ask for it.
/// </para>
/// <para>
/// <b>Windows</b> are real and on the screen, so that their display links, geometry, order, key status and sheets are
/// AppKit's, but fully transparent, without animations, and let the mouse through. The alpha a window is given reads
/// back as given. <b>The Dock</b>: the process has the accessory activation policy from the start (no Dock icon, not in
/// Cmd+Tab); the policy it is given reads back as given and is recorded in <see cref="ActivationPolicies"/>.
/// <b>Status items</b> exist with their button and are not visible. <b>Focus</b>: no window activates the application.
/// </para>
/// <para>
/// <b>User defaults</b>: the standard user defaults, which the settings, the remembered frames and AppKit itself write
/// to, are kept in a file in a temporary directory of the run's own. Taking the values out of the person's
/// <c>~/Library/Preferences</c> again would not do: the preferences daemon writes the file some time after the change,
/// also after the process has deleted it and exited.
/// </para>
/// </remarks>
internal static unsafe partial class Unseen
{
    private const long Accessory = AppKit.ActivationPolicyAccessory;
    private const long AnimationBehaviorNone = 2; // NSWindowAnimationBehaviorNone

    private static readonly nint SelIgnoresMouseEvents = ObjC.Sel("setIgnoresMouseEvents:"u8);
    private static readonly nint SelAnimationBehavior = ObjC.Sel("setAnimationBehavior:"u8);
    private static readonly nint SelSetVisible = ObjC.Sel("setVisible:"u8);

    private static readonly ConcurrentDictionary<nint, double> s_alphas = new();
    private static long s_policy = Accessory;
    private static string? s_defaultsDirectory;
    private static nint s_defaults;

    private static delegate* unmanaged<nint, nint, CGRect, nuint, nuint, byte, nint> s_initWindow;
    private static delegate* unmanaged<nint, nint, double, void> s_setAlpha;
    private static delegate* unmanaged<nint, nint, nint, byte> s_setPolicy;
    private static delegate* unmanaged<nint, nint, double, nint> s_statusItem;

    [LibraryImport(Libraries.ObjC)]
    private static partial void* method_setImplementation(nint method, void* implementation);

    /// <summary>The activation policies the application object was given, in order.</summary>
    public static List<long> ActivationPolicies { get; } = [];

    /// <summary>Replaces the methods; on the main thread, before anything creates the application object or a window.</summary>
    public static void Install()
    {
        ReplaceDefaults();
        AppKit.EnsureLoaded();
        MacApplication.OpensWindowsInactive = true;

        nint window = ObjC.Class("NSWindow"u8);
        s_setAlpha = (delegate* unmanaged<nint, nint, double, void>)Replace(window, "setAlphaValue:"u8, (delegate* unmanaged<nint, nint, double, void>)&SetAlpha);
        Replace(window, "alphaValue"u8, (delegate* unmanaged<nint, nint, double>)&Alpha);
        s_initWindow = (delegate* unmanaged<nint, nint, CGRect, nuint, nuint, byte, nint>)Replace(window, "initWithContentRect:styleMask:backing:defer:"u8,
            (delegate* unmanaged<nint, nint, CGRect, nuint, nuint, byte, nint>)&InitWindow);
        Replace(window, "_disableSheetAnimation"u8, (delegate* unmanaged<nint, nint, byte>)&DisableSheetAnimation);

        nint application = ObjC.Class("NSApplication"u8);
        s_setPolicy = (delegate* unmanaged<nint, nint, nint, byte>)Replace(application, "setActivationPolicy:"u8, (delegate* unmanaged<nint, nint, nint, byte>)&SetPolicy);
        Replace(application, "activationPolicy"u8, (delegate* unmanaged<nint, nint, nint>)&Policy);

        s_statusItem = (delegate* unmanaged<nint, nint, double, nint>)Replace(ObjC.Class("NSStatusBar"u8), "statusItemWithLength:"u8,
            (delegate* unmanaged<nint, nint, double, nint>)&StatusItem);
    }

    /// <summary>Deletes the run's user defaults; after the last test.</summary>
    public static void Uninstall()
    {
        if (s_defaultsDirectory is not null)
            Directory.Delete(s_defaultsDirectory, recursive: true);
    }

    /// <summary>Makes the standard user defaults a domain named by an absolute path, which is the path of its file.</summary>
    private static void ReplaceDefaults()
    {
        s_defaultsDirectory = Directory.CreateTempSubdirectory("fuju-tests-defaults-").FullName;
        nint cls = ObjC.Class("NSUserDefaults"u8);
        nint path = Foundation.NewString(Path.Combine(s_defaultsDirectory, "defaults"));
        s_defaults = Msg.Id(Msg.Id(cls, Foundation.Sel.Alloc), ObjC.Sel("initWithSuiteName:"u8), path);
        ObjC.Release(path);
        if (s_defaults == 0)
            throw new InvalidOperationException("No user defaults in " + s_defaultsDirectory + ".");
        // A class method is an instance method of the class's class.
        Replace(ObjC.object_getClass(cls), "standardUserDefaults"u8, (delegate* unmanaged<nint, nint, nint>)&StandardUserDefaults);
    }

    private static void* Replace(nint cls, ReadOnlySpan<byte> selector, void* implementation)
    {
        nint method = ObjC.class_getInstanceMethod(cls, ObjC.Sel(selector));
        if (method == 0)
            throw new InvalidOperationException("The system has no method " + System.Text.Encoding.UTF8.GetString(selector) + ".");
        return method_setImplementation(method, implementation);
    }

    [UnmanagedCallersOnly]
    private static nint StandardUserDefaults(nint self, nint cmd) => s_defaults;

    [UnmanagedCallersOnly]
    private static nint InitWindow(nint self, nint cmd, CGRect content, nuint style, nuint backing, byte defer)
    {
        nint window = s_initWindow(self, cmd, content, style, backing, defer);
        if (window == 0)
            return 0;
        s_alphas.TryRemove(window, out _); // A window that had this address before.
        s_setAlpha(window, ObjC.Sel("setAlphaValue:"u8), 0);
        Msg.Void(window, SelIgnoresMouseEvents, (byte)1);
        Msg.Void(window, SelAnimationBehavior, AnimationBehaviorNone);
        return window;
    }

    [UnmanagedCallersOnly]
    private static void SetAlpha(nint self, nint cmd, double alpha)
    {
        s_alphas[self] = alpha;
        s_setAlpha(self, cmd, 0);
    }

    [UnmanagedCallersOnly]
    private static double Alpha(nint self, nint cmd) => s_alphas.GetValueOrDefault(self, 1);

    /// <summary>A sheet's animation fades it from opaque to clear, whatever its window's alpha is.</summary>
    [UnmanagedCallersOnly]
    private static byte DisableSheetAnimation(nint self, nint cmd) => 1;

    [UnmanagedCallersOnly]
    private static byte SetPolicy(nint self, nint cmd, nint policy)
    {
        s_policy = policy;
        ActivationPolicies.Add(policy);
        return s_setPolicy(self, cmd, (nint)Accessory);
    }

    [UnmanagedCallersOnly]
    private static nint Policy(nint self, nint cmd) => (nint)s_policy;

    [UnmanagedCallersOnly]
    private static nint StatusItem(nint self, nint cmd, double length)
    {
        nint item = s_statusItem(self, cmd, length);
        Msg.Void(item, SelSetVisible, (byte)0);
        return item;
    }
}
