using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// The <c>NSMenu</c>s built from menu descriptions, for the menu bar and for context menus: inspected as AppKit holds
/// them, updated as AppKit does before showing them, and their actions performed; nothing is shown.
/// </summary>
[TestClass]
public sealed class NativeMenuTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    private static class Sel
    {
        internal static readonly nint ItemAtIndex = ObjC.Sel("itemAtIndex:"u8);
        internal static readonly nint Title = ObjC.Sel("title"u8);
        internal static readonly nint IsSeparatorItem = ObjC.Sel("isSeparatorItem"u8);
        internal static readonly nint IsSectionHeader = ObjC.Sel("isSectionHeader"u8);
        internal static readonly nint Submenu = ObjC.Sel("submenu"u8);
        internal static readonly nint KeyEquivalent = ObjC.Sel("keyEquivalent"u8);
        internal static readonly nint KeyEquivalentModifierMask = ObjC.Sel("keyEquivalentModifierMask"u8);
        internal static readonly nint State = ObjC.Sel("state"u8);
        internal static readonly nint IsEnabled = ObjC.Sel("isEnabled"u8);
        internal static readonly nint Update = ObjC.Sel("update"u8);
        internal static readonly nint Delegate = ObjC.Sel("delegate"u8);
        internal static readonly nint PerformKeyEquivalent = ObjC.Sel("performKeyEquivalent:"u8);
        internal static readonly nint PerformActionForItemAtIndex = ObjC.Sel("performActionForItemAtIndex:"u8);
    }

    private sealed class Model
    {
        public bool Wrap;
        public int Zoom;
        public bool PasteEnabled;
        public bool EditEnabled = true;
        public readonly List<string> Invoked = [];
    }

    private static MenuBarItem[] Bar(Model m) =>
    [
        MenuBarItem("File",
            MenuFlyoutItem("Open…", () => m.Invoked.Add("open"), accelerator: "Ctrl+O"),
            MenuFlyoutItem("Save As…", () => m.Invoked.Add("save as"), accelerator: "Cmd+Shift+S"),
            MenuFlyoutSeparator(),
            MenuFlyoutSubItem("Recent",
                MenuFlyoutItem("a.txt", () => m.Invoked.Add("a")),
                MenuFlyoutItem("b.txt", () => m.Invoked.Add("b")))),
        MenuBarItem("Edit", () => m.EditEnabled,
            MenuFlyoutItem("Paste", () => m.Invoked.Add("paste"), accelerator: "⌘V", isEnabled: () => m.PasteEnabled),
            ToggleMenuFlyoutItem("Word wrap", () => m.Wrap, v => m.Wrap = v),
            RadioMenuFlyoutItem("Small", () => m.Zoom == 0, () => m.Zoom = 0),
            RadioMenuFlyoutItem("Large", () => m.Zoom == 1, () => m.Zoom = 1)),
    ];

    /// <summary>What the core gives the platform: runs the chosen entry's action.</summary>
    private static void Invoke(MenuEntry entry) => MenuBehaviour.InvokeIn(null, null, entry);

    private static nint Item(nint menu, long index) => Msg.Id(menu, Sel.ItemAtIndex, index);

    private static string? Title(nint objectWithTitle) => Foundation.ToManaged(Msg.Id(objectWithTitle, Sel.Title));

    private static nint Submenu(nint item) => Msg.Id(item, Sel.Submenu);

    private static long Count(nint menu) => Msg.Int(menu, MacMenu.Sel.NumberOfItems);

    private static nint MainMenu() => Msg.Id(MacApplication.Instance.NativeApplication, MacMenu.Sel.MainMenu);

    private static void OnMain(Action action) => MainThread.Invoke(() =>
    {
        using (ObjC.AutoreleasePool())
            action();
    }, TestTimeout);

    [TestMethod]
    public void TheMenuBarKeepsTheApplicationMenuFirstAndAddsTheApplicationsMenusInOrder()
    {
        using var platform = new ApplePlatform();
        var m = new Model();
        OnMain(() =>
        {
            try
            {
                ((IPlatformMenuBar)platform).SetMenuBar(Bar(m), Invoke);
                nint main = MainMenu();
                Assert.AreEqual(3, Count(main));
                nint applicationMenu = Submenu(Item(main, 0));
                Assert.StartsWith("Quit ", Title(Item(applicationMenu, Count(applicationMenu) - 1))!, "the application menu, with Quit");

                nint file = Submenu(Item(main, 1));
                Assert.AreEqual("File", Title(file), "the menu bar shows the menu's title");
                Assert.AreEqual("File", Title(Item(main, 1)));
                Assert.AreEqual(4, Count(file));
                Assert.AreEqual("Open…", Title(Item(file, 0)));
                Assert.AreEqual("o", Foundation.ToManaged(Msg.Id(Item(file, 0), Sel.KeyEquivalent)));
                Assert.AreEqual(MacMenu.CommandKeyMask, Msg.UInt(Item(file, 0), Sel.KeyEquivalentModifierMask));
                Assert.AreEqual("s", Foundation.ToManaged(Msg.Id(Item(file, 1), Sel.KeyEquivalent)));
                Assert.AreEqual(MacMenu.CommandKeyMask | MacMenu.ShiftKeyMask, Msg.UInt(Item(file, 1), Sel.KeyEquivalentModifierMask));
                Assert.AreEqual(1, Msg.Bool(Item(file, 2), Sel.IsSeparatorItem));
                Assert.AreEqual("Recent", Title(Item(file, 3)));
                nint recent = Submenu(Item(file, 3));
                Assert.AreEqual(2, Count(recent));
                Assert.AreEqual("a.txt", Title(Item(recent, 0)));
                Assert.AreEqual("b.txt", Title(Item(recent, 1)));
                Assert.AreEqual(string.Empty, Foundation.ToManaged(Msg.Id(Item(recent, 0), Sel.KeyEquivalent)), "no accelerator, no key equivalent");

                nint edit = Submenu(Item(main, 2));
                Assert.AreEqual("Edit", Title(edit));
                Assert.AreEqual(4, Count(edit));
                Assert.AreEqual("v", Foundation.ToManaged(Msg.Id(Item(edit, 0), Sel.KeyEquivalent)));
                Assert.AreEqual(MacMenu.CommandKeyMask, Msg.UInt(Item(edit, 0), Sel.KeyEquivalentModifierMask));

                ((IPlatformMenuBar)platform).SetMenuBar([MenuBarItem("View", MenuFlyoutItem("Zoom", () => { }))], Invoke);
                Assert.AreEqual(2, Count(MainMenu()), "setting the bar again replaces the application's menus");
                Assert.AreEqual("View", Title(Submenu(Item(MainMenu(), 1))));
                Assert.IsNotNull(MacMenu.Bar);

                ((IPlatformMenuBar)platform).SetMenuBar([], Invoke);
                Assert.AreEqual(1, Count(MainMenu()), "an empty bar leaves the application menu");
                Assert.IsNull(MacMenu.Bar);
            }
            finally
            {
                ((IPlatformMenuBar)platform).SetMenuBar([], Invoke);
            }
        });
    }

    [TestMethod]
    public void EnabledCheckedAndSelectedStateIsReadAgainWhenAMenuUpdates()
    {
        using var platform = new ApplePlatform();
        var m = new Model();
        OnMain(() =>
        {
            try
            {
                ((IPlatformMenuBar)platform).SetMenuBar(Bar(m), Invoke);
                nint main = MainMenu();
                nint edit = Submenu(Item(main, 2));
                Msg.Void(edit, Sel.Update);
                Assert.AreEqual(0, Msg.Bool(Item(edit, 0), Sel.IsEnabled), "Paste is disabled");
                Assert.AreEqual(MacMenu.StateOff, Msg.Int(Item(edit, 1), Sel.State));
                Assert.AreEqual(MacMenu.StateOn, Msg.Int(Item(edit, 2), Sel.State), "Small is selected");
                Assert.AreEqual(MacMenu.StateOff, Msg.Int(Item(edit, 3), Sel.State));

                m.PasteEnabled = true;
                m.Wrap = true;
                m.Zoom = 1;
                Msg.Void(edit, Sel.Update);
                Assert.AreEqual(1, Msg.Bool(Item(edit, 0), Sel.IsEnabled));
                Assert.AreEqual(MacMenu.StateOn, Msg.Int(Item(edit, 1), Sel.State));
                Assert.AreEqual(MacMenu.StateOff, Msg.Int(Item(edit, 2), Sel.State));
                Assert.AreEqual(MacMenu.StateOn, Msg.Int(Item(edit, 3), Sel.State));

                Msg.Void(main, Sel.Update);
                Assert.AreEqual(1, Msg.Bool(Item(main, 2), Sel.IsEnabled));
                m.EditEnabled = false;
                Msg.Void(main, Sel.Update);
                Assert.AreEqual(0, Msg.Bool(Item(main, 2), Sel.IsEnabled), "the menu bar item's own enabled state");
                Assert.AreEqual(1, Msg.Bool(Item(main, 1), Sel.IsEnabled));
            }
            finally
            {
                ((IPlatformMenuBar)platform).SetMenuBar([], Invoke);
            }
        });
    }

    [TestMethod]
    public void AMenuMadeByAFunctionIsFilledEachTimeItUpdatesAndItsItemsRunTheEntriesOfThatTime()
    {
        using var platform = new ApplePlatform();
        var invoked = new List<string>();
        var windows = new List<string> { "One" };
        OnMain(() =>
        {
            try
            {
                ((IPlatformMenuBar)platform).SetMenuBar(
                [
                    MenuBarItem("Window", () =>
                    [
                        .. windows.Select(name => MenuFlyoutItem(name, () => invoked.Add(name))),
                        MenuFlyoutSubItem("Move to", () => [.. windows.Select(name => MenuFlyoutItem("To " + name, () => invoked.Add("to " + name)))]),
                    ]),
                ], Invoke);
                nint menu = Submenu(Item(MainMenu(), 1));
                for (int round = 0; round < 3; round++)
                {
                    // AppKit asks a menu's delegate for its items before it opens; here it is asked as AppKit asks it.
                    Msg.Void(Msg.Id(menu, Sel.Delegate), MacMenu.Sel.MenuNeedsUpdate, menu);
                    Assert.AreEqual(windows.Count + 1, Count(menu));
                    nint move = Submenu(Item(menu, windows.Count));
                    Msg.Void(Msg.Id(move, Sel.Delegate), MacMenu.Sel.MenuNeedsUpdate, move);
                    Assert.AreEqual("To " + windows[^1], Title(Item(move, windows.Count - 1)));
                    Msg.Void(menu, Sel.PerformActionForItemAtIndex, (long)windows.Count - 1);
                    Msg.Void(move, Sel.PerformActionForItemAtIndex, (long)windows.Count - 1);
                    CollectionAssert.AreEqual(new[] { windows[^1], "to " + windows[^1] }, invoked);
                    invoked.Clear();
                    windows.Add("Window " + round);
                }
            }
            finally
            {
                ((IPlatformMenuBar)platform).SetMenuBar([], Invoke);
            }
        });
    }

    [TestMethod]
    public void AKeyEquivalentFindsItsItemInAMenuMadeByAFunctionThatWasNeverOpened()
    {
        using var platform = new ApplePlatform();
        int opened = 0;
        OnMain(() =>
        {
            try
            {
                ((IPlatformMenuBar)platform).SetMenuBar(
                [
                    MenuBarItem("File", () => [MenuFlyoutItem("Open", () => opened++, accelerator: "Cmd+Y")]),
                ], Invoke);
                nint key = NativeEvents.Key(NativeEvents.KeyDownType, 16, "y", "y", MacMenu.CommandKeyMask);
                Assert.AreEqual(1, Msg.Bool(MainMenu(), Sel.PerformKeyEquivalent, key));
                Assert.AreEqual(1, opened);
            }
            finally
            {
                ((IPlatformMenuBar)platform).SetMenuBar([], Invoke);
            }
        });
    }

    [TestMethod]
    public void AContextMenuIsBuiltFromItsEntriesAndAnswersOnlyWhileItsTargetLives()
    {
        var m = new Model();
        MenuEntry[] entries =
        [
            MenuFlyoutItem("Copy", () => m.Invoked.Add("copy"), accelerator: "Cmd+C"),
            MenuFlyoutSubItem("More", MenuFlyoutItem("Delete", () => m.Invoked.Add("delete"), accelerator: "Delete")),
        ];
        OnMain(() =>
        {
            _ = MacApplication.Instance.NativeApplication; // AppKit validates a menu's items through the application.
            var built = new MacMenu(Invoke);
            nint menu = built.Build(string.Empty, entries);
            try
            {
                nint more = Submenu(Item(menu, 1));
                Assert.AreEqual("\b", Foundation.ToManaged(Msg.Id(Item(more, 0), Sel.KeyEquivalent)));
                Assert.AreEqual(0ul, (ulong)Msg.UInt(Item(more, 0), Sel.KeyEquivalentModifierMask));

                Msg.Void(menu, Sel.PerformActionForItemAtIndex, 0L);
                Msg.Void(more, Sel.PerformActionForItemAtIndex, 0L);
                CollectionAssert.AreEqual(new[] { "copy", "delete" }, m.Invoked);

                built.Dispose();
                Msg.Void(menu, Sel.PerformActionForItemAtIndex, 0L);
                Assert.HasCount(2, m.Invoked, "nothing runs once the menu has been disposed");
            }
            finally
            {
                built.Dispose();
                ObjC.Release(menu);
            }
        });
    }

    [TestMethod]
    public void AHeaderIsASectionHeaderThatRunsNothing()
    {
        var m = new Model();
        MenuEntry[] entries =
        [
            MenuFlyoutHeader("Clipboard"),
            MenuFlyoutItem("Copy", () => m.Invoked.Add("copy")),
            MenuFlyoutSubItem("More", MenuFlyoutHeader("Danger"), MenuFlyoutItem("Delete", () => m.Invoked.Add("delete"))),
        ];
        OnMain(() =>
        {
            _ = MacApplication.Instance.NativeApplication; // AppKit validates a menu's items through the application.
            var built = new MacMenu(Invoke);
            nint menu = built.Build(string.Empty, entries);
            try
            {
                Assert.AreEqual(3, Count(menu));
                Assert.AreEqual(1, Msg.Bool(Item(menu, 0), Sel.IsSectionHeader));
                Assert.AreEqual("Clipboard", Title(Item(menu, 0)));
                Assert.AreEqual(0, Msg.Bool(Item(menu, 1), Sel.IsSectionHeader));
                nint more = Submenu(Item(menu, 2));
                Assert.AreEqual(1, Msg.Bool(Item(more, 0), Sel.IsSectionHeader), "in a submenu too");

                Msg.Void(menu, Sel.PerformActionForItemAtIndex, 0L);
                Msg.Void(more, Sel.PerformActionForItemAtIndex, 0L);
                Msg.Void(menu, Sel.PerformActionForItemAtIndex, 1L);
                CollectionAssert.AreEqual(new[] { "copy" }, m.Invoked, "a header runs nothing");
            }
            finally
            {
                built.Dispose();
                ObjC.Release(menu);
            }
        });
    }
}
