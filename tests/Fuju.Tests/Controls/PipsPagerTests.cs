using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The pips pager.</summary>
[TestClass]
public sealed class PipsPagerTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void AFingersTouchShowsTheButtonsUntilFocusLeavesThePager()
    {
        Signal<int> page = new(0);
        PipsPagerNode pager = null!;
        StackLayout other = null!;
        using Harness ui = Harness.Open(() => Column(
            pager = FluentUI.PipsPager(() => 5, () => page.Value, i => page.Value = i),
            Spacer().Height(100),
            other = FluentUI.Button("Other", () => { })), 400, 300);
        Node next = pager.Children[^2];
        Assert.IsFalse(next.IsVisible, "nothing is over the pager");

        // A finger has no hover: its press shows them, and they stay when it lifts, for the next tap.
        Point onPager = UITest.CenterOf(pager);
        ui.Window.TouchDown(onPager);
        ui.Pump();
        Assert.IsTrue(next.IsVisible);
        ui.Window.TouchUp(onPager);
        ui.Pump();
        Assert.IsTrue(next.IsVisible);
        int before = page.Value; // The tap on the pager was on a pip.
        Point onNext = UITest.CenterOf(next);
        ui.Window.TouchDown(onNext);
        ui.Window.TouchUp(onNext);
        ui.Pump();
        Assert.AreEqual(before + 1, page.Value);
        Assert.IsTrue(next.IsVisible, "tapping a button keeps them");

        Point elsewhere = UITest.CenterOf(other);
        ui.Window.TouchDown(elsewhere);
        ui.Window.TouchUp(elsewhere);
        ui.Pump();
        Assert.IsFalse(next.IsVisible, "focus went elsewhere");
    }

    [TestMethod]
    public void AFingerThatGoesOnToPanLeavesNoButtons()
    {
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => ScrollView(Column(
            pager = FluentUI.PipsPager(() => 5, () => 0, _ => { }),
            Spacer().Height(900))).Height(300), 400, 300);
        Node next = pager.Children[^2];
        Point onPager = UITest.CenterOf(pager);
        ui.Window.TouchDown(onPager);
        ui.Pump();
        Assert.IsTrue(next.IsVisible);
        ui.Window.TouchMove(new Point(onPager.X, onPager.Y - 40));
        ui.Window.TouchUp(new Point(onPager.X, onPager.Y - 40));
        ui.Pump();
        Assert.IsFalse(next.IsVisible);
    }

    private static List<Node> Pips(PipsPagerNode pager) =>
        pager.Children.ToArray().Where(c => c.Children.Length == 2 && c.IsVisible).ToList();

    [TestMethod]
    public void ItsSettingsChangeAfterItIsMounted()
    {
        Signal<int> visible = new(5);
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => Column(
            pager = FluentUI.PipsPager(20)
                .MaxVisiblePips(() => visible.Value)
                .NextButtonVisibility(PipsPagerButtonVisibility.Visible)), 400, 300);
        Assert.HasCount(5, Pips(pager));
        float wide = pager.Bounds.Width;

        visible.Value = 3;
        ui.Settle();
        Assert.HasCount(3, Pips(pager));

        pager.Orientation = Orientation.Vertical;
        ui.Settle();
        Assert.IsGreaterThan(pager.Bounds.Width, pager.Bounds.Height);

        pager.Orientation = Orientation.Horizontal;
        pager.SelectedPipSize = new Size(16, 6);
        ui.Settle();
        Assert.AreEqual(22f, Pips(pager)[0].Bounds.Width);
        Assert.IsLessThan(wide, pager.Bounds.Width);
    }

    [TestMethod]
    public void AnUnknownPageCountKeepsAFullWindowAndANextPage()
    {
        Signal<int> page = new(0);
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => Column(
            pager = FluentUI.PipsPager(() => -1, () => page.Value, i => page.Value = i,
                nextButtonVisibility: PipsPagerButtonVisibility.Visible)), 400, 300);
        Assert.HasCount(5, Pips(pager));
        page.Value = 41;
        ui.Settle();
        ui.Window.Click(pager.NextButton);
        ui.Settle();
        Assert.AreEqual(42, page.Value);
    }

    [TestMethod]
    public void WrappingButtonsGoRound()
    {
        Signal<int> page = new(0);
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => Column(
            pager = FluentUI.PipsPager(() => 4, () => page.Value, i => page.Value = i,
                previousButtonVisibility: PipsPagerButtonVisibility.Visible,
                nextButtonVisibility: PipsPagerButtonVisibility.Visible).WrapMode(PipsPagerWrapMode.Wrap)), 400, 300);
        ui.Window.Click(pager.PreviousButton);
        ui.Settle();
        Assert.AreEqual(3, page.Value);
        ui.Window.Click(pager.NextButton);
        ui.Settle();
        Assert.AreEqual(0, page.Value);
    }

    [TestMethod]
    public void ThePipsGlideWhenTheirWindowMoves()
    {
        Signal<int> page = new(4);
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => Column(pager = FluentUI.PipsPager(() => 20, () => page.Value, i => page.Value = i)), 400, 300);
        float rest = Pips(pager)[1].BoundsInWindow.X;

        page.Value = 5;
        ui.Window.Frame();
        Assert.IsGreaterThan(rest, Pips(pager)[1].BoundsInWindow.X, "from where the pip it shows was");
        ui.Settle();
        Assert.AreEqual(rest, Pips(pager)[1].BoundsInWindow.X);
    }

    [TestMethod]
    public void TheArrowsMoveFocusAndEnterTurnsThePage()
    {
        Signal<int> page = new(5);
        PipsPagerNode pager = null!;
        using Harness ui = Harness.Open(() => Column(pager = FluentUI.PipsPager(() => 20, () => page.Value, i => page.Value = i)), 400, 300);
        ui.Window.Press(Key.Tab);
        ui.Pump();
        Assert.IsTrue(Pips(pager)[2].IsFocused, "Tab stops at the selected page, in the middle of the window");

        ui.Window.Press(NamedKey.ArrowRight);
        ui.Window.Press(NamedKey.ArrowDown);
        ui.Window.Press(NamedKey.ArrowRight);
        ui.Pump();
        Assert.IsTrue(Pips(pager)[4].IsFocused, "at the last pip shown, focus stays");
        Assert.AreEqual(5, page.Value, "passing a page does not turn to it");

        ui.Window.Press(Key.Enter);
        ui.Settle();
        Assert.AreEqual(7, page.Value);
        Assert.IsTrue(Pips(pager)[2].IsFocused, "focus is on the same page, whose pip moved to the middle");

        ui.Window.Press(NamedKey.ArrowLeft);
        page.Value = 8;
        ui.Settle();
        Assert.IsTrue(Pips(pager)[0].IsFocused, "page 7 is now the window's first");

        ui.Window.Press(NamedKey.End);
        ui.Settle();
        Assert.AreEqual(19, page.Value);
        Assert.IsTrue(Pips(pager)[4].IsFocused);
    }
}
