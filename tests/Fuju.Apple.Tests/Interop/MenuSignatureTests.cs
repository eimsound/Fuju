using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;

namespace Fuju.Apple.Tests.Interop;

/// <summary>The selectors the system menus send, the target's methods, and those the menu tests read with.</summary>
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
        Check(f, "NSWindow", ObjC.Class("NSWindow"u8), "convertRectFromScreen:", Rect + "@:" + Rect);

        nint target = MacMenu.TargetClass;
        Check(f, "FujuMenuTarget", target, "fujuMenuItemChosen:", "v@:@");
        CheckProtocol(f, target, "NSMenuItemValidation"u8, "validateMenuItem:", required: true);

        // Used only by the tests, to read the menus back and act on them.
        Check(f, "NSMenu", menu, "itemAtIndex:", "@@:q");
        Check(f, "NSMenu", menu, "title", "@@:");
        Check(f, "NSMenu", menu, "update", "v@:");
        Check(f, "NSMenu", menu, "performActionForItemAtIndex:", "v@:q");
        Check(f, "NSMenuItem", item, "title", "@@:");
        Check(f, "NSMenuItem", item, "isSeparatorItem", "B@:");
        Check(f, "NSMenuItem", item, "isSectionHeader", "B@:");
        Check(f, "NSMenuItem", item, "submenu", "@@:");
        Check(f, "NSMenuItem", item, "keyEquivalent", "@@:");
        Check(f, "NSMenuItem", item, "keyEquivalentModifierMask", "Q@:");
        Check(f, "NSMenuItem", item, "state", "q@:");
        Check(f, "NSMenuItem", item, "isEnabled", "B@:");

        Report(f);
    }
}
