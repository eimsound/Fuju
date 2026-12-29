using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Tooltips: WinUI's delays, placement, keyboard tooltips and dismissal.</summary>
[TestClass]
public sealed class ToolTipTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static Harness Open(out StackLayout a, out StackLayout b)
    {
        StackLayout first = null!, second = null!;
        Harness ui = Harness.Open(() => Column(Spacer().Height(100),
            first = Button("A", () => { }).ToolTip("Tip A"),
            second = Button("B", () => { }).ToolTip("Tip B")), 400, 300);
        a = first;
        b = second;
        return ui;
    }

    private static void Hover(Harness ui, Node node)
    {
        Point p = UITest.CenterOf(node);
        ui.Window.Move(p.X, p.Y);
    }

    [TestMethod]
    public void ThePointerOpensItAfterTwiceTheHoverTimeAboveThePointer()
    {
        using Harness ui = Open(out StackLayout a, out _);
        Hover(ui, a);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups, "not before 800 ms");
        ui.Window.Wait(TimeSpan.FromMilliseconds(250));
        ui.Pump();
        TestPopup tip = ui.Window.Popups[0];
        Point p = UITest.CenterOf(a);
        Assert.AreEqual(new Rect(p.X - 20, p.Y - 20, 40, 40), tip.Request.Anchor);
        Assert.AreEqual(PopupSide.Above, tip.Request.Side);
        Assert.AreEqual(PopupAlignment.Center, tip.Request.Alignment);
        Assert.IsFalse(ui.Host.OpenPopupHosts[0].PopupNode!.Options.TakesKeyboard);
        Assert.IsTrue(ToolTipBehaviour.Of(a)!.IsOpen);

        // Leaving the owner closes it.
        ui.Window.Move(390, 290);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void AnotherToolTipReplacesTheOneTheNodeHadWithItsPlacement()
    {
        StackLayout owner = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(100),
            owner = FluentUI.IconButton(Glyphs.Close, "First", () => { }).ToolTip("Second", FlyoutPlacement.End)), 400, 300);
        Hover(ui, owner);
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        Assert.AreEqual("Second", ControlTestSupport.Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content);
        Assert.AreEqual(PopupSide.Right, ui.Window.Popups[0].Request.Side);

        owner.ToolTip("Third");
        ui.Pump();
        Assert.IsFalse(ToolTipBehaviour.Of(owner)!.IsOpen, "an open one closes");
        ui.Window.Move(390, 290);
        ui.Pump();
        ui.Window.Wait(TimeSpan.FromMilliseconds(500));
        Hover(ui, owner);
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual("Third", ControlTestSupport.Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content);
        Assert.AreEqual(PopupSide.Above, ui.Window.Popups[0].Request.Side);
    }

    [TestMethod]
    public void AToolTipsTextFollowsStateWhileItShowsAndItsContentsNameDescribesTheOwner()
    {
        var saved = new Signal<bool>(false);
        StackLayout a = null!, b = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(100),
            a = Button("Save", () => { }).ToolTip(Slot(() => saved.Value ? "Saved" : "Not saved")),
            b = Button("Chart", () => { }).ToolTip(Slot(() => Icon(Glyphs.Checkmark), "All good"))), 400, 300);
        Hover(ui, a);
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        saved.Value = true;
        ui.Pump();
        Assert.AreEqual("Saved", ControlTestSupport.Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content);
        Hover(ui, b);
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        Assert.AreEqual("All good", ControlTestSupport.Semantics(ui, b).Description);
    }

    [TestMethod]
    public void AToolTipWithAPlacementOpensOnThatSideOfItsOwnerNotOfThePointer()
    {
        StackLayout owner = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(100), owner = Button("A", () => { }).Width(80).ToolTip("Tip", FlyoutPlacement.End)), 400, 300);
        Hover(ui, owner);
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        TestPopup tip = ui.Window.Popups[0];
        Rect bounds = owner.BoundsInWindow;
        Assert.AreEqual(PopupSide.Right, tip.Request.Side);
        Assert.AreEqual(new Rect(bounds.X - 20, bounds.Y, bounds.Width + 40, bounds.Height), tip.Request.Anchor);
    }

    [TestMethod]
    public void AFingerHeldOnTheOwnerShowsItClearOfTheFingerUntilItLifts()
    {
        int clicks = 0;
        StackLayout a = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(100), a = Button("A", () => clicks++).ToolTip("Tip A")), 400, 300);
        Point p = UITest.CenterOf(a);

        // A tap shows nothing.
        ui.Window.TouchDown(p);
        ui.Window.TouchUp(p);
        ui.Window.Wait(TimeSpan.FromMilliseconds(1000));
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);
        Assert.AreEqual(1, clicks);

        // A hold shows it after the long-press time, above the finger and clear of it, and lifting closes it.
        ui.Window.TouchDown(p);
        TimeSpan down = ui.Window.Now;
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        ui.Pump();
        Assert.IsTrue(ui.Window.Now - down < TimeSpan.FromMilliseconds(500));
        Assert.IsEmpty(ui.Window.Popups, "not before 500 ms");
        ui.Window.Wait(TimeSpan.FromMilliseconds(250));
        ui.Pump();
        TestPopup tip = ui.Window.Popups[0];
        Assert.AreEqual(new Rect(p.X - 44, p.Y - 44, 88, 88), tip.Request.Anchor);
        ui.Window.TouchUp(p);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups);
        Assert.AreEqual(2, clicks, "lifting still clicks, as WinUI's tap after a hold does");
    }

    [TestMethod]
    public void MovingToAnotherOwnerSoonAfterReopensSoonerAndOnlyOneIsOpen()
    {
        using Harness ui = Open(out StackLayout a, out StackLayout b);
        Hover(ui, a);
        ui.Window.Wait(TimeSpan.FromMilliseconds(900));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Hover(ui, b);
        ui.Pump();
        Assert.IsEmpty(ui.Window.Popups, "leaving A closed its tooltip");
        ui.Window.Wait(TimeSpan.FromMilliseconds(450));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups, "reshow: once the hover time");
        Assert.IsTrue(ToolTipBehaviour.Of(b)!.IsOpen);
        Assert.IsFalse(ToolTipBehaviour.Of(a)!.IsOpen);
    }

    [TestMethod]
    public void KeyboardFocusOpensItAboveTheOwnerAndLosingFocusClosesIt()
    {
        using Harness ui = Open(out StackLayout a, out _);
        ui.Window.Tab();
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        TestPopup tip = ui.Window.Popups[0];
        Assert.AreEqual(PopupSide.Above, tip.Placement.Side);
        ui.Window.Tab();
        ui.Pump();
        Assert.IsFalse(ToolTipBehaviour.Of(a)!.IsOpen);
    }

    [TestMethod]
    public void AKeyboardTooltipIsAnchoredWhereItsOwnerIsShownInsideAScalingContainer()
    {
        StackLayout a = null!;
        using Harness ui = Harness.Open(() => Column(Spacer().Height(100),
            Viewbox(a = Button("A", () => { }).ToolTip("Tip A")).Width(120).Height(60)), 400, 300);
        ui.Window.Tab();
        ui.Window.Wait(TimeSpan.FromMilliseconds(850));
        ui.Pump();
        Rect owner = UITest.BoundsOf(a);
        Assert.AreEqual(new Rect(owner.X - 12, owner.Y - 12, owner.Width + 24, owner.Height + 24), ui.Window.Popups[0].Request.Anchor);
    }
}
