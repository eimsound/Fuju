using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The user's appearance settings on macOS and their changes, for <see cref="IPlatform.Appearance"/> and
/// <see cref="IPlatform.ObserveAppearance"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reading.</b> Dark: the name of <c>NSApp.effectiveAppearance</c> contains "Dark" (Dark Aqua and its
/// high-contrast and vibrant variants). High contrast: <c>NSWorkspace.accessibilityDisplayShouldIncreaseContrast</c>
/// ("Increase contrast"). Reduced motion: <c>accessibilityDisplayShouldReduceMotion</c>. Accent:
/// <c>NSColor.controlAccentColor</c> converted to sRGB. Scroll bars: <c>NSScroller.preferredScrollerStyle</c>, the
/// legacy style (bars always shown, beside the content) as <see cref="ScrollBarMode.AlwaysBeside"/>. macOS reports no high-contrast palette.
/// </para>
/// <para>
/// <b>Changes.</b> One observer object listens to the distributed <c>AppleInterfaceThemeChangedNotification</c>
/// (light and dark, including the automatic switch), the workspace's
/// <c>NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification</c> (contrast and motion) and the local
/// <c>NSSystemColorsDidChangeNotification</c> (accent) and <c>NSPreferredScrollerStyleDidChangeNotification</c> (the scroll-bar
/// setting, or a mouse connected or removed while it is "Automatically"). AppKit may update the application's effective appearance
/// just after the distributed notification arrives, so each notification also reads again a moment later; the
/// core ignores reports that change nothing.
/// </para>
/// <para>
/// <b>Text size is not reported</b> (<see cref="SystemAppearance.TextScale"/> stays 0): macOS gives third-party AppKit
/// applications no text size to follow. The Human Interface Guidelines (Typography) say "macOS doesn't support Dynamic
/// Type" and list the built-in text styles at fixed sizes (Body 13 pt); <c>NSFont.preferredFont(forTextStyle:options:)</c>
/// documents no user size and AppKit posts no notification for one. System Settings, Accessibility, Display, Text size
/// applies to the Apple applications it lists ("if they are set to Use Preferred Reading Size", Mac User Guide for
/// macOS 26), with no API to read it; Apple engineers confirmed on the developer forums that there is none (threads
/// 746501, 2024, and 818858, 2026: "Dynamic Type is a system-level feature for iOS, iPadOS, tvOS, visionOS, and
/// watchOS"). The release notes of macOS 26 and 27 add none. Should Apple add one, it belongs here.
/// </para>
/// </remarks>
internal static unsafe class MacAppearance
{
    private static nint s_observerClass;
    private static nint s_observer;
    private static Action? s_changed;

    /// <summary>
    /// Also called on every change the observer sees, for parts that follow a display option the core's appearance does
    /// not carry (reduce transparency, for materials behind popups); set by those parts when they are first used.
    /// </summary>
    internal static Action? OptionsChanged;

    internal static class Sel
    {
        internal static readonly nint EffectiveAppearance = ObjC.Sel("effectiveAppearance"u8);
        internal static readonly nint Name = ObjC.Sel("name"u8);
        internal static readonly nint SharedWorkspace = ObjC.Sel("sharedWorkspace"u8);
        internal static readonly nint NotificationCenter = ObjC.Sel("notificationCenter"u8);
        internal static readonly nint ShouldIncreaseContrast = ObjC.Sel("accessibilityDisplayShouldIncreaseContrast"u8);
        internal static readonly nint ShouldReduceMotion = ObjC.Sel("accessibilityDisplayShouldReduceMotion"u8);
        internal static readonly nint ShouldReduceTransparency = ObjC.Sel("accessibilityDisplayShouldReduceTransparency"u8);
        internal static readonly nint ControlAccentColor = ObjC.Sel("controlAccentColor"u8);
        internal static readonly nint ColorUsingColorSpace = ObjC.Sel("colorUsingColorSpace:"u8);
        internal static readonly nint SrgbColorSpace = ObjC.Sel("sRGBColorSpace"u8);
        internal static readonly nint RedComponent = ObjC.Sel("redComponent"u8);
        internal static readonly nint GreenComponent = ObjC.Sel("greenComponent"u8);
        internal static readonly nint BlueComponent = ObjC.Sel("blueComponent"u8);
        internal static readonly nint DefaultCenter = ObjC.Sel("defaultCenter"u8);
        internal static readonly nint AddObserverSelectorNameObject = ObjC.Sel("addObserver:selector:name:object:"u8);
        internal static readonly nint RemoveObserver = ObjC.Sel("removeObserver:"u8);
        internal static readonly nint FujuAppearanceChanged = ObjC.Sel("fujuAppearanceChanged:"u8);
        internal static readonly nint FujuAppearanceSettled = ObjC.Sel("fujuAppearanceSettled:"u8);
        internal static readonly nint PreferredScrollerStyle = ObjC.Sel("preferredScrollerStyle"u8);
    }

    /// <summary>The notification names the observer listens to, as the frameworks define them.</summary>
    internal const string ThemeChanged = "AppleInterfaceThemeChangedNotification";
    internal const string DisplayOptionsChanged = "NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification";
    internal const string SystemColorsChanged = "NSSystemColorsDidChangeNotification";
    internal const string ScrollerStyleChanged = "NSPreferredScrollerStyleDidChangeNotification";

    /// <summary>The observer's class, <c>FujuAppearanceObserver</c>; for the signature tests.</summary>
    internal static nint ObserverClass
    {
        get
        {
            EnsureClass();
            return s_observerClass;
        }
    }

    /// <summary>Reads the current settings. Main thread only.</summary>
    internal static SystemAppearance Read()
    {
        using (ObjC.AutoreleasePool())
        {
            nint app = MacApplication.Instance.NativeApplication;
            nint appearance = Msg.Id(app, Sel.EffectiveAppearance);
            string? name = appearance == 0 ? null : Foundation.ToManaged(Msg.Id(appearance, Sel.Name));
            bool dark = name is not null && name.Contains("Dark", StringComparison.Ordinal);

            nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), Sel.SharedWorkspace);
            bool contrast = Msg.Bool(workspace, Sel.ShouldIncreaseContrast) != 0;
            bool reduceMotion = Msg.Bool(workspace, Sel.ShouldReduceMotion) != 0;

            Color? accent = null;
            nint color = Msg.Id(ObjC.Class("NSColor"u8), Sel.ControlAccentColor);
            nint srgb = Msg.Id(ObjC.Class("NSColorSpace"u8), Sel.SrgbColorSpace);
            nint converted = color == 0 ? 0 : Msg.Id(color, Sel.ColorUsingColorSpace, srgb);
            if (converted != 0)
            {
                accent = new Color(
                    (float)Msg.Double(converted, Sel.RedComponent),
                    (float)Msg.Double(converted, Sel.GreenComponent),
                    (float)Msg.Double(converted, Sel.BlueComponent),
                    1);
            }

            return new SystemAppearance(dark, contrast, reduceMotion, accent)
            {
                // Read once something that shows a scroll bar has asked (WatchScrollBars); until then nothing uses it.
                ScrollBars = s_scrollBarsBeside?.Invoke() == true ? ScrollBarMode.AlwaysBeside : ScrollBarMode.AutoHide,
                ReducesTransparency = Msg.Bool(workspace, Sel.ShouldReduceTransparency) != 0,
            };
        }
    }

    // The scroll-bar setting's read and its notification, reached only through WatchScrollBars (IPlatformScrollBarWatch),
    // so that an application without scrolling carries neither.
    private static Func<bool>? s_scrollBarsBeside; // A bool, not the enum: FUJU0205.
    private static Action? s_subscribeScrollBars;

    /// <summary>Starts reading and observing the scroll-bar setting; the first scroll bar asks for it. Main thread only.</summary>
    internal static void WatchScrollBars()
    {
        if (s_scrollBarsBeside is not null)
            return;
        // NSScrollerStyleLegacy (0): bars always shown, beside the content; NSScrollerStyleOverlay (1): overlay
        // bars that hide. AppKit resolves "Show scroll bars" (and, for "Automatically", the pointing devices) into it.
        s_scrollBarsBeside = static () => Msg.Id(ObjC.Class("NSScroller"u8), Sel.PreferredScrollerStyle) == 0; // An NSInteger, returned as a pointer is.
        s_subscribeScrollBars = static () =>
        {
            using (ObjC.AutoreleasePool())
                Subscribe(Msg.Id(ObjC.Class("NSNotificationCenter"u8), Sel.DefaultCenter), ScrollerStyleChanged);
        };
        if (s_observer != 0)
            s_subscribeScrollBars();
        if (s_scrollBarsBeside())
            s_changed?.Invoke(); // The windows read AutoHide before; they read the setting again.
    }

    /// <summary>Starts (or, with <see langword="null"/>, stops) reporting changes. Main thread only.</summary>
    internal static void Observe(Action? changed)
    {
        s_changed = changed;
        if (changed is not null && s_observer == 0)
            Start();
        else if (changed is null && s_observer != 0)
            Stop();
    }

    private static void Start()
    {
        EnsureClass();
        using (ObjC.AutoreleasePool())
        {
            s_observer = Msg.Id(Msg.Id(s_observerClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
            Subscribe(Msg.Id(ObjC.Class("NSDistributedNotificationCenter"u8), Sel.DefaultCenter), ThemeChanged);
            nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), Sel.SharedWorkspace);
            Subscribe(Msg.Id(workspace, Sel.NotificationCenter), DisplayOptionsChanged);
            nint center = Msg.Id(ObjC.Class("NSNotificationCenter"u8), Sel.DefaultCenter);
            Subscribe(center, SystemColorsChanged);
            Subscribe(center, "kCFLocaleCurrentLocaleDidChangeNotification");
        }
        s_subscribeScrollBars?.Invoke();
    }

    private static void Stop()
    {
        using (ObjC.AutoreleasePool())
        {
            Msg.Void(Msg.Id(ObjC.Class("NSDistributedNotificationCenter"u8), Sel.DefaultCenter), Sel.RemoveObserver, s_observer);
            nint workspace = Msg.Id(ObjC.Class("NSWorkspace"u8), Sel.SharedWorkspace);
            Msg.Void(Msg.Id(workspace, Sel.NotificationCenter), Sel.RemoveObserver, s_observer);
            Msg.Void(Msg.Id(ObjC.Class("NSNotificationCenter"u8), Sel.DefaultCenter), Sel.RemoveObserver, s_observer);
        }

        ObjC.Release(s_observer);
        s_observer = 0;
    }

    private static void Subscribe(nint center, string name)
    {
        nint nsName = Foundation.NewString(name);
        Msg.Void(center, Sel.AddObserverSelectorNameObject, s_observer, Sel.FujuAppearanceChanged, nsName, 0);
        ObjC.Release(nsName);
    }

    private static void EnsureClass()
    {
        if (s_observerClass != 0)
            return;
        AppKit.EnsureLoaded();
        ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuAppearanceObserver"u8);
        builder.AddMethod(Sel.FujuAppearanceChanged, (delegate* unmanaged<nint, nint, nint, void>)&Changed, "v@:@"u8);
        builder.AddMethod(Sel.FujuAppearanceSettled, (delegate* unmanaged<nint, nint, nint, void>)&Settled, "v@:@"u8);
        s_observerClass = builder.Register();
    }

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Changed(nint self, nint cmd, nint notification)
    {
        try
        {
            s_changed?.Invoke();
            OptionsChanged?.Invoke();

            // Read again once AppKit has caught up with the change.
            Msg.Void(self, AppKit.Sel.PerformSelectorWithObjectAfterDelay, Sel.FujuAppearanceSettled, 0, 0.25);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void Settled(nint self, nint cmd, nint argument)
    {
        try
        {
            s_changed?.Invoke();
            OptionsChanged?.Invoke();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
