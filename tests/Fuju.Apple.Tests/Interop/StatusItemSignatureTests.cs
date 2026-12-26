using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors a tray icon's status item sends and its target's method.</summary>
public sealed partial class SignatureTests
{
    [TestMethod]
    public void StatusItemSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint bar = ObjC.Class("NSStatusBar"u8);
        nint item = ObjC.Class("NSStatusItem"u8);
        nint button = ObjC.Class("NSStatusBarButton"u8);
        nint image = ObjC.Class("NSImage"u8);

        Check(f, "NSStatusBar", bar, "systemStatusBar", "@@:", classMethod: true);
        Check(f, "NSStatusBar", bar, "statusItemWithLength:", "@@:d");
        Check(f, "NSStatusBar", bar, "removeStatusItem:", "v@:@");
        Check(f, "NSStatusItem", item, "button", "@@:");
        Check(f, "NSStatusItem", item, "setMenu:", "v@:@");
        Check(f, "NSStatusBarButton", button, "setImage:", "v@:@");
        Check(f, "NSStatusBarButton", button, "setImageScaling:", "v@:Q");
        Check(f, "NSStatusBarButton", button, "setToolTip:", "v@:@");
        Check(f, "NSStatusBarButton", button, "setTitle:", "v@:@");
        Check(f, "NSStatusBarButton", button, "setImagePosition:", "v@:Q");
        Check(f, "NSStatusBarButton", button, "setTarget:", "v@:@");
        Check(f, "NSStatusBarButton", button, "setAction:", "v@::");
        Check(f, "NSImage", image, "setTemplate:", "v@:B");
        Check(f, "NSScreen", ObjC.Class("NSScreen"u8), "mainScreen", "@@:", classMethod: true);
        Check(f, "NSScreen", ObjC.Class("NSScreen"u8), "backingScaleFactor", "d@:");

        Check(f, "FujuStatusItemTarget", MacStatusItem.TargetClass, "fujuStatusItemClicked:", "v@:@");

        Report(f);
    }
}
