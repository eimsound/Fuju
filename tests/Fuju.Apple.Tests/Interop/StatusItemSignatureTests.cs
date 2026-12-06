using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors a tray icon's status item sends, its target's method, and those the status item tests read with.</summary>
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

        // Used only by the tests, to read the status item back.
        Check(f, "NSStatusItem", item, "menu", "@@:");
        Check(f, "NSStatusBarButton", button, "image", "@@:");
        Check(f, "NSStatusBarButton", button, "toolTip", "@@:");
        Check(f, "NSStatusBarButton", button, "title", "@@:");
        Check(f, "NSStatusBarButton", button, "imagePosition", "Q@:");
        Check(f, "NSStatusBarButton", button, "action", ":@:");
        Check(f, "NSStatusBarButton", button, "target", "@@:");
        Check(f, "NSStatusBarButton", button, "imageScaling", "Q@:");
        Check(f, "NSImage", image, "isTemplate", "B@:");
        Check(f, "NSImage", image, "size", SizeType + "@:");

        Report(f);
    }
}
