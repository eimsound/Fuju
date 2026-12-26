using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors the system menus send and the target's methods.</summary>
public sealed partial class SignatureTests
{
    [TestMethod]
    public void MenuSelectorsMatchTheHeaders()
    {
        List<string> f = [];
        AppKit.EnsureLoaded();
        nint menu = ObjC.Class("NSMenu"u8);
        nint item = ObjC.Class("NSMenuItem"u8);

        Check(f, "NSMenu", menu, "initWithTitle:", "@@:@");
        Check(f, "NSMenu", menu, "numberOfItems", "q@:");
        Check(f, "NSMenu", menu, "removeItemAtIndex:", "v@:q");
        Check(f, "NSMenu", menu, "popUpMenuPositioningItem:atLocation:inView:", "B@:@" + PointType + "@");
        Check(f, "NSMenuItem", item, "separatorItem", "@@:", classMethod: true);
        Check(f, "NSMenuItem", item, "sectionHeaderWithTitle:", "@@:@", classMethod: true);
        Check(f, "NSMenuItem", item, "setTarget:", "v@:@");
        Check(f, "NSMenuItem", item, "setTag:", "v@:q");
        Check(f, "NSMenuItem", item, "tag", "q@:");
        Check(f, "NSMenuItem", item, "setState:", "v@:q");
        Check(f, "NSMenuItem", item, "setKeyEquivalentModifierMask:", "v@:Q");
        Check(f, "NSApplication", ObjC.Class("NSApplication"u8), "mainMenu", "@@:");
        Check(f, "NSEvent", ObjC.Class("NSEvent"u8), "addLocalMonitorForEventsMatchingMask:handler:", "@@:Q@?", classMethod: true);
        Check(f, "NSEvent", ObjC.Class("NSEvent"u8), "removeMonitor:", "v@:@", classMethod: true);

        nint target = MacMenu.TargetClass;
        Check(f, "FujuMenuTarget", target, "fujuMenuItemChosen:", "v@:@");
        CheckProtocol(f, target, "NSMenuItemValidation"u8, "validateMenuItem:", required: true);

        Report(f);
    }
}
