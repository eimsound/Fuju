using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class NavigationViewPaneTests
{
    private static NavigationViewNode View(NavigationPaneMode mode)
    {
        var selected = new Signal<string?>("home");
        NavigationEntry[] items = [NavigationViewItem("home", "Home"), NavigationViewItem("music", "Music")];
        return NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"), paneMode: mode);
    }

    /// <summary>The page's frame: the first child in the pane modes.</summary>
    private static Rect Page(NavigationViewNode view) => view.Children[0].Bounds;

    [TestMethod]
    public void WithoutItsToggleButtonThePaneTogglesFromOutsideAndAMinimalPaneHasNoHeaderStrip()
    {
        NavigationViewNode view = null!;
        using (var ui = UITest.Mount(() => view = View(NavigationPaneMode.Left).PaneToggleButtonVisible(false), new Size(800, 400)))
        {
            Assert.AreEqual(0, ui.FindAllAccessible(SemanticRole.Button).Count, "the toggle button is the pane's only button");
            Assert.AreEqual(NavigationViewStyles.ExpandedPaneWidth, Page(view).X);
            view.TogglePane();
            ui.RunAnimations();
            Assert.IsFalse(view.IsPaneOpen);
            Assert.AreEqual(NavigationViewStyles.CompactPaneWidth, Page(view).X);
            view.IsPaneToggleButtonVisible = true;
            ui.RunUntilIdle();
            Assert.AreEqual(1, ui.FindAllAccessible(SemanticRole.Button).Count);
        }

        using (var ui = UITest.Mount(() => view = View(NavigationPaneMode.Auto).PaneToggleButtonVisible(false), new Size(500, 400)))
        {
            Assert.AreEqual(new Rect(0, 0, 500, 400), Page(view), "a minimal pane's header strip holds only the toggle button");
            view.TogglePane();
            ui.RunAnimations();
            Assert.AreEqual(NavigationViewStyles.ExpandedPaneWidth, view.Children[3].Bounds.Width, "the pane opens over the page");
            view.IsPaneToggleButtonVisible = true;
            ui.RunUntilIdle();
            Assert.AreEqual(NavigationViewStyles.MinimalHeaderHeight, Page(view).Y);
        }
    }

    [TestMethod]
    public void TheOpenPaneTakesItsLengthAndItsGripResizesItWithinTheLimitsMirrored()
    {
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = View(NavigationPaneMode.Left).OpenPaneLength(320).PaneResizable(240, 400)
            .Direction(LayoutDirection.RightToLeft), new Size(1000, 400));
        Assert.AreEqual(new Rect(0, 0, 680, 400), UITest.BoundsOf(view.Children[0]), "the pane at the right, 320 wide");

        Node grip = view.PaneResizeGrip!;
        Assert.AreEqual(new Rect(673, 0, 9, 400), UITest.BoundsOf(grip), "the grip over the pane's edge: 2 px of the pane, 7 px of the page");
        Point c = UITest.CenterOf(grip);
        ui.Drag(grip, new Point(c.X - 50, c.Y));
        Assert.AreEqual(370, view.OpenPaneLength, "leftwards widens the pane in right-to-left layout");
        Assert.AreEqual(630, UITest.BoundsOf(view.Children[0]).Width);
        ui.Drag(grip, new Point(c.X + 500, c.Y));
        Assert.AreEqual(240, view.OpenPaneLength, "the minimum");

        Assert.AreEqual(grip, ui.FindAccessible(SemanticRole.Splitter).Node);
        grip.Focus();
        ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        Assert.AreEqual(248, view.OpenPaneLength);
        ui.Press(Key.FromNamed(NamedKey.End));
        Assert.AreEqual(400, view.OpenPaneLength, "the maximum");

        view.TogglePane();
        ui.RunAnimations();
        Assert.IsFalse(grip.IsVisible, "a closed pane has no grip");
        Assert.AreEqual(NavigationViewStyles.CompactPaneWidth, 1000 - UITest.BoundsOf(view.Children[0]).Width);
        view.OpenPaneLength = 300;
        view.TogglePane();
        ui.RunAnimations();
        Assert.AreEqual(700, UITest.BoundsOf(view.Children[0]).Width, "it opens to the length set while it was closed");
    }
}
