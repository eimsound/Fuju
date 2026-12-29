using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SelectorBarTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, SelectorBarNode Bar, Signal<int> Selected) Open(
        Func<bool>? thirdEnabled = null,
        LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        var selected = new Signal<int>(0);
        SelectorBarNode bar = null!;
        Harness ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            bar = SelectorBar(() => selected.Value, i => selected.Value = i,
                SelectorBarItem("Recent", Glyphs.Clock),
                SelectorBarItem("Shared"),
                SelectorBarItem("Favorites", isEnabled: thirdEnabled)),
            Button("After", () => { })).Direction(direction), width: 500, height: 200);
        return (ui, bar, selected);
    }

    private static Quad IndicatorQuad(Harness ui, SelectorBarNode bar)
    {
        Color accent = ui.Host.PaintEnvironment.Theme.Get(SelectorBarStyles.SelectionIndicator);
        float s = ui.Host.Scale;
        float expectedHeight = SelectorBarStyles.IndicatorHeight * s;
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Background == accent && MathF.Abs(q.Bounds.Height - expectedHeight) < 0.5f && q.Bounds.Top >= bar.Position.Y * s)
                return q;
        }

        throw new AssertFailedException("No selection indicator quad found.");
    }

    [TestMethod]
    public void ClickingSelectsItemAndAnimatesBottomIndicator()
    {
        var (ui, bar, selected) = Open();
        using (ui)
        {
            Assert.AreEqual(0, bar.SelectedIndex);
            Quad firstPill = IndicatorQuad(ui, bar);

            ui.Window.Click(bar.ItemButtons[1]);
            Step(ui, 4);
            Quad midPill = IndicatorQuad(ui, bar);
            Assert.IsGreaterThan(firstPill.Bounds.X, midPill.Bounds.X, "Indicator slides rightward mid-animation.");

            Finish(ui);
            Assert.AreEqual(1, selected.Value);
            Quad secondPill = IndicatorQuad(ui, bar);
            float scale = ui.Host.Scale;
            float expectedCenter = (Origin(bar.ItemButtons[1]).X + (bar.ItemButtons[1].Size.Width / 2f)) * scale;
            Assert.AreEqual(expectedCenter, secondPill.Bounds.X + (secondPill.Bounds.Width / 2f), 1.5f);
        }
    }

    [TestMethod]
    public void KeyboardArrowsHomeEndControlMoveAndDisabledSkipping()
    {
        var thirdEnabled = new Signal<bool>(false);
        var (ui, bar, selected) = Open(() => thirdEnabled.Value);
        using (ui)
        {
            ui.Window.Tab();
            Assert.AreEqual("Before", Find<TextNode>(ui.Host.FocusedNode!).Content, "First tab stop before bar.");

            ui.Window.Tab();
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode, "Single tab stop enters selected item.");

            // As in WinUI's SelectorBar, Shift changes nothing.
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Shift);
            Assert.AreSame(bar.ItemButtons[1], ui.Host.FocusedNode);
            Assert.AreEqual(1, selected.Value);

            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreSame(bar.ItemButtons[1], ui.Host.FocusedNode, "Disabled third item is skipped.");
            Assert.AreEqual(1, selected.Value);

            // Control + ArrowLeft moves focus without changing selection.
            PressKey(ui, NamedKey.ArrowLeft, KeyModifiers.Control);
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode);
            Assert.AreEqual(1, selected.Value);

            thirdEnabled.Value = true;
            ui.Settle();
            PressKey(ui, NamedKey.End);
            Assert.AreSame(bar.ItemButtons[2], ui.Host.FocusedNode);
            Assert.AreEqual(2, selected.Value);

            PressKey(ui, NamedKey.Home);
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode);
            Assert.AreEqual(0, selected.Value);

            ui.Window.Tab();
            Assert.AreEqual("After", Find<TextNode>(ui.Host.FocusedNode!).Content, "Tab leaves the bar in one stop.");
        }
    }

    [TestMethod]
    public void TheIndicatorEndsUnderItsItemWhenTheItemsMoveDuringTheSlide()
    {
        var word = new Signal<string>("One");
        var selected = new Signal<int>(0);
        SelectorBarNode bar = null!;
        using Harness ui = Harness.Open(() => Column(bar = SelectorBar(() => selected.Value, i => selected.Value = i,
            SelectorBarItem(Slot(() => word.Value)), SelectorBarItem("Two"), SelectorBarItem("Three"))), width: 500, height: 100);
        selected.Value = 2;
        Step(ui, 5);
        word.Value = "Considerably longer";
        Finish(ui);
        Node item = bar.ItemButtons[2];
        Rect pill = IndicatorQuad(ui, bar).Bounds;
        Assert.AreEqual(Origin(item).X + (item.Size.Width / 2), pill.X + (pill.Width / 2), 0.5f);
    }

    [TestMethod]
    public void ANegativeIndexSelectsNothingAndTabStillEnters()
    {
        var (ui, bar, selected) = Open();
        using (ui)
        {
            selected.Value = -1;
            Finish(ui);
            Assert.AreEqual(-1, bar.SelectedIndex);
            Assert.ThrowsExactly<AssertFailedException>(() => IndicatorQuad(ui, bar));
            Assert.AreEqual(0, ui.FindAllAccessible(SemanticRole.Tab).Count(e => e.Selected == true));
            ui.Window.Tab();
            ui.Window.Tab();
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode);
            selected.Value = 99;
            Finish(ui);
            Assert.AreEqual(2, bar.SelectedIndex, "past the end is the last one");
        }
    }

    [TestMethod]
    [DataRow(LayoutDirection.LeftToRight)]
    [DataRow(LayoutDirection.RightToLeft)]
    public void ItemsThatDoNotFitScrollAndTheSelectedOneIsBroughtIntoView(LayoutDirection direction)
    {
        var selected = new Signal<int>(6);
        SelectorBarNode bar = null!;
        using Harness ui = Harness.Open(() => Column(
            bar = SelectorBar(() => selected.Value, i => selected.Value = i, [.. Enumerable.Range(0, 12).Select(i => SelectorBarItem("Section " + i))]))
            .Direction(direction), width: 300, height: 100);
        Finish(ui);

        void IsInView(int index)
        {
            Node item = bar.ItemButtons[index];
            float x = Origin(item).X;
            Assert.IsTrue(x >= 0 && x + item.Size.Width <= 300, $"item {index} is at {x}");
        }

        Assert.AreEqual(300, bar.Size.Width);
        IsInView(6);
        selected.Value = 1;
        Finish(ui);
        IsInView(1);
        ui.Window.Tab();
        PressKey(ui, NamedKey.End);
        IsInView(11);
        PressKey(ui, NamedKey.Home);
        IsInView(0);
        Assert.AreEqual(direction == LayoutDirection.LeftToRight ? 0 : 300 - bar.ItemButtons[0].Size.Width, Origin(bar.ItemButtons[0]).X);
        Assert.IsEmpty(ui.FindAllAccessible(SemanticRole.ScrollView), "the tabs are the tab list's own");
    }

    [TestMethod]
    public void AKeyedBarFollowsItsListAndKeepsFocusWhenAValueIsReplaced()
    {
        var items = new StateList<(string Key, string Title)> { ("a", "Alpha"), ("b", "Beta"), ("c", "Gamma") };
        var selected = new Signal<string?>("b");
        int hooked = 0;
        SelectorBarNode bar = null!;
        using Harness ui = Harness.Open(() => Column(bar = SelectorBar(() => items, i => i.Key,
            i => SelectorBarItem(i.Title, Glyphs.Clock).ItemContainer(c => { hooked++; c.TestId("item-" + i.Key); }),
            () => selected.Value, k => selected.Value = k)), width: 500, height: 100);
        Assert.AreEqual(1, bar.SelectedIndex);
        ui.Window.Tab();
        Node beta = bar.ItemButtons[1];
        Assert.AreSame(beta, ui.Host.FocusedNode);

        items[1] = ("b", "Renamed");
        items.Insert(0, ("z", "First"));
        Finish(ui);
        Assert.AreSame(beta, bar.ItemButtons[2]);
        Assert.AreSame(beta, ui.Host.FocusedNode);
        Assert.AreEqual("Renamed", Find<TextNode>(beta).Content);
        Assert.AreEqual(2, bar.SelectedIndex);
        Assert.AreEqual("Renamed", ui.FindAccessible(SemanticRole.Tab, "Renamed").Name);
        Assert.AreEqual(4, hooked, "once per item");

        PressKey(ui, NamedKey.Home);
        Assert.AreEqual("z", selected.Value);
        items.RemoveAt(0);
        Finish(ui);
        Assert.AreEqual(-1, bar.SelectedIndex);
    }

    [TestMethod]
    public void AnItemTakesAnyContentAndItsContainerIsTheButton()
    {
        var word = new Signal<string>("One");
        SelectorBarNode bar = null!;
        using Harness ui = Harness.Open(() => Column(bar = SelectorBar(
            SelectorBarItem(Slot(() => word.Value)),
            SelectorBarItem(Slot(() => Icon(Glyphs.Clock), "Recent")).ItemContainer(c => c.Enabled(false)),
            SelectorBarItem("", Glyphs.Clock).ItemContainer(c => c.AccessibleName("Alone")))), width: 500, height: 100);
        word.Value = "Uno";
        Finish(ui);
        ui.FindAccessible(SemanticRole.Tab, "Uno");
        ui.FindAccessible(SemanticRole.Tab, "Recent");
        ui.FindAccessible(SemanticRole.Tab, "Alone");
        Assert.AreEqual(12 + 16 + 12, bar.ItemButtons[2].Size.Width, "an icon alone has no gap beside it");
        ui.Window.Tab();
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreSame(bar.ItemButtons[2], ui.Host.FocusedNode, "the one disabled through its container is skipped");
    }

    [TestMethod]
    public void ItsTextAlignsWithTheTextBesideIt()
    {
        TextNode beside = null!;
        SelectorBarNode bar = null!;
        using Harness ui = Harness.Open(() => Row(beside = Text("View"), bar = SelectorBar(SelectorBarItem("List"), SelectorBarItem("Grid")))
            .AlignItems(Align.Baseline), width: 500, height: 100);
        Assert.AreEqual(Origin(Find<TextNode>(bar)).Y, Origin(beside).Y);
    }
}
