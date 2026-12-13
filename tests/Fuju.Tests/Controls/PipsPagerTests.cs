using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The pips pager's previous and next buttons, which show "on pointer over".</summary>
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
}
