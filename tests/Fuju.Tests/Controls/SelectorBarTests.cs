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

            // Wait: Before button is first tab stop; press Tab once more to enter SelectorBar.
            ui.Window.Tab();
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode, "Single tab stop enters selected item.");

            PressKey(ui, NamedKey.ArrowRight);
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
    public void RightToLeftMirrorsLayoutAndArrowKeys()
    {
        var (ui, bar, selected) = Open(direction: LayoutDirection.RightToLeft);
        using (ui)
        {
            Assert.IsGreaterThan(bar.ItemButtons[1].Position.X, bar.ItemButtons[0].Position.X, "First item sits on the right in RTL.");

            ui.Window.Tab();
            ui.Window.Tab();
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode);

            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreSame(bar.ItemButtons[1], ui.Host.FocusedNode);
            Assert.AreEqual(1, selected.Value);

            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreSame(bar.ItemButtons[0], ui.Host.FocusedNode);
            Assert.AreEqual(0, selected.Value);
        }
    }

    [TestMethod]
    public void AccessibilityExposesTabListAndTabsAndThemesResolveTokens()
    {
        var (ui, bar, _) = Open();
        using (ui)
        {
            SemanticTree tree = ui.Host.Semantics!;
            tree.Activate();
            ui.Settle();

            SemanticRecord tabList = FindRole(tree.Root!, SemanticRole.TabList)!;
            Assert.IsNotNull(tabList);
            Assert.AreEqual(3, tabList.ChildCount);
            Assert.AreEqual(SemanticRole.Tab, tabList.Children[0].Properties.Role);
            Assert.AreEqual(SemanticProperties.True, tabList.Children[0].Properties.Selected);
            Assert.AreEqual(SemanticProperties.False, tabList.Children[1].Properties.Selected);

            // Light, dark, and high-contrast token verification.
            AssertColor(Light(SelectorBarStyles.SelectionIndicator), IndicatorQuad(ui, bar).Background);

            AppTheme.Mode = ThemeMode.Dark;
            ui.Settle();
            AssertColor(Dark(SelectorBarStyles.SelectionIndicator), IndicatorQuad(ui, bar).Background);

            AppTheme.Mode = ThemeMode.HighContrast;
            ui.Settle();
            HighContrastColors hc = ui.Host.Theme.HighContrastColors;
            AssertColor(hc.Highlight, IndicatorQuad(ui, bar).Background);
        }
    }

    [TestMethod]
    public void RetainedPaintMatchesFullRepaintAndSteadyFramesAllocateNothing()
    {
        var (ui, bar, selected) = Open();
        using (ui)
        {
            AssertSameAsFullRepaint(ui, "initial selector bar");

            selected.Value = 2;
            Finish(ui);
            AssertSameAsFullRepaint(ui, "after selection change");

            Point hover = UITest.CenterOf(bar.ItemButtons[0]);
            ui.Window.Move(hover.X, hover.Y);
            Finish(ui);
            ui.Window.Move(490, 190);
            Finish(ui);

            long hoverAllocs = Allocations(() =>
            {
                ui.Window.Move(hover.X, hover.Y);
                Finish(ui);
                ui.Window.Move(490, 190);
                Finish(ui);
            });
            Assert.AreEqual(0, hoverAllocs);

            long idleAllocs = Allocations(() =>
            {
                ui.Window.RequestFrame();
                ui.Window.Frame();
            });
            Assert.AreEqual(0, idleAllocs);
        }
    }

    private static SemanticRecord? FindRole(SemanticRecord root, SemanticRole role)
    {
        if (root.Properties.Role == role)
            return root;
        for (int i = 0; i < root.ChildCount; i++)
        {
            if (FindRole(root.Children[i], role) is { } found)
                return found;
        }

        return null;
    }
}
