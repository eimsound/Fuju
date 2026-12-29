using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TabViewTests
{
    private sealed class Model : Observable
    {
        public int Selected { get => Get(ref field); set => Set(ref field, value); }

        public int Closed { get; set; } = -1;
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, TabViewNode Tabs, Model Model) Open(int count = 3, float width = 600, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        var model = new Model();
        TabViewNode tabs = null!;
        var items = new TabViewItem[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            items[i] = TabViewItem("Tab " + i, () => Text("Content " + index), () => model.Closed = index);
        }

        Harness ui = Harness.Open(() => Column(Button("Before", () => { }), tabs = TabView(() => model.Selected, i => model.Selected = i, items).Height(200)).Direction(direction),
            width: width, height: 300);
        return (ui, tabs, model);
    }

    [TestMethod]
    public void ArrowsMoveFocusOnlyEnterSelectsAndTheStripIsOneTabStop()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            ui.Window.Tab();
            ui.Window.Tab();
            Assert.AreEqual(tabs.Headers[0], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Shift);
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Control);
            Assert.AreEqual(tabs.Headers[0], ui.Host.FocusedNode, "an arrow with a modifier is not the strip's");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(tabs.Headers[1], ui.Host.FocusedNode);
            Assert.AreEqual(0, model.Selected, "selection does not follow focus");
            ui.Window.Press(Key.Enter);
            Assert.AreEqual(1, model.Selected);
            PressKey(ui, NamedKey.End);
            Assert.AreEqual(tabs.Headers[2], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(tabs.Headers[0], ui.Host.FocusedNode, "wraps");
            ui.Window.Press(Key.Space);
            Assert.AreEqual(0, model.Selected);
        }
    }

    [TestMethod]
    public void ControlTabCyclesTheSelectionAndControlF4AsksToClose()
    {
        var (ui, tabs, model) = Open();
        using (ui)
        {
            tabs.Headers[0].Focus();
            ui.Window.Press(Key.Tab, KeyModifiers.Control);
            Assert.AreEqual(1, model.Selected);
            ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.AreEqual(2, model.Selected, "wraps backwards");
            ui.Window.Press(Key.FromNamed(NamedKey.F4), KeyModifiers.Control);
            Assert.AreEqual(2, model.Closed);
            Finish(ui);

            Node close = Find<StackLayout>(tabs.Headers[1], n => !ReferenceEquals(n, tabs.Headers[1]) && n.InteractionState?.Click is not null);
            Click(ui, close);
            Assert.AreEqual(1, model.Closed, "the close button asks to close its tab");
            Assert.AreEqual(2, model.Selected, "and does not select it");
        }
    }

    [TestMethod]
    public void TheSelectedTabIsScrolledIntoView()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var (ui, tabs, _) = Open(count: 10, width: 500, direction: direction);
            using (ui)
            {
                tabs.Headers[0].Focus();
                ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
                ui.Pump();
                Assert.AreEqual(tabs.Strip.MaxScrollOffset.X, tabs.Strip.ScrollOffset.X, 0.01f, direction + ": the last tab");
                ui.Window.Press(Key.Tab, KeyModifiers.Control);
                ui.Pump();
                Assert.AreEqual(0, tabs.Strip.ScrollOffset.X, 0.01f, direction + ": the first tab");
            }
        }
    }

    [TestMethod]
    public void TheSlotsAndTheAddButtonShareTheStripWithTheTabs()
    {
        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            var shown = new Signal<bool>(true);
            int added = 0;
            Node before = Stack().Width(60).Height(20), after = Stack().Grow().MinWidth(50).AlignSelf(Align.Stretch);
            TabViewNode tabs = null!;
            using Harness ui = Harness.Open(() => tabs = TabView(TabViewItem("One", () => Text("1")), TabViewItem("Two", () => Text("2")))
                .StripHeader(before).StripFooter(after).OnAddTab(() => added++).AddButtonVisible(() => shown.Value).Direction(direction), 900, 300);
            float Start(Node n) => direction == LayoutDirection.LeftToRight ? n.BoundsInWindow.X : 900 - n.BoundsInWindow.Right;
            float End(Node n) => Start(n) + n.BoundsInWindow.Width;

            Assert.AreEqual(0, Start(before), 0.01f);
            Assert.AreEqual(10, before.BoundsInWindow.Y, 0.01f, "centred in the strip");
            Assert.AreEqual(64, Start(tabs.Headers[0]), 0.01f);
            Assert.AreEqual(240, tabs.Headers[0].BoundsInWindow.Width, 0.01f);
            Assert.AreEqual(End(tabs.Headers[1]) + 3, Start(tabs.AddButton!), 0.01f);
            Assert.IsGreaterThanOrEqualTo(End(tabs.AddButton!), Start(after));
            Assert.AreEqual(900, End(after), 0.01f, "a growing footer takes the rest");
            Assert.AreEqual(40, after.BoundsInWindow.Height, 0.01f);
            ui.Window.Click(tabs.AddButton!);
            Assert.AreEqual(1, added);

            ui.Window.Resize(new Size(400, 300), 1);
            ui.Pump();
            float End400(Node n) => direction == LayoutDirection.LeftToRight ? n.BoundsInWindow.Right : 400 - n.BoundsInWindow.X;
            Assert.AreEqual(50, after.BoundsInWindow.Width, 1f, "never less than its minimum");
            Assert.AreEqual(400, End400(after), 0.01f);
            float shared = tabs.Headers[0].BoundsInWindow.Width;
            shown.Value = false;
            ui.Pump();
            Assert.IsGreaterThan(shared + 10, tabs.Headers[0].BoundsInWindow.Width, "the tabs get a hidden add button's room");
        }
    }

    [TestMethod]
    public void TabsSizedToTheirContentScrollOnceTheyOverflow()
    {
        TabViewItem Tab(string name) => TabViewItem(name, () => Text("Body"));
        TabViewNode tabs = null!;
        using Harness ui = Harness.Open(() => tabs = TabView(Tab("A"), Tab("A much longer header than that"), Tab("B"))
            .TabWidthMode(TabViewWidthMode.SizeToContent), 800, 300);
        ui.Pump();
        Assert.IsGreaterThan(tabs.Headers[0].BoundsInWindow.Width + 50, tabs.Headers[1].BoundsInWindow.Width);
        Assert.IsFalse(tabs.ScrollButtons.Back.IsVisible);
        ui.Window.Resize(new Size(200, 300), 1);
        ui.Pump();
        Assert.IsTrue(tabs.ScrollButtons.Back.IsVisible);
        Assert.IsLessThanOrEqualTo(200f, tabs.ScrollButtons.Forward.BoundsInWindow.Right);
        ui.Window.Resize(new Size(800, 300), 1);
        ui.Pump();
        Assert.IsFalse(tabs.ScrollButtons.Back.IsVisible);
    }

    [TestMethod]
    public void ACloseButtonThatWaitsForThePointerShowsOnTheSelectedTabAndTheOneUnderThePointer()
    {
        var (ui, tabs, _) = Open();
        using (ui)
        {
            tabs.CloseButtonMode(TabViewCloseButtonMode.OnPointerOver);
            ui.Pump();
            bool Shows(int i) => tabs.Headers[i].Children[^1].IsVisible;
            Assert.IsTrue(Shows(0), "selected");
            Assert.IsFalse(Shows(1));
            ui.Window.Move(UITest.CenterOf(tabs.Headers[1]));
            ui.Pump();
            Assert.IsTrue(Shows(1), "under the pointer");
            ui.Window.Move(UITest.CenterOf(tabs.Headers[2]));
            ui.Pump();
            Assert.IsFalse(Shows(1));
        }
    }

    [TestMethod]
    public void TheKeyboardPassesOverTabsDisabledThroughTheirContainers()
    {
        var selected = new Signal<int>(0);
        var second = new Signal<bool>(false);
        TabViewNode tabs = null!;
        using Harness ui = Harness.Open(() => tabs = TabView(() => selected.Value, i => selected.Value = i,
            TabViewItem("One", () => Text("1")).ItemContainer(c => c.Enabled(false)),
            TabViewItem("Two", () => Text("2")).ItemContainer(c => c.Enabled(() => second.Value)),
            TabViewItem("Three", () => Text("3")),
            TabViewItem("Four", () => Text("4"))), 800, 300);
        ui.Window.Tab();
        Assert.AreEqual(tabs.Headers[2], ui.Host.FocusedNode, "the first that takes focus, as the selected one does not");
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreEqual(tabs.Headers[3], ui.Host.FocusedNode);
        PressKey(ui, NamedKey.Home);
        Assert.AreEqual(tabs.Headers[2], ui.Host.FocusedNode);
        ui.Window.Press(Key.Tab, KeyModifiers.Control);
        Assert.AreEqual(2, selected.Value);
        second.Value = true;
        ui.Settle();
        ui.Window.Press(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual(1, selected.Value);
    }

    [TestMethod]
    public void ATextHeaderIsTheTabsTooltipUnlessTheApplicationGivesOne()
    {
        var header = new Signal<string>("Documents");
        TabViewNode tabs = null!;
        using Harness ui = Harness.Open(() => tabs = TabView(
            TabViewItem(Slot(() => header.Value), () => Text("1")),
            TabViewItem("Two", () => Text("2")).ItemContainer(c => c.ToolTip("Own tip")),
            TabViewItem(Slot(() => Text("Rich"), "Rich"), () => Text("3"))), 800, 300);

        string? Tip(int tab)
        {
            Hover(ui, tabs.Headers[tab]);
            ui.Window.Wait(TimeSpan.FromMilliseconds(900));
            ui.Pump();
            string? text = ui.Window.Popups.Count == 0 ? null : Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content;
            ui.Window.Move(790, 290);
            ui.Pump();
            return text;
        }

        Assert.AreEqual("Documents", Tip(0));
        Assert.AreEqual("Own tip", Tip(1));
        Assert.IsNull(Tip(2), "content is no text to show");
        header.Value = "Pictures";
        ui.Settle();
        Assert.AreEqual("Pictures", Tip(0));
        header.Value = "";
        ui.Settle();
        Assert.IsNull(Tip(0), "an empty header opens nothing");
    }

    [TestMethod]
    public void CompactTabsShowOnlyTheirIconsButTheSelectedOneAndKeepTheirNames()
    {
        var selected = new Signal<int>(0);
        using UITest ui = UITest.Mount(() => TabView(() => selected.Value, i => selected.Value = i,
            TabViewItem("Search", () => Text("1"), icon: Glyphs.Search),
            TabViewItem("Settings", () => Text("2"), icon: Glyphs.Add),
            TabViewItem("Plain", () => Text("3"))).TabWidthMode(TabViewWidthMode.Compact), new Size(800, 300));
        TabViewNode tabs = ui.Find<TabViewNode>();
        float width = tabs.Headers[1].BoundsInWindow.Width;
        Assert.AreEqual(8 + 16 + 8, width, 0.01f);
        Assert.IsGreaterThan(width, tabs.Headers[0].BoundsInWindow.Width);
        Assert.IsTrue(tabs.Headers[2].Children[0].IsVisible, "without an icon the header shows");
        ui.Click(ui.FindByRole(Fuju.Accessibility.SemanticRole.Tab, "Settings"));
        ui.RunUntilIdle();
        Assert.AreEqual(8 + 16 + 8, tabs.Headers[0].BoundsInWindow.Width, 0.01f);
        Assert.IsGreaterThan(width, tabs.Headers[1].BoundsInWindow.Width);
    }
}
