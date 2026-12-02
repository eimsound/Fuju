using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// The overlay controls driven as an application's tests drive them, through <see cref="UITest"/> (menus and dialogs
/// found by their text and clicked), and the cases between controls and the popup contract.
/// </summary>
[TestClass]
public sealed class OverlayUITests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void AMenuItemIsFoundByItsTextAndClicked()
    {
        int copies = 0;
        using UITest ui = UITest.Mount(() => Column(Button("Edit").MenuFlyout(MenuFlyoutItem("Copy", () => copies++), MenuFlyoutItem("Paste", () => { }))));
        ui.Click(ui.FindByText("Edit"));
        ui.Click(ui.FindByText("Copy"));
        Assert.AreEqual(1, copies);
        Assert.IsEmpty(ui.FindAllContainingText("Paste"), "the menu closed");
    }

    [TestMethod]
    public void ADialogsButtonIsFoundByItsTextAndClicked()
    {
        var results = new List<ContentDialogResult>();
        using UITest ui = UITest.Mount(() => Column(Button("Ask", async () => results.Add(await Dialog.Show(new ContentDialog
        {
            Title = "Delete?", PrimaryButtonText = "Delete", CloseButtonText = "Keep",
        })))));
        ui.Click(ui.FindByText("Ask"));
        ui.FindByText("Delete?");
        ui.Click(ui.FindByText("Delete"));
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { ContentDialogResult.Primary }, results);
    }

    [TestMethod]
    public void APressInAFlyoutsMarginDismissesItAndTheNextClickInTheWindowWorks()
    {
        StackLayout button = null!, other = null!;
        int otherClicks = 0;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(150), button = Button("Open").Flyout(() => Text("Hi")),
            other = Button("Other", () => otherClicks++)));
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];

        // A press in the margin: the platform delivers it, and nothing else, to the popup.
        popup.Down(new Point(2, 2));
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups, "a press in the margin dismisses as a press outside does");
        ui.Window.Click(other);
        ui.Pump();
        Assert.AreEqual(1, otherClicks, "the press whose release went with the popup leaves nothing swallowed");
    }

    [TestMethod]
    public void KeyedTabsShowTheSelectedTabsContentAtOnce()
    {
        var items = new StateList<string> { "A", "B" };
        using Harness ui = Harness.Open(() => TabView(() => items, s => s, s => TabViewItem(s, () => Text("Content " + s)), () => "B", _ => { }));
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "Content B"));
    }

    [TestMethod]
    public void AMenuTallerThanTheScreenIsShrunkToItAndScrolls()
    {
        var entries = new MenuEntry[60];
        for (int i = 0; i < entries.Length; i++)
            entries[i] = MenuFlyoutItem("Item " + i, () => { });
        StackLayout button = null!;
        using Harness ui = Harness.Open(() => Column(button = Button("Menu").MenuFlyout(entries)), 400, 300,
            configure: p => p.Screens.Add(new TestScreen(new Rect(0, 0, 800, 600), new Rect(0, 0, 800, 600), 1)));
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        Assert.IsLessThanOrEqualTo(600f, popup.Placement.Bounds.Height, "shrunk to the work area");
        WindowHost menu = ui.Host.OpenPopupHosts[0];
        ScrollViewNode scroll = (ScrollViewNode)menu.Root!.Children[0];
        Assert.IsGreaterThan(0f, scroll.MaxScrollOffset.Y, "and it scrolls");
        var level = (MenuLevel)menu.Root.InteractionState!.Semantics!;
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Pump();
        Assert.AreEqual(level.Items[^1], menu.FocusedNode);
        Assert.IsGreaterThan(0f, scroll.ScrollOffset.Y, "the focused last item is scrolled into view");
    }
}
