using System.Runtime.InteropServices;
using System.Text;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Metal;

namespace Fuju.Apple.Tests.Interop;

/// <summary>
/// Checks the Objective-C methods this assembly sends and implements, as listed here and in the other
/// <c>*SignatureTests</c> classes, against the type encoding the runtime reports, which the compiler derived
/// from the SDK headers.
/// </summary>
/// <remarks>
/// Each expected encoding is the C signature of the <see cref="Msg"/> or <see cref="MetalMsg"/> entry
/// point the code uses for that selector, written as an encoding. Frame offsets, type qualifiers
/// (<c>const</c>, <c>oneway</c>) and structure tag names are not compared; structure members are. A selector
/// the code starts to send is checked only once a line for it is added here.
/// </remarks>
[TestClass]
public sealed unsafe partial class SignatureTests
{
    private const string Rect = "{CGRect={CGPoint=dd}{CGSize=dd}}";
    private const string PointType = "{CGPoint=dd}";
    private const string SizeType = "{CGSize=dd}";
    private const string MtlSize = "{MTLSize=QQQ}";
    private const string MtlOrigin = "{MTLOrigin=QQQ}";
    private const string Range = "{_NSRange=QQ}";

    [StructLayout(LayoutKind.Sequential)]
    private struct MethodDescription
    {
        public nint Name;
        public byte* Types;
    }

    [LibraryImport(Libraries.ObjC)]
    private static partial byte class_conformsToProtocol(nint cls, nint protocol);

    [LibraryImport(Libraries.ObjC)]
    private static partial MethodDescription protocol_getMethodDescription(nint protocol, nint selector, byte isRequired, byte isInstance);

    /// <summary>Removes frame offsets, qualifiers and structure tags.</summary>
    internal static string Normalize(string encoding)
    {
        StringBuilder result = new(encoding.Length);
        for (int i = 0; i < encoding.Length; i++)
        {
            char c = encoding[i];
            if (char.IsAsciiDigit(c) || c is 'r' or 'n' or 'N' or 'o' or 'O' or 'R' or 'V')
                continue;
            if (c == '{')
            {
                // Drop the tag: "{Name=" becomes "{".
                int equals = encoding.IndexOf('=', i);
                int close = encoding.IndexOf('}', i);
                result.Append('{');
                if (equals > 0 && (close < 0 || equals < close))
                    i = equals;
                continue;
            }
            result.Append(c);
        }
        return result.ToString();
    }

    private static string? InstanceEncoding(nint cls, ReadOnlySpan<byte> selector)
    {
        nint method = ObjC.class_getInstanceMethod(cls, ObjC.Sel(selector));
        return method == 0 ? null : Utf8.ToString(ObjC.method_getTypeEncoding(method));
    }

    private static string? ClassEncoding(nint cls, ReadOnlySpan<byte> selector)
    {
        nint method = ObjC.class_getClassMethod(cls, ObjC.Sel(selector));
        return method == 0 ? null : Utf8.ToString(ObjC.method_getTypeEncoding(method));
    }

    private static void Check(List<string> failures, string owner, nint cls, string selector, string expected, bool classMethod = false)
    {
        byte[] name = Encoding.ASCII.GetBytes(selector + "\0");
        string? actual = classMethod ? ClassEncoding(cls, name) : InstanceEncoding(cls, name);
        if (actual is null)
            failures.Add(owner + (classMethod ? " +" : " -") + selector + ": not found");
        else if (Normalize(actual) != Normalize(expected))
            failures.Add(owner + (classMethod ? " +" : " -") + selector + ": runtime " + actual + ", code assumes " + expected);
    }

    private static void Report(List<string> failures)
    {
        if (failures.Count > 0)
            Assert.Fail(failures.Count + " signatures differ:\n" + string.Join("\n", failures));
    }

    [TestMethod]
    public void FoundationAndAppKitSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint app = ObjC.Class("NSApplication"u8);
        nint window = ObjC.Class("NSWindow"u8);
        nint view = ObjC.Class("NSView"u8);
        nint ev = ObjC.Class("NSEvent"u8);
        nint obj = ObjC.Class("NSObject"u8);

        Check(f, "NSObject", obj, "alloc", "@@:", classMethod: true);
        Check(f, "NSObject", obj, "init", "@@:");
        Check(f, "NSObject", obj, "release", "v@:");
        Check(f, "NSObject", obj, "autorelease", "@@:");
        Check(f, "NSObject", obj, "performSelector:withObject:afterDelay:", "v@::@d");
        Check(f, "NSString", ObjC.Class("NSString"u8), "initWithCharacters:length:", "@@:^SQ");
        Check(f, "NSString", ObjC.Class("NSString"u8), "UTF8String", "*@:");
        Check(f, "NSString", ObjC.Class("NSString"u8), "stringByAppendingString:", "@@:@");
        Check(f, "NSError", ObjC.Class("NSError"u8), "localizedDescription", "@@:");
        Check(f, "NSRunLoop", ObjC.Class("NSRunLoop"u8), "mainRunLoop", "@@:", classMethod: true);
        Check(f, "NSProcessInfo", ObjC.Class("NSProcessInfo"u8), "processInfo", "@@:", classMethod: true);
        Check(f, "NSProcessInfo", ObjC.Class("NSProcessInfo"u8), "processName", "@@:");

        Check(f, "NSApplication", app, "sharedApplication", "@@:", classMethod: true);
        Check(f, "NSApplication", app, "setActivationPolicy:", "B@:q");
        Check(f, "NSApplication", app, "setDelegate:", "v@:@");
        Check(f, "NSApplication", app, "setMainMenu:", "v@:@");
        Check(f, "NSApplication", app, "run", "v@:");
        Check(f, "NSApplication", app, "stop:", "v@:@");
        Check(f, "NSApplication", app, "terminate:", "v@:@");
        Check(f, "NSApplication", app, "postEvent:atStart:", "v@:@B");
        Check(f, "NSEvent", ev, "otherEventWithType:location:modifierFlags:timestamp:windowNumber:context:subtype:data1:data2:", "@@:Q" + PointType + "Qdq@sqq", classMethod: true);
        Check(f, "NSEvent", ev, "locationInWindow", PointType + "@:");
        Check(f, "NSEvent", ev, "buttonNumber", "q@:");

        Check(f, "NSMenu", ObjC.Class("NSMenu"u8), "addItem:", "v@:@");
        Check(f, "NSMenuItem", ObjC.Class("NSMenuItem"u8), "setSubmenu:", "v@:@");
        Check(f, "NSMenuItem", ObjC.Class("NSMenuItem"u8), "initWithTitle:action:keyEquivalent:", "@@:@:@");

        Check(f, "NSWindow", window, "initWithContentRect:styleMask:backing:defer:", "@@:" + Rect + "QQB");
        Check(f, "NSWindow", window, "setReleasedWhenClosed:", "v@:B");
        Check(f, "NSWindow", window, "setTitle:", "v@:@");
        Check(f, "NSWindow", window, "center", "v@:");
        Check(f, "NSWindow", window, "setDelegate:", "v@:@");
        Check(f, "NSWindow", window, "occlusionState", "Q@:");
        Check(f, "NSWindow", window, "setContentView:", "v@:@");
        Check(f, "NSWindow", window, "makeKeyAndOrderFront:", "v@:@");
        Check(f, "NSWindow", window, "orderFrontRegardless", "v@:");
        Check(f, "NSWindow", window, "orderFront:", "v@:@");
        Check(f, "NSWindow", window, "orderOut:", "v@:@");
        Check(f, "NSWindow", window, "close", "v@:");
        Check(f, "NSWindow", window, "performClose:", "v@:@");
        Check(f, "NSWindow", window, "backingScaleFactor", "d@:");
        Check(f, "NSWindow", window, "setContentSize:", "v@:" + SizeType);
        Check(f, "NSWindow", window, "isVisible", "B@:");
        Check(f, "NSWindow", window, "sendEvent:", "v@:@");
        Check(f, "NSWindow", window, "windowNumber", "q@:");
        Check(f, "NSWindow", window, "setOpaque:", "v@:B");
        Check(f, "NSWindow", window, "setBackgroundColor:", "v@:@");
        Check(f, "NSWindow", window, "setHasShadow:", "v@:B");
        Check(f, "NSWindow", window, "setHidesOnDeactivate:", "v@:B");
        Check(f, "NSWindow", window, "addChildWindow:ordered:", "v@:@q");
        Check(f, "NSWindow", window, "removeChildWindow:", "v@:@");
        Check(f, "NSWindow", window, "setFrame:display:", "v@:" + Rect + "B");
        Check(f, "NSWindow", window, "setAlphaValue:", "v@:d");
        Check(f, "NSWindow", window, "frame", Rect + "@:");
        Check(f, "NSWindow", window, "alphaValue", "d@:");
        Check(f, "NSWindow", window, "parentWindow", "@@:");
        Check(f, "NSPanel", ObjC.Class("NSPanel"u8), "initWithContentRect:styleMask:backing:defer:", "@@:" + Rect + "QQB");
        Check(f, "NSScreen", ObjC.Class("NSScreen"u8), "screens", "@@:", classMethod: true);
        Check(f, "NSScreen", ObjC.Class("NSScreen"u8), "frame", Rect + "@:");
        Check(f, "NSScreen", ObjC.Class("NSScreen"u8), "visibleFrame", Rect + "@:");
        Check(f, "NSArray", ObjC.Class("NSArray"u8), "count", "Q@:");
        Check(f, "NSArray", ObjC.Class("NSArray"u8), "objectAtIndex:", "@@:Q");
        Check(f, "NSColor", ObjC.Class("NSColor"u8), "clearColor", "@@:", classMethod: true);
        Check(f, "NSColor", ObjC.Class("NSColor"u8), "windowBackgroundColor", "@@:", classMethod: true);
        Check(f, "NSWindow", window, "setContentMinSize:", "v@:" + SizeType);
        Check(f, "NSWindow", window, "setContentMaxSize:", "v@:" + SizeType);
        Check(f, "NSWindow", window, "setLevel:", "v@:q");
        Check(f, "NSWindow", window, "zoom:", "v@:@");
        Check(f, "NSWindow", window, "isZoomed", "B@:");
        Check(f, "NSWindow", window, "miniaturize:", "v@:@");
        Check(f, "NSWindow", window, "deminiaturize:", "v@:@");
        Check(f, "NSWindow", window, "isMiniaturized", "B@:");
        Check(f, "NSWindow", window, "toggleFullScreen:", "v@:@");
        Check(f, "NSWindow", window, "styleMask", "Q@:");
        Check(f, "NSWindow", window, "setFrameAutosaveName:", "B@:@");
        Check(f, "NSWindow", window, "setFrameTopLeftPoint:", "v@:" + PointType);
        Check(f, "NSWindow", window, "frameRectForContentRect:", Rect + "@:" + Rect);
        Check(f, "NSWindow", window, "contentRectForFrameRect:", Rect + "@:" + Rect);
        Check(f, "NSWindow", window, "setTitlebarAppearsTransparent:", "v@:B");
        Check(f, "NSWindow", window, "setTitleVisibility:", "v@:q");
        Check(f, "NSWindow", window, "standardWindowButton:", "@@:Q");
        Check(f, "NSWindow", window, "performWindowDragWithEvent:", "v@:@");
        Check(f, "NSWindow", window, "windowTitlebarLayoutDirection", "q@:");
        Check(f, "NSWindow", window, "isOpaque", "B@:");
        Check(f, "NSWindow", window, "level", "q@:");
        Check(f, "NSWindow", window, "contentView", "@@:");
        Check(f, "NSView", ObjC.Class("NSView"u8), "frame", Rect + "@:");
        Check(f, "NSView", ObjC.Class("NSView"u8), "setAutoresizingMask:", "v@:Q");
        Check(f, "NSView", ObjC.Class("NSView"u8), "addSubview:", "v@:@");
        Check(f, "NSView", ObjC.Class("NSView"u8), "removeFromSuperview", "v@:");
        Check(f, "NSView", ObjC.Class("NSView"u8), "superview", "@@:");
        Check(f, "NSView", ObjC.Class("NSView"u8), "setFrame:", "v@:" + Rect);
        Check(f, "NSView", ObjC.Class("NSView"u8), "setFrameOrigin:", "v@:" + PointType);
        Check(f, "NSView", ObjC.Class("NSView"u8), "convertRect:fromView:", Rect + "@:" + Rect + "@");
        Check(f, "NSView", ObjC.Class("NSView"u8), "isFlipped", "B@:");
        Check(f, "NSVisualEffectView", ObjC.Class("NSVisualEffectView"u8), "setMaterial:", "v@:q");
        Check(f, "NSVisualEffectView", ObjC.Class("NSVisualEffectView"u8), "setBlendingMode:", "v@:q");
        Check(f, "NSVisualEffectView", ObjC.Class("NSVisualEffectView"u8), "setState:", "v@:q");
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "standardUserDefaults", "@@:", classMethod: true);
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "setInteger:forKey:", "v@:q@");
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "integerForKey:", "q@:@");
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "stringForKey:", "@@:@");
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "removeObjectForKey:", "v@:@");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "activate", "v@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "activationPolicy", "q@:");

        Check(f, "NSView", view, "initWithFrame:", "@@:" + Rect);
        Check(f, "NSView", view, "setLayer:", "v@:@");
        Check(f, "NSView", view, "layer", "@@:");
        Check(f, "NSView", view, "setWantsLayer:", "v@:B");
        Check(f, "NSView", view, "bounds", Rect + "@:");
        Check(f, "NSView", view, "inLiveResize", "B@:");
        Check(f, "NSView", view, "convertPoint:fromView:", PointType + "@:" + PointType + "@");
        Check(f, "NSView", view, "convertRectToBacking:", Rect + "@:" + Rect);
        Check(f, "NSView", view, "addTrackingArea:", "v@:@");
        Check(f, "NSView", view, "displayLinkWithTarget:selector:", "@@:@:");
        Check(f, "NSTrackingArea", ObjC.Class("NSTrackingArea"u8), "initWithRect:options:owner:userInfo:", "@@:" + Rect + "Q@@");

        Check(f, "NSArray", ObjC.Class("NSArray"u8), "arrayWithObjects:count:", "@@:^@Q", classMethod: true);
        Check(f, "NSAttributedString", ObjC.Class("NSAttributedString"u8), "attribute:atIndex:effectiveRange:", "@@:@Q^" + Range);
        Check(f, "NSNumber", ObjC.Class("NSNumber"u8), "integerValue", "q@:");
        Check(f, "NSURL", ObjC.Class("NSURL"u8), "isFileURL", "B@:");
        Check(f, "NSBundle", ObjC.Class("NSBundle"u8), "objectForInfoDictionaryKey:", "@@:@");
        Check(f, "NSUserDefaults", ObjC.Class("NSUserDefaults"u8), "setObject:forKey:", "v@:@@");
        Check(f, "NSEvent", ev, "window", "@@:");
        Check(f, "NSResponder", ObjC.Class("NSResponder"u8), "interpretKeyEvents:", "v@:@");
        Check(f, "NSMenu", ObjC.Class("NSMenu"u8), "setUserInterfaceLayoutDirection:", "v@:q");
        Check(f, "NSColor", ObjC.Class("NSColor"u8), "colorWithSRGBRed:green:blue:alpha:", "@@:dddd", classMethod: true);
        Check(f, "NSAppearance", ObjC.Class("NSAppearance"u8), "appearanceNamed:", "@@:@", classMethod: true);
        Check(f, "NSWindow", window, "setAppearance:", "v@:@");
        Check(f, "NSView", ObjC.Class("NSView"u8), "setAppearance:", "v@:@");
        Check(f, "NSView", ObjC.Class("NSView"u8), "setHidden:", "v@:B");
        Check(f, "NSView", ObjC.Class("NSView"u8), "setAccessibilityElement:", "v@:B");
        nint caLayer = ObjC.Class("CALayer"u8);
        Check(f, "CALayer", caLayer, "setMasksToBounds:", "v@:B");
        Check(f, "CALayer", caLayer, "setMaskedCorners:", "v@:Q");
        nint transaction = ObjC.Class("CATransaction"u8);
        Check(f, "CATransaction", transaction, "begin", "v@:", classMethod: true);
        Check(f, "CATransaction", transaction, "commit", "v@:", classMethod: true);
        Check(f, "CATransaction", transaction, "setDisableActions:", "v@:B", classMethod: true);

        nint displayLink = ObjC.Class("CADisplayLink"u8);
        Check(f, "CADisplayLink", displayLink, "addToRunLoop:forMode:", "v@:@@");
        Check(f, "CADisplayLink", displayLink, "setPaused:", "v@:B");
        Check(f, "CADisplayLink", displayLink, "invalidate", "v@:");
        Check(f, "CADisplayLink", displayLink, "targetTimestamp", "d@:");

        nint metalLayer = ObjC.Class("CAMetalLayer"u8);
        Check(f, "CAMetalLayer", metalLayer, "layer", "@@:", classMethod: true);
        Check(f, "CAMetalLayer", metalLayer, "setContentsScale:", "v@:d");
        Check(f, "CAMetalLayer", metalLayer, "setDevice:", "v@:@");
        Check(f, "CAMetalLayer", metalLayer, "setPixelFormat:", "v@:Q");
        Check(f, "CAMetalLayer", metalLayer, "setFramebufferOnly:", "v@:B");
        Check(f, "CAMetalLayer", metalLayer, "setDrawableSize:", "v@:" + SizeType);
        Check(f, "CAMetalLayer", metalLayer, "setOpaque:", "v@:B");
        Check(f, "CAMetalLayer", metalLayer, "setPresentsWithTransaction:", "v@:B");
        Check(f, "CAMetalLayer", metalLayer, "nextDrawable", "@@:");

        Report(f);
    }

    [TestMethod]
    public void InputSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint ev = ObjC.Class("NSEvent"u8);
        nint str = ObjC.Class("NSString"u8);
        nint window = ObjC.Class("NSWindow"u8);
        nint view = ObjC.Class("NSView"u8);
        nint cursor = ObjC.Class("NSCursor"u8);
        nint pasteboard = ObjC.Class("NSPasteboard"u8);

        Check(f, "NSEvent", ev, "keyCode", "S@:");
        Check(f, "NSEvent", ev, "modifierFlags", "Q@:");
        Check(f, "NSEvent", ev, "characters", "@@:");
        Check(f, "NSEvent", ev, "charactersIgnoringModifiers", "@@:");
        Check(f, "NSEvent", ev, "isARepeat", "B@:");
        Check(f, "NSEvent", ev, "clickCount", "q@:");
        Check(f, "NSEvent", ev, "scrollingDeltaX", "d@:");
        Check(f, "NSEvent", ev, "timestamp", "d@:");
        Check(f, "NSEvent", ev, "scrollingDeltaY", "d@:");
        Check(f, "NSEvent", ev, "hasPreciseScrollingDeltas", "B@:");
        Check(f, "NSEvent", ev, "phase", "Q@:");
        Check(f, "NSEvent", ev, "momentumPhase", "Q@:");

        Check(f, "NSString", str, "length", "Q@:");
        Check(f, "NSString", str, "characterAtIndex:", "S@:Q");
        Check(f, "NSString", str, "getCharacters:range:", "v@:^S" + Range);
        Check(f, "NSObject", ObjC.Class("NSObject"u8), "isKindOfClass:", "B@:#");
        Check(f, "NSAttributedString", ObjC.Class("NSAttributedString"u8), "string", "@@:");
        nint allocated = Msg.Id(ObjC.Class("NSAttributedString"u8), ObjC.Sel("alloc"u8)); // A class cluster: the concrete class has it.
        Check(f, "NSAttributedString", ObjC.object_getClass(allocated), "initWithString:", "@@:@");
        Check(f, "NSArray", ObjC.Class("NSArray"u8), "array", "@@:", classMethod: true);

        Check(f, "NSView", view, "inputContext", "@@:");
        Check(f, "NSView", view, "convertRect:toView:", Rect + "@:" + Rect + "@");
        nint context = ObjC.Class("NSTextInputContext"u8);
        Check(f, "NSTextInputContext", context, "handleEvent:", "B@:@");
        Check(f, "NSTextInputContext", context, "discardMarkedText", "v@:");
        Check(f, "NSTextInputContext", context, "invalidateCharacterCoordinates", "v@:");

        Check(f, "NSWindow", window, "makeFirstResponder:", "B@:@");
        Check(f, "NSWindow", window, "isKeyWindow", "B@:");
        Check(f, "NSWindow", window, "convertRectToScreen:", Rect + "@:" + Rect);
        Check(f, "NSWindow", window, "convertRectFromScreen:", Rect + "@:" + Rect);
        Check(f, "NSWindow", window, "mouseLocationOutsideOfEventStream", PointType + "@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "isActive", "B@:");

        Check(f, "NSCursor", cursor, "set", "v@:");
        Check(f, "NSCursor", cursor, "hide", "v@:", classMethod: true);
        Check(f, "NSCursor", cursor, "unhide", "v@:", classMethod: true);
        Check(f, "NSCursor", cursor, "currentCursor", "@@:", classMethod: true);
        foreach (string getter in new[]
        {
            "arrowCursor", "pointingHandCursor", "IBeamCursor", "IBeamCursorForVerticalLayout", "crosshairCursor", "openHandCursor",
            "closedHandCursor", "operationNotAllowedCursor", "dragCopyCursor", "dragLinkCursor", "contextualMenuCursor",
            "columnResizeCursor", "rowResizeCursor", "zoomInCursor", "zoomOutCursor",
        })
        {
            Check(f, "NSCursor", cursor, getter, "@@:", classMethod: true);
        }

        Check(f, "NSCursor", cursor, "frameResizeCursorFromPosition:inDirections:", "@@:QQ", classMethod: true);

        Check(f, "NSPasteboard", pasteboard, "generalPasteboard", "@@:", classMethod: true);
        Check(f, "NSPasteboard", pasteboard, "clearContents", "q@:");
        Check(f, "NSPasteboard", pasteboard, "setString:forType:", "B@:@@");
        Check(f, "NSPasteboard", pasteboard, "stringForType:", "@@:@");

        // Used only by the tests, to make events and private pasteboards.
        Check(f, "NSEvent", ev, "keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:",
            "@@:Q" + PointType + "Qdq@@@BS", classMethod: true);
        Check(f, "NSEvent", ev, "eventWithCGEvent:", "@@:^{__CGEvent=}", classMethod: true);
        Check(f, "NSPasteboard", pasteboard, "pasteboardWithUniqueName", "@@:", classMethod: true);
        Check(f, "NSPasteboard", pasteboard, "releaseGlobally", "v@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "activate", "v@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "deactivate", "v@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "sendEvent:", "v@:@");
        Check(f, "NSWindow", window, "delegate", "@@:");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "activateIgnoringOtherApps:", "v@:B");
        Check(f, "NSTextInputContext", context, "activate", "v@:");
        Check(f, "NSTextInputContext", context, "deactivate", "v@:");

        Report(f);
    }

    [TestMethod]
    public void TheViewImplementsEveryRequiredTextInputClientMethod()
    {
        List<string> f = [];
        nint view = MacClasses.View;
        nint protocol;
        fixed (byte* name = "NSTextInputClient"u8)
            protocol = ObjC.objc_getProtocol(name);
        Assert.AreNotEqual(0, protocol);
        Assert.AreEqual(1, class_conformsToProtocol(view, protocol), "FujuView adopts NSTextInputClient, so AppKit gives it an input context.");
        foreach (string selector in MacClasses.TextInputClientSelectors)
            CheckProtocol(f, view, "NSTextInputClient"u8, selector, required: true);
        Report(f);
    }

    [TestMethod]
    public void AppearanceSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "effectiveAppearance", "@@:");
        Check(f, "NSAppearance", ObjC.Class("NSAppearance"u8), "name", "@@:");
        nint workspace = ObjC.Class("NSWorkspace"u8);
        Check(f, "NSWorkspace", workspace, "sharedWorkspace", "@@:", classMethod: true);
        Check(f, "NSWorkspace", workspace, "notificationCenter", "@@:");
        Check(f, "NSWorkspace", workspace, "accessibilityDisplayShouldIncreaseContrast", "B@:");
        Check(f, "NSWorkspace", workspace, "accessibilityDisplayShouldReduceMotion", "B@:");
        Check(f, "NSWorkspace", workspace, "accessibilityDisplayShouldReduceTransparency", "B@:");
        nint glass = ObjC.TryClass("NSGlassEffectView"u8);
        if (glass != 0)
        {
            Check(f, "NSGlassEffectView", glass, "setStyle:", "v@:q");
            Check(f, "NSGlassEffectView", glass, "setTintColor:", "v@:@");
            Check(f, "NSGlassEffectView", glass, "setCornerRadius:", "v@:d");
            Check(f, "NSGlassEffectView", glass, "setContentView:", "v@:@");
        }
        nint color = ObjC.Class("NSColor"u8);
        Check(f, "NSColor", color, "controlAccentColor", "@@:", classMethod: true);
        Check(f, "NSColor", color, "colorUsingColorSpace:", "@@:@");
        Check(f, "NSColor", color, "redComponent", "d@:");
        Check(f, "NSColor", color, "greenComponent", "d@:");
        Check(f, "NSColor", color, "blueComponent", "d@:");
        Check(f, "NSColorSpace", ObjC.Class("NSColorSpace"u8), "sRGBColorSpace", "@@:", classMethod: true);
        nint center = ObjC.Class("NSNotificationCenter"u8);
        Check(f, "NSNotificationCenter", center, "defaultCenter", "@@:", classMethod: true);
        Check(f, "NSNotificationCenter", center, "addObserver:selector:name:object:", "v@:@:@@");
        Check(f, "NSNotificationCenter", center, "removeObserver:", "v@:@");
        Check(f, "NSNotificationCenter", center, "postNotificationName:object:", "v@:@@");
        Check(f, "NSDistributedNotificationCenter", ObjC.Class("NSDistributedNotificationCenter"u8), "defaultCenter", "@@:", classMethod: true);
        Check(f, "FujuAppearanceObserver", MacAppearance.ObserverClass, "fujuAppearanceChanged:", "v@:@");
        Check(f, "FujuAppearanceObserver", MacAppearance.ObserverClass, "fujuAppearanceSettled:", "v@:@");
        Check(f, "NSScroller", ObjC.Class("NSScroller"u8), "preferredScrollerStyle", "q@:", classMethod: true);
        Check(f, "FujuSleepObserver", MacSleep.ObserverClass, "fujuWillSleep:", "v@:@");
        Check(f, "FujuSleepObserver", MacSleep.ObserverClass, "fujuDidWake:", "v@:@");
        Report(f);
    }

    [TestMethod]
    public void MetalSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        MetalContext context = MetalContext.Shared;
        nint device = context.Device;
        nint deviceClass = ObjC.object_getClass(device);

        Check(f, "MTLDevice", deviceClass, "newCommandQueue", "@@:");
        Check(f, "MTLDevice", deviceClass, "newLibraryWithData:error:", "@@:@^@");
        Check(f, "MTLDevice", deviceClass, "newRenderPipelineStateWithDescriptor:error:", "@@:@^@");
        Check(f, "MTLDevice", deviceClass, "newRenderPipelineStateWithDescriptor:options:reflection:error:", "@@:@Q^@^@");
        Check(f, "MTLDevice", deviceClass, "newBufferWithLength:options:", "@@:QQ");
        Check(f, "MTLDevice", deviceClass, "newTextureWithDescriptor:", "@@:@");
        Check(f, "MTLDevice", deviceClass, "newLibraryWithSource:options:error:", "@@:@@^@");
        Check(f, "MTLDevice", deviceClass, "newDepthStencilStateWithDescriptor:", "@@:@");
        Check(f, "MTLLibrary", ObjC.object_getClass(context.Library), "newFunctionWithName:", "@@:@");

        // The descriptor classes are class clusters: the methods live on the classes of the instances.
        nint pipelineInstance = Msg.Id(Msg.Id(ObjC.Class("MTLRenderPipelineDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Id(pipelineInstance, ObjC.Sel("autorelease"u8));
        nint pipelineDescriptor = ObjC.object_getClass(pipelineInstance);
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "setVertexFunction:", "v@:@");
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "setFragmentFunction:", "v@:@");
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "setLabel:", "v@:@");
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "setRasterSampleCount:", "v@:Q");
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "setStencilAttachmentPixelFormat:", "v@:Q");
        Check(f, "MTLRenderPipelineDescriptor", pipelineDescriptor, "colorAttachments", "@@:");
        nint colorArrayInstance = Msg.Id(pipelineInstance, ObjC.Sel("colorAttachments"u8));
        nint colorArray = ObjC.object_getClass(colorArrayInstance);
        Check(f, "MTLRenderPipelineColorAttachmentDescriptorArray", colorArray, "objectAtIndexedSubscript:", "@@:Q");
        nint color = ObjC.object_getClass(Msg.Id(colorArrayInstance, ObjC.Sel("objectAtIndexedSubscript:"u8), (nuint)0));
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setPixelFormat:", "v@:Q");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setBlendingEnabled:", "v@:B");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setSourceRGBBlendFactor:", "v@:Q");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setDestinationRGBBlendFactor:", "v@:Q");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setSourceAlphaBlendFactor:", "v@:Q");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setDestinationAlphaBlendFactor:", "v@:Q");
        Check(f, "MTLRenderPipelineColorAttachmentDescriptor", color, "setWriteMask:", "v@:Q");

        nint depthStencilInstance = Msg.Id(Msg.Id(ObjC.Class("MTLDepthStencilDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Id(depthStencilInstance, ObjC.Sel("autorelease"u8));
        nint depthStencil = ObjC.object_getClass(depthStencilInstance);
        Check(f, "MTLDepthStencilDescriptor", depthStencil, "setFrontFaceStencil:", "v@:@");
        Check(f, "MTLDepthStencilDescriptor", depthStencil, "setBackFaceStencil:", "v@:@");
        nint stencilInstance = Msg.Id(Msg.Id(ObjC.Class("MTLStencilDescriptor"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Id(stencilInstance, ObjC.Sel("autorelease"u8));
        nint stencil = ObjC.object_getClass(stencilInstance);
        Check(f, "MTLStencilDescriptor", stencil, "setStencilCompareFunction:", "v@:Q");
        Check(f, "MTLStencilDescriptor", stencil, "setStencilFailureOperation:", "v@:Q");
        Check(f, "MTLStencilDescriptor", stencil, "setDepthFailureOperation:", "v@:Q");
        Check(f, "MTLStencilDescriptor", stencil, "setDepthStencilPassOperation:", "v@:Q");
        Check(f, "MTLStencilDescriptor", stencil, "setReadMask:", "v@:I");
        Check(f, "MTLStencilDescriptor", stencil, "setWriteMask:", "v@:I");

        nint textureDescriptor = ObjC.Class("MTLTextureDescriptor"u8);
        Check(f, "MTLTextureDescriptor", textureDescriptor, "texture2DDescriptorWithPixelFormat:width:height:mipmapped:", "@@:QQQB", classMethod: true);
        nint texDescriptor = Msg.Id(textureDescriptor, ObjC.Sel("texture2DDescriptorWithPixelFormat:width:height:mipmapped:"u8), MTL.PixelFormatBGRA8Unorm, (nuint)4, (nuint)4, (byte)0);
        nint textureDescriptorInstanceClass = ObjC.object_getClass(texDescriptor);
        Check(f, "MTLTextureDescriptor", textureDescriptorInstanceClass, "setUsage:", "v@:Q");
        Check(f, "MTLTextureDescriptor", textureDescriptorInstanceClass, "setStorageMode:", "v@:Q");
        Check(f, "MTLTextureDescriptor", textureDescriptorInstanceClass, "setTextureType:", "v@:Q");
        Check(f, "MTLTextureDescriptor", textureDescriptorInstanceClass, "setSampleCount:", "v@:Q");
        Check(f, "MTLTextureDescriptor", textureDescriptorInstanceClass, "setArrayLength:", "v@:Q");

        nint passDescriptor = ObjC.Class("MTLRenderPassDescriptor"u8);
        Check(f, "MTLRenderPassDescriptor", passDescriptor, "renderPassDescriptor", "@@:", classMethod: true);
        nint pass = Msg.Id(passDescriptor, ObjC.Sel("renderPassDescriptor"u8));
        Check(f, "MTLRenderPassDescriptor", ObjC.object_getClass(pass), "colorAttachments", "@@:");
        Check(f, "MTLRenderPassDescriptor", ObjC.object_getClass(pass), "stencilAttachment", "@@:");
        nint stencilAttachment = ObjC.object_getClass(Msg.Id(pass, ObjC.Sel("stencilAttachment"u8)));
        Check(f, "MTLRenderPassStencilAttachmentDescriptor", stencilAttachment, "setClearStencil:", "v@:I");
        nint passColorArray = Msg.Id(pass, ObjC.Sel("colorAttachments"u8));
        Check(f, "MTLRenderPassColorAttachmentDescriptorArray", ObjC.object_getClass(passColorArray), "objectAtIndexedSubscript:", "@@:Q");
        nint attachment = Msg.Id(passColorArray, ObjC.Sel("objectAtIndexedSubscript:"u8), (nuint)0);
        nint passColor = ObjC.object_getClass(attachment);
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setTexture:", "v@:@");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setLoadAction:", "v@:Q");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setStoreAction:", "v@:Q");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setClearColor:", "v@:{MTLClearColor=dddd}");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setSlice:", "v@:Q");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setResolveTexture:", "v@:@");
        Check(f, "MTLRenderPassColorAttachmentDescriptor", passColor, "setResolveSlice:", "v@:Q");

        // Protocol objects: the encodings of the classes that implement them on this device.
        nint queueClass = ObjC.object_getClass(context.CommandQueue);
        Check(f, "MTLCommandQueue", queueClass, "commandBuffer", "@@:");

        nint commandBuffer = Msg.Id(context.CommandQueue, ObjC.Sel("commandBuffer"u8));
        nint bufferClass = ObjC.object_getClass(commandBuffer);
        Check(f, "MTLCommandBuffer", bufferClass, "renderCommandEncoderWithDescriptor:", "@@:@");
        Check(f, "MTLCommandBuffer", bufferClass, "blitCommandEncoder", "@@:");
        Check(f, "MTLCommandBuffer", bufferClass, "presentDrawable:", "v@:@");
        Check(f, "MTLCommandBuffer", bufferClass, "commit", "v@:");
        Check(f, "MTLCommandBuffer", bufferClass, "waitUntilCompleted", "v@:");
        Check(f, "MTLCommandBuffer", bufferClass, "waitUntilScheduled", "v@:");
        Check(f, "MTLCommandBuffer", bufferClass, "status", "Q@:");
        Check(f, "MTLCommandBuffer", bufferClass, "error", "@@:");
        Check(f, "MTLCommandBuffer", bufferClass, "GPUStartTime", "d@:");
        Check(f, "MTLCommandBuffer", bufferClass, "GPUEndTime", "d@:");

        nint buffer = Msg.Id(device, ObjC.Sel("newBufferWithLength:options:"u8), (nuint)256, (nuint)0);
        Check(f, "MTLBuffer", ObjC.object_getClass(buffer), "contents", "^v@:");

        Msg.Void(texDescriptor, ObjC.Sel("setUsage:"u8), MTL.TextureUsageRenderTarget);
        nint texture = Msg.Id(device, ObjC.Sel("newTextureWithDescriptor:"u8), texDescriptor);

        nint blit = Msg.Id(commandBuffer, ObjC.Sel("blitCommandEncoder"u8));
        nint blitClass = ObjC.object_getClass(blit);
        Check(f, "MTLBlitCommandEncoder", blitClass,
            "copyFromBuffer:sourceOffset:sourceBytesPerRow:sourceBytesPerImage:sourceSize:toTexture:destinationSlice:destinationLevel:destinationOrigin:",
            "v@:@QQQ" + MtlSize + "@QQ" + MtlOrigin);
        Check(f, "MTLBlitCommandEncoder", blitClass,
            "copyFromTexture:sourceSlice:sourceLevel:sourceOrigin:sourceSize:toBuffer:destinationOffset:destinationBytesPerRow:destinationBytesPerImage:",
            "v@:@QQ" + MtlOrigin + MtlSize + "@QQQ");
        Check(f, "MTLBlitCommandEncoder", blitClass, "generateMipmapsForTexture:", "v@:@");
        Check(f, "MTLBlitCommandEncoder", blitClass, "endEncoding", "v@:");
        Msg.Void(blit, ObjC.Sel("endEncoding"u8));

        Msg.Void(attachment, ObjC.Sel("setTexture:"u8), texture);
        nint encoder = Msg.Id(commandBuffer, ObjC.Sel("renderCommandEncoderWithDescriptor:"u8), pass);
        nint encoderClass = ObjC.object_getClass(encoder);
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setRenderPipelineState:", "v@:@");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setVertexBytes:length:atIndex:", "v@:^vQQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setVertexBuffer:offset:atIndex:", "v@:@QQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setFragmentBuffer:offset:atIndex:", "v@:@QQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setVertexBufferOffset:atIndex:", "v@:QQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setFragmentBufferOffset:atIndex:", "v@:QQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setFragmentTexture:atIndex:", "v@:@Q");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "drawPrimitives:vertexStart:vertexCount:instanceCount:", "v@:QQQQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setScissorRect:", "v@:{MTLScissorRect=QQQQ}");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setFragmentBytes:length:atIndex:", "v@:^vQQ");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setDepthStencilState:", "v@:@");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "setStencilReferenceValue:", "v@:I");
        Check(f, "MTLRenderCommandEncoder", encoderClass, "endEncoding", "v@:");

        nint drawable = ObjC.object_getClass(DrawableOf(device));
        CheckProtocol(f, drawable, "CAMetalDrawable"u8, "texture", required: true);
        CheckProtocol(f, drawable, "MTLDrawable"u8, "present", required: true);

        string? ioSurfaceEncoding = InstanceEncoding(deviceClass, "newTextureWithDescriptor:iosurface:plane:"u8);
        if (ioSurfaceEncoding is null)
            f.Add("MTLDevice -newTextureWithDescriptor:iosurface:plane:: not found");
        else
        {
            string normalized = Normalize(ioSurfaceEncoding);
            if (!normalized.StartsWith("@@:@", StringComparison.Ordinal) || !normalized.EndsWith("Q", StringComparison.Ordinal))
                f.Add("MTLDevice -newTextureWithDescriptor:iosurface:plane:: runtime " + ioSurfaceEncoding + ", expected @@:@*Q");
        }
        Msg.Void(encoder, ObjC.Sel("endEncoding"u8));

        ObjC.Release(texture);
        ObjC.Release(buffer);

        Report(f);
    }

    [TestMethod]
    public void ImplementedMethodsMatchTheMethodsTheyOverride()
    {
        List<string> f = [];
        nint view = MacClasses.View;
        nint nsView = ObjC.Class("NSView"u8);
        foreach (string selector in new[]
        {
            "isFlipped", "acceptsFirstMouse:", "setFrameSize:", "viewWillStartLiveResize", "viewDidEndLiveResize",
            "viewDidChangeBackingProperties", "mouseDown:", "mouseUp:", "rightMouseDown:", "rightMouseUp:",
            "otherMouseDown:", "otherMouseUp:", "mouseMoved:", "mouseDragged:", "rightMouseDragged:",
            "otherMouseDragged:", "mouseExited:", "acceptsFirstResponder", "keyDown:", "keyUp:", "flagsChanged:",
            "scrollWheel:", "magnifyWithEvent:", "rotateWithEvent:", "cursorUpdate:", "accessibilityChildren", "accessibilityFocusedUIElement",
            "accessibilityHitTest:",
        })
        {
            byte[] name = Encoding.ASCII.GetBytes(selector + "\0");
            Check(f, "FujuView", view, selector, InstanceEncoding(nsView, name) ?? "(missing in NSView)");
        }

        foreach (string action in new[] { "copy:", "cut:", "paste:", "selectAll:", "undo:", "redo:", "delete:" })
            Check(f, "FujuView", view, action, "v@:@");
        CheckProtocol(f, view, "NSUserInterfaceValidations"u8, "validateUserInterfaceItem:", required: true);

        Check(f, "FujuWindow", MacClasses.Window, "sendEvent:", "v@:@");

        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowShouldClose:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowWillClose:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowWillMove:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowWillStartLiveResize:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidMiniaturize:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidDeminiaturize:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidResize:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidMove:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidEnterFullScreen:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidExitFullScreen:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "applicationDidFinishLaunching:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "applicationShouldTerminate:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "applicationShouldHandleReopen:hasVisibleWindows:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "applicationDidBecomeActive:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "applicationDidResignActive:");
        CheckProtocol(f, MacClasses.ApplicationDelegate, "NSApplicationDelegate"u8, "application:openURLs:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidBecomeKey:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidResignKey:");
        CheckProtocol(f, MacClasses.WindowDelegate, "NSWindowDelegate"u8, "windowDidChangeOcclusionState:");

        // Methods with no counterpart in the SDK: their encodings must match the calls that reach them.
        Check(f, "FujuView", view, "fujuDisplayLinkFired:", "v@:@");
        Check(f, "FujuApplicationDelegate", MacClasses.ApplicationDelegate, "fujuReady:", "v@:@");

        Report(f);
    }

    /// <summary>A drawable of a small layer on the device, whose class implements the drawable protocols.</summary>
    private static nint DrawableOf(nint device)
    {
        nint layer = Msg.Id(ObjC.Class("CAMetalLayer"u8), ObjC.Sel("layer"u8));
        Msg.Void(layer, ObjC.Sel("setDevice:"u8), device);
        Msg.Void(layer, ObjC.Sel("setPixelFormat:"u8), MTL.PixelFormatBGRA8Unorm);
        Msg.Void(layer, ObjC.Sel("setDrawableSize:"u8), new CGSize(4, 4));
        nint drawable = Msg.Id(layer, ObjC.Sel("nextDrawable"u8));
        Assert.AreNotEqual(0, drawable, "CAMetalLayer -nextDrawable");
        return drawable;
    }

    private static void CheckProtocol(List<string> failures, nint cls, ReadOnlySpan<byte> protocolName, string selector, bool required = false)
    {
        nint protocol;
        fixed (byte* p = protocolName)
            protocol = ObjC.objc_getProtocol(p);
        string owner = Utf8.ToString(protocolName);
        if (protocol == 0)
        {
            failures.Add(owner + ": protocol not found");
            return;
        }
        byte[] name = Encoding.ASCII.GetBytes(selector + "\0");
        MethodDescription description = protocol_getMethodDescription(protocol, ObjC.Sel(name), required ? (byte)1 : (byte)0, 1);
        if (description.Types == null)
        {
            failures.Add(owner + " -" + selector + ": not in the protocol");
            return;
        }
        Check(failures, owner, cls, selector, Utf8.ToString(description.Types)!);
    }
}
