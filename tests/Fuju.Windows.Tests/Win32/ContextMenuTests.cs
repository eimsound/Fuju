using Fuju.Windows.Interop;
using Fuju.Windows.Win32;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The Win32 popup menu built for <see cref="Platform.IPlatformContextMenu"/> (<see cref="Win32ContextMenu"/>), read back
/// with <c>GetMenuItemInfoW</c> without being shown: a menu is never tracked here, since tracking runs a modal loop.
/// Runs in session 0.
/// </summary>
[TestClass]
public sealed unsafe class ContextMenuTests
{
    private sealed class Model
    {
        public bool PasteEnabled;
        public bool Wrap;
        public int Zoom;
        public bool DeleteEnabled = true;
        public readonly List<string> Ran = [];
    }

    private static MenuEntry[] Entries(Model m) =>
    [
        MenuFlyoutItem("Copy", () => m.Ran.Add("copy"), accelerator: "Ctrl+C"),
        MenuFlyoutItem("Paste", () => m.Ran.Add("paste"), accelerator: "Ctrl+V", isEnabled: () => m.PasteEnabled),
        MenuFlyoutSeparator(),
        ToggleMenuFlyoutItem("Word wrap", () => m.Wrap, v => m.Wrap = v),
        RadioMenuFlyoutItem("100 %", () => m.Zoom == 100, () => m.Zoom = 100),
        RadioMenuFlyoutItem("200 %", () => m.Zoom == 200, () => m.Zoom = 200),
        MenuFlyoutSubItem("Fish & chips",
            MenuFlyoutItem("Delete", () => m.Ran.Add("delete"), accelerator: "Del", isEnabled: () => m.DeleteEnabled),
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Rename", () => m.Ran.Add("rename"))),
    ];

    private static MENUITEMINFOW Item(nint menu, int position, out string text)
    {
        char* buffer = stackalloc char[128];
        MENUITEMINFOW info = new()
        {
            Size = (uint)sizeof(MENUITEMINFOW),
            Mask = User32.MIIM_FTYPE | User32.MIIM_STATE | User32.MIIM_ID | User32.MIIM_SUBMENU | User32.MIIM_STRING,
            TypeData = buffer,
            Length = 128,
        };
        Assert.AreNotEqual(0, User32.GetMenuItemInfoW(menu, (uint)position, 1, &info), "item " + position);
        text = (info.Type & User32.MFT_SEPARATOR) != 0 ? "" : new string(buffer, 0, (int)info.Length);
        info.TypeData = null;
        return info;
    }

    private static uint State(nint menu, int position) => Item(menu, position, out _).State;

    [TestMethod]
    public void TheItemsAreTheEntriesInOrderWithTheirAcceleratorTextSeparatorsSubmenusAndMarks()
    {
        using var menu = new Win32ContextMenu(Entries(new Model()), rightToLeft: false, _ => { });
        nint handle = menu.Handle;
        Assert.AreNotEqual(0, handle);
        Assert.AreEqual(7, User32.GetMenuItemCount(handle));

        string[] texts = new string[7];
        MENUITEMINFOW[] items = new MENUITEMINFOW[7];
        for (int i = 0; i < 7; i++)
            items[i] = Item(handle, i, out texts[i]);

        CollectionAssert.AreEqual(new[] { "Copy\tCtrl+C", "Paste\tCtrl+V", "", "Word wrap", "100 %", "200 %", "Fish && chips" }, texts,
            "the accelerator's text after a tab, which Windows shows at the end; an ampersand doubled to show as itself");
        Assert.AreEqual(User32.MFT_SEPARATOR, items[2].Type & User32.MFT_SEPARATOR);
        for (int i = 0; i < 7; i++)
        {
            if (i != 2)
                Assert.AreEqual(0u, items[i].Type & User32.MFT_SEPARATOR, "item " + i);
            Assert.AreEqual(0u, items[i].Type & User32.MFT_RIGHTORDER, "item " + i);
        }

        Assert.AreEqual(0u, items[3].Type & User32.MFT_RADIOCHECK, "a check item has the check mark");
        Assert.AreEqual(User32.MFT_RADIOCHECK, items[4].Type & User32.MFT_RADIOCHECK, "a radio item has the radio mark");
        Assert.AreEqual(User32.MFT_RADIOCHECK, items[5].Type & User32.MFT_RADIOCHECK);

        uint[] ids = [items[0].Id, items[1].Id, items[3].Id, items[4].Id, items[5].Id];
        CollectionAssert.AllItemsAreUnique(ids);
        Assert.IsFalse(ids.Contains(0u), "every item that can be chosen has a command identifier");
        for (int i = 0; i < 6; i++)
            Assert.AreEqual(0, items[i].SubMenu, "item " + i);

        nint sub = items[6].SubMenu;
        Assert.AreNotEqual(0, sub, "the submenu");
        Assert.AreEqual(3, User32.GetMenuItemCount(sub));
        MENUITEMINFOW delete = Item(sub, 0, out string deleteText);
        MENUITEMINFOW line = Item(sub, 1, out _);
        MENUITEMINFOW rename = Item(sub, 2, out string renameText);
        Assert.AreEqual("Delete\tDel", deleteText);
        Assert.AreEqual(User32.MFT_SEPARATOR, line.Type & User32.MFT_SEPARATOR);
        Assert.AreEqual("Rename", renameText);
        Assert.IsFalse(ids.Contains(delete.Id) || ids.Contains(rename.Id) || delete.Id == rename.Id, "identifiers are unique across submenus");
    }

    [TestMethod]
    public void InARightToLeftMenuEveryItemCascadesToTheLeft()
    {
        using var menu = new Win32ContextMenu(Entries(new Model()), rightToLeft: true, _ => { });
        for (int i = 0; i < 7; i++)
            Assert.AreEqual(User32.MFT_RIGHTORDER, Item(menu.Handle, i, out _).Type & User32.MFT_RIGHTORDER, "item " + i);
        nint sub = Item(menu.Handle, 6, out _).SubMenu;
        for (int i = 0; i < 3; i++)
            Assert.AreEqual(User32.MFT_RIGHTORDER, Item(sub, i, out _).Type & User32.MFT_RIGHTORDER, "submenu item " + i);
    }

    [TestMethod]
    public void TheStateIsReadWhenTheMenuAndEachSubmenuAreAboutToShow()
    {
        var m = new Model { Zoom = 200, DeleteEnabled = false };
        using var menu = new Win32ContextMenu(Entries(m), rightToLeft: false, _ => { });
        nint handle = menu.Handle;
        nint sub = Item(handle, 6, out _).SubMenu;
        for (int i = 0; i < 7; i++)
        {
            if (i != 2) // Windows reports a separator as greyed of itself.
                Assert.AreEqual(0u, State(handle, i), "no state before the menu is about to show; item " + i);
        }

        menu.OnInitMenuPopup(handle);
        Assert.AreEqual(0u, State(handle, 0));
        Assert.AreEqual(User32.MFS_DISABLED, State(handle, 1), "greyed while disabled");
        Assert.AreEqual(0u, State(handle, 3));
        Assert.AreEqual(0u, State(handle, 4));
        Assert.AreEqual(User32.MFS_CHECKED, State(handle, 5), "the selected radio item");
        Assert.AreEqual(0u, State(sub, 0), "a submenu's state waits for the submenu");

        m.PasteEnabled = true;
        m.Wrap = true;
        m.Zoom = 100;
        menu.OnInitMenuPopup(handle);
        Assert.AreEqual(0u, State(handle, 1), "read again the next time");
        Assert.AreEqual(User32.MFS_CHECKED, State(handle, 3), "the check item");
        Assert.AreEqual(User32.MFS_CHECKED, State(handle, 4));
        Assert.AreEqual(0u, State(handle, 5));

        menu.OnInitMenuPopup(sub);
        Assert.AreEqual(User32.MFS_DISABLED, State(sub, 0), "the submenu's item, when the submenu is about to show");
        Assert.AreEqual(0u, State(sub, 2));
        m.DeleteEnabled = true;
        menu.OnInitMenuPopup(sub);
        Assert.AreEqual(0u, State(sub, 0));

        using var other = new Win32ContextMenu([MenuFlyoutItem("Other", () => { }, isEnabled: () => false)], rightToLeft: false, _ => { });
        menu.OnInitMenuPopup(other.Handle);
        Assert.AreEqual(0u, State(other.Handle, 0), "another menu is not touched");
    }

    [TestMethod]
    public void ChoosingAnItemByItsCommandIdentifierRunsTheHandlerWithItsEntry()
    {
        var m = new Model();
        MenuEntry[] entries = Entries(m);
        var chosen = new List<MenuEntry>();
        using var menu = new Win32ContextMenu(entries, rightToLeft: false, entry =>
        {
            chosen.Add(entry);
            MenuBehaviour.InvokeIn(null, null, entry);
        });
        nint handle = menu.Handle;
        nint sub = Item(handle, 6, out _).SubMenu;

        Assert.IsTrue(menu.Choose(Item(handle, 0, out _).Id));
        Assert.IsTrue(menu.Choose(Item(handle, 3, out _).Id));
        Assert.IsTrue(menu.Choose(Item(sub, 2, out _).Id));
        CollectionAssert.AreEqual(new[] { entries[0], entries[3], ((MenuFlyoutSubItemEntry)entries[6]).Items[2] }, chosen);
        CollectionAssert.AreEqual(new[] { "copy", "rename" }, m.Ran);
        Assert.IsTrue(m.Wrap, "the check item toggled");

        Assert.IsFalse(menu.Choose(0), "nothing chosen");
        Assert.IsFalse(menu.Choose(1000), "not an item of this menu");
        Assert.HasCount(3, chosen);
    }

    [TestMethod]
    public void ADisposedMenuIsDestroyedAndDoesNothing()
    {
        var m = new Model();
        int calls = 0;
        var menu = new Win32ContextMenu(Entries(m), rightToLeft: false, _ => calls++);
        nint handle = menu.Handle;
        nint sub = Item(handle, 6, out _).SubMenu;
        uint copy = Item(handle, 0, out _).Id;

        menu.Dispose();
        Assert.AreEqual(0, menu.Handle);
        Assert.AreEqual(-1, User32.GetMenuItemCount(handle), "the menu is destroyed");
        Assert.AreEqual(-1, User32.GetMenuItemCount(sub), "and its submenu with it");
        Assert.IsFalse(menu.Choose(copy));
        menu.OnInitMenuPopup(handle);
        menu.Dispose();
        Assert.AreEqual(0, calls);
    }

    [TestMethod]
    public void MenusAreThemedWhereTheSystemNamesTheFunctionsByTheirOrdinals()
    {
        uint build = UxTheme.SystemBuild();
        Assert.IsGreaterThan(0u, build, "RtlGetVersion");
        Assert.AreEqual(build >= UxTheme.SetPreferredAppModeBuild, UxTheme.CanThemeMenus);
    }
}
