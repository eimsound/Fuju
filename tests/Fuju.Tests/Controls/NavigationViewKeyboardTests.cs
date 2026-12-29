using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class NavigationViewKeyboardTests
{
    [TestMethod]
    public void TheItemsAndTheFooterAreEachOneTabStopOnTheSelectedItem()
    {
        var selected = new Signal<string?>("music");
        NavigationEntry[] items = [NavigationViewItem("home", "Home"), NavigationViewItem("music", "Music"), NavigationViewItem("video", "Video")];
        NavigationEntry[] footer = [NavigationViewItem("about", "About")];
        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"),
                   footerItems: footer, showSettings: true, paneMode: NavigationPaneMode.Left), new Size(1200, 600)))
        {
            Node Item(string name) => ui.FindAccessible(SemanticRole.ListBoxOption, name).Node!;

            Assert.IsTrue(Item("Music").IsTabStop);
            Assert.IsFalse(Item("Home").IsTabStop);
            Assert.IsFalse(Item("Video").IsTabStop);
            Assert.IsTrue(Item("About").IsTabStop, "the footer's stop is its first item while the selection is elsewhere");
            Assert.IsFalse(Item("Settings").IsTabStop);

            Item("Music").Focus();
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            Assert.AreEqual(Item("Video"), ui.FocusedNode);
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            Assert.AreEqual(Item("About"), ui.FocusedNode, "the arrows go on from the last item into the footer");
            Assert.IsTrue(Item("Music").IsTabStop, "the items are a Tab stop again once focus is in the footer");
            ui.Press(Key.FromNamed(NamedKey.ArrowUp));
            Assert.AreEqual(Item("Video"), ui.FocusedNode);
            ui.Tab();
            Assert.AreEqual(Item("About"), ui.FocusedNode, "one Tab leaves the items");
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            Assert.AreEqual(Item("Settings"), ui.FocusedNode);
            ui.Tab(backward: true);
            Assert.AreEqual(Item("Music"), ui.FocusedNode, "Shift+Tab comes back to the selected item");
        }

        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"),
                   footerItems: footer, paneMode: NavigationPaneMode.Top), new Size(1200, 600)))
        {
            Node Tab(string name) => ui.FindAccessible(SemanticRole.Tab, name).Node!;

            Assert.IsTrue(Tab("Music").IsTabStop);
            Assert.IsFalse(Tab("Home").IsTabStop);
            Tab("Music").Focus();
            ui.Press(Key.FromNamed(NamedKey.End));
            Assert.AreEqual(Tab("Video"), ui.FocusedNode, "End stays in the row of tabs");
            ui.Press(Key.FromNamed(NamedKey.ArrowRight));
            Assert.AreEqual(Tab("About"), ui.FocusedNode, "right goes on into the footer");
            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
            Assert.AreEqual(Tab("Video"), ui.FocusedNode);
            ui.Tab();
            Assert.AreEqual(Tab("About"), ui.FocusedNode, "one Tab leaves the tabs");
        }
    }
    [TestMethod]
    public void TheArrowsMoveFocusInAPaneThatScrolls()
    {
        var selected = new Signal<string?>("0");
        var items = new NavigationEntry[20];
        for (int i = 0; i < items.Length; i++)
            items[i] = NavigationViewItem(i.ToString(), "Item " + i);
        using var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"),
            paneMode: NavigationPaneMode.Left), new Size(1200, 300));
        ui.FindAccessible(SemanticRole.ListBoxOption, "Item 0").Node!.Focus();
        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(ui.FindAccessible(SemanticRole.ListBoxOption, "Item 1").Node, ui.FocusedNode);
    }
}
