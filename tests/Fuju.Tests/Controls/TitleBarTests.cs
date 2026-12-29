using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TitleBarTests
{
    private static UITest Mount(Func<Node> bar, float width = 800) =>
        UITest.Mount(new Window("App", new Size(width, 300), () => Column(bar(), Text("Page").Grow()).AlignItems(Align.Stretch)) { TitleBar = TitleBarStyle.Custom });

    [TestMethod]
    public void CaptionButtonsOfAnApplicationsOwnBarActOnTheWindowAndGiveWayToTheSystems()
    {
        CaptionButtonsNode buttons = null!;
        using UITest ui = Mount(() => Row(Text("App").Grow().WindowDrag(), buttons = CaptionButtons()).AlignItems(Align.Stretch).Height(56));
        Assert.AreEqual(new Rect(800 - (3 * 46), 0, 46, 56), UITest.BoundsOf(buttons.MinimizeButton), "as tall as the bar");
        Assert.AreEqual(FrameHit.MaximizeButton, ui.Host.HitTestFrame(UITest.CenterOf(buttons.MaximizeButton)));
        Assert.AreEqual(FrameHit.CloseButton, ui.Host.HitTestFrame(UITest.CenterOf(buttons.CloseButton)));

        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Maximize"), SemanticAction.Click));
        ui.RunUntilIdle();
        Assert.AreEqual(WindowState.Maximized, ui.Host.AppWindow.State);
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Restore"), SemanticAction.Click));
        ui.RunUntilIdle();
        Assert.AreEqual(WindowState.Normal, ui.Host.AppWindow.State);

        ui.Window.SystemTitleBarControls = new Rect(8, 6, 70, 16);
        ui.Window.Events.OnResize(new Size(800, 300), 1);
        ui.RunUntilIdle();
        Assert.IsFalse(buttons.IsVisible);
        Assert.AreEqual(0, ui.FindAllAccessible(SemanticRole.Button).Count);
    }

    [TestMethod]
    public void StretchedContentTakesTheRoomOfAHiddenTitleUpToItsGreatestWidthInTheMiddle()
    {
        var narrow = new Signal<bool>(false);
        Node search = null!;
        using UITest ui = Mount(() => TitleBar("Application", icon: Glyphs.Search,
                content: search = Stack().Height(32).MaxWidth(() => narrow.Value ? float.PositiveInfinity : 300))
            .ContentAlignment(Align.Stretch).IconVisible(() => !narrow.Value).TitleVisible(() => !narrow.Value));
        Rect title = UITest.BoundsOf(ui.FindByText("Application"));
        Rect box = UITest.BoundsOf(search);
        float end = 800 - (3 * 46) - 4;
        Assert.AreEqual(300, box.Width, 0.5f);
        Assert.AreEqual((title.Right + end) / 2, box.X + (box.Width / 2), 1f);

        narrow.Value = true;
        ui.RunUntilIdle();
        box = UITest.BoundsOf(search);
        Assert.AreEqual(12 + 16, box.X, 0.5f, "from the bar's start, clear of a strip to drag");
        Assert.AreEqual(end - 16, box.Right, 0.5f);
    }

    [TestMethod]
    public void TheLeftHeaderSitsBeforeTheIconAndTheTextsFollowState()
    {
        var file = new Signal<string>("a.txt");
        Node header = null!, icon = null!;
        TitleBarNode bar = null!;
        using UITest ui = Mount(() => bar = TitleBar("Editor", Slot(() => file.Value), icon: icon = Icon(Glyphs.Search),
            onBack: () => { }, leftHeader: header = Stack().Width(60).Height(24)));
        Assert.AreEqual(TitleBarStyles.ExtendedHeight, bar.Size.Height);
        Assert.IsTrue(UITest.BoundsOf(bar.BackButton!).Right <= UITest.BoundsOf(header).X);
        Assert.IsTrue(UITest.BoundsOf(header).Right < UITest.BoundsOf(icon).X);
        file.Value = "b.txt";
        ui.RunUntilIdle();
        ui.FindByText("b.txt");
    }

    [TestMethod]
    public void ASubtitleThatAppearsMakesTheBarTallAndAnEmptyOneTakesNoRoom()
    {
        var status = new Signal<string>("");
        TitleBarNode bar = null!;
        using UITest ui = Mount(() => bar = TitleBar("Editor", Slot(() => status.Value)));
        Assert.AreEqual(TitleBarStyles.CompactHeight, bar.Size.Height);
        status.Value = "Unsaved";
        ui.RunUntilIdle();
        Assert.AreEqual(TitleBarStyles.ExtendedHeight, bar.Size.Height);
        Assert.AreEqual(TitleBarStyles.ExtendedHeight, bar.CaptionButtons.CloseButton.Size.Height);
        Assert.IsTrue(ui.FindByText("Unsaved").IsVisible);
        status.Value = "";
        ui.RunUntilIdle();
        Assert.AreEqual(TitleBarStyles.CompactHeight, bar.Size.Height);
        bar.Height(56);
        ui.RunUntilIdle();
        Assert.AreEqual(56, bar.CaptionButtons.CloseButton.Size.Height, "the buttons are as tall as a bar of another height");
    }
}
