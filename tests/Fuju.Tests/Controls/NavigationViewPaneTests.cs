using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Theming;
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

    /// <summary>The page's frame.</summary>
    private static Rect Page(NavigationViewNode view) => UITest.BoundsOf(view.ContentHost);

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
            Assert.AreEqual(NavigationViewStyles.ExpandedPaneWidth, view.PaneHost.Bounds.Width, "the pane opens over the page");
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
        Assert.AreEqual(new Rect(0, 0, 680, 400), UITest.BoundsOf(view.ContentHost), "the pane at the right, 320 wide");

        Node grip = view.PaneResizeGrip!;
        Assert.AreEqual(new Rect(673, 0, 9, 400), UITest.BoundsOf(grip), "the grip over the pane's edge: 2 px of the pane, 7 px of the page");
        Point c = UITest.CenterOf(grip);
        ui.Drag(grip, new Point(c.X - 50, c.Y));
        Assert.AreEqual(370, view.OpenPaneLength, "leftwards widens the pane in right-to-left layout");
        Assert.AreEqual(630, UITest.BoundsOf(view.ContentHost).Width);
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
        Assert.AreEqual(NavigationViewStyles.CompactPaneWidth, 1000 - UITest.BoundsOf(view.ContentHost).Width);
        view.OpenPaneLength = 300;
        view.TogglePane();
        ui.RunAnimations();
        Assert.AreEqual(700, UITest.BoundsOf(view.ContentHost).Width, "it opens to the length set while it was closed");
    }

    [TestMethod]
    public void ThePaneOpensAsASplitViewsDoesAndDimsThePageWhenAsked()
    {
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = View(NavigationPaneMode.LeftCompact), new Size(1000, 400));
        Assert.IsFalse(view.DimContentInOverlay, "as WinUI's on a desktop");
        Assert.AreEqual(NavigationViewDisplayMode.Compact, view.DisplayMode);
        bool IsDimmed()
        {
            Color smoke = ui.Host.PaintEnvironment.Theme.Get(SplitViewStyles.Scrim);
            foreach (Quad quad in ui.Scene.Quads)
            {
                if (quad.Background == smoke)
                    return true;
            }

            return false;
        }

        view.TogglePane();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
        Assert.IsLessThan(NavigationViewStyles.ExpandedPaneWidth, view.PaneHost.Size.Width);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(70));
        Assert.AreEqual(NavigationViewStyles.ExpandedPaneWidth, view.PaneHost.Size.Width, "in a split view's 350 ms");
        Assert.AreEqual(NavigationViewStyles.CompactPaneWidth, Page(view).X, "over the page");
        Assert.IsFalse(IsDimmed());
        view.DimContentInOverlay = true;
        ui.RunUntilIdle();
        Assert.IsTrue(IsDimmed());

        ui.FindAccessible(SemanticRole.ListBoxOption, "Music").Node!.Focus();
        ui.Press(Key.Escape);
        ui.RunAnimations();
        Assert.IsFalse(view.IsPaneOpen);
        Assert.AreEqual(ui.FindAccessible(SemanticRole.Button).Node, ui.FocusedNode, "focus is back on the button that opens it");
    }

    [TestMethod]
    public void WhetherThePaneBesideThePageIsOpenIsTheApplicationsAndOneOverItIsNotWritten()
    {
        var open = new Signal<bool>(false);
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = View(NavigationPaneMode.Auto).PaneOpen(() => open.Value, v => open.Value = v), new Size(1200, 400));
        Assert.IsFalse(view.IsPaneOpen);
        view.TogglePane();
        Assert.IsTrue(open.Value);
        ui.Window.Resize(new Size(500, 400), 1);
        ui.RunUntilIdle();
        Assert.AreEqual(NavigationViewDisplayMode.Minimal, view.DisplayMode);
        Assert.IsFalse(view.IsPaneOpen);
        view.TogglePane();
        view.TogglePane();
        Assert.IsTrue(open.Value);
        ui.Window.Resize(new Size(1200, 400), 1);
        ui.RunUntilIdle();
        Assert.IsTrue(view.IsPaneOpen);
        open.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(view.IsPaneOpen);
    }
}
