using Fuju.Fluent;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>RepeatButton timing and cancellation contracts.</summary>
[TestClass]
public sealed class ButtonFormTests
{
    private sealed class Model : Observable
    {
        public int Count { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestMethod]
    public void ARepeatButtonClicksAtThePressAfterTheDelayAndThenAtEachInterval()
    {
        var model = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = RepeatButton("More", () => model.Count++)).Padding(10));
        Point c = UITest.CenterOf(button);
        ui.Window.Move(c.X, c.Y);
        ui.Window.Down(c.X, c.Y);
        Assert.AreEqual(1, model.Count, "at the press");
        Finish(ui); // The pressed look's 83 ms fade; the delay counts from the press's first frame.
        Assert.IsNotNull(ui.Window.DelayedFrameAt);
        ui.Window.Wait(TimeSpan.FromMilliseconds(380));
        Assert.AreEqual(1, model.Count, "not before 500 ms");
        ui.Window.Wait(TimeSpan.FromMilliseconds(1000));
        // From 500 ms to about 1.4 s, every 33 ms: some 27 repeats (the fake clock's 16 ms frames blur the ends).
        Assert.IsTrue(model.Count is >= 24 and <= 32, "repeats: " + model.Count);

        ui.Window.Move(1000, 1000);
        int held = model.Count;
        ui.Window.Up(1000, 1000);
        Assert.AreEqual(held, model.Count, "the release does not click");
    }

    [TestMethod]
    public void SpaceHeldRepeatsAndEnterClicksOnce()
    {
        var model = new Model();
        using var ui = Harness.Open(() => Column(RepeatButton("More", () => model.Count++)));
        ui.Window.Tab();
        ui.Window.KeyDown(Key.Space);
        Assert.AreEqual(1, model.Count);
        ui.Window.KeyDown(Key.Space, repeat: true);
        Finish(ui);
        ui.Window.Wait(TimeSpan.FromMilliseconds(380));
        Assert.AreEqual(1, model.Count, "the keyboard's own repeats are ignored; the delay applies");
        ui.Window.Wait(TimeSpan.FromMilliseconds(150));
        Assert.IsTrue(model.Count >= 2, "repeating");
        ui.Window.KeyUp(Key.Space);
        int held = model.Count;
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(held, model.Count, "stops with the key");
        ui.Window.KeyDown(Key.Enter);
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Window.KeyUp(Key.Enter);
        Assert.AreEqual(held + 1, model.Count, "Enter clicks once");
    }

    [TestMethod]
    public void RepeatButtonStopsWhenDisabledUnmountedFocusLostAndResumesOnPointerReenter()
    {
        var enabled = new Signal<bool>(true);
        var shown = new Signal<bool>(true);
        int clicks = 0;
        Node? button = null;
        Node? other = null;

        using var ui = Harness.Open(() => Column(
            Show(() => shown.Value, () => button = RepeatButton("Go", () => clicks++).Enabled(() => enabled.Value)),
            other = Button("Other", () => { })).Padding(10));

        // 1. Mid-repeat pointer leave pauses, re-enter resumes, Up stops.
        Point c = UITest.CenterOf(button!);
        ui.Window.Down(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(750));
        int afterHold = clicks;
        Assert.IsGreaterThan(1, afterHold, "repeat ticks while pressed inside");

        ui.Window.Move(0, 0);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(afterHold, clicks, "leaving pauses repeats");

        ui.Window.Move(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(750));
        int afterReenter = clicks;
        Assert.IsGreaterThan(afterHold, afterReenter, "re-entering while held resumes repeats");
        ui.Window.Up(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(afterReenter, clicks, "releasing stops repeats");

        // 2. Disabling mid-repeat stops repeating immediately.
        ui.Window.Down(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        Assert.IsGreaterThan(afterReenter, clicks);
        enabled.Value = false;
        Finish(ui);
        int afterDisable = clicks;
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(afterDisable, clicks, "disabling mid-repeat stops repeats");
        ui.Window.Up(c.X, c.Y);
        enabled.Value = true;
        Finish(ui);

        // 3. Spacebar hold repeats until focus moves elsewhere.
        button!.Focus();
        Finish(ui);
        ui.Window.KeyDown(Key.Space);
        ui.Window.Wait(TimeSpan.FromMilliseconds(750));
        int beforeBlur = clicks;
        Assert.IsGreaterThan(afterDisable, beforeBlur);
        other!.Focus();
        Finish(ui);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(beforeBlur, clicks, "losing focus cancels keyboard repeat");
        ui.Window.KeyUp(Key.Space);

        // 4. Unmounting mid-repeat stops cleanly.
        ui.Window.Down(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        int beforeUnmount = clicks;
        Assert.IsGreaterThan(beforeBlur, beforeUnmount);
        shown.Value = false;
        Finish(ui);
        int afterUnmount = clicks;
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(afterUnmount, clicks, "unmounting stops repeating timer");
    }

    [TestMethod]
    public void ButtonLabelsFollowWhatTheyRead()
    {
        var label = new Signal<string>("Save");
        var on = new Signal<bool>(false);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            ToggleButton(Slot(() => label.Value + " toggle"), () => on.Value, v => on.Value = v),
            HyperlinkButton(Slot(() => label.Value + " link"), () => { }),
            RepeatButton(Slot(() => label.Value + " repeat"), () => { })), new Size(400, 300));
        label.Value = "Speichern";
        ui.RunUntilIdle();
        ui.FindAccessible(SemanticRole.Button, "Speichern toggle");
        ui.FindAccessible(SemanticRole.Link, "Speichern link");
        ui.FindAccessible(SemanticRole.Button, "Speichern repeat");
    }

    [TestMethod]
    public void ButtonsShowAnyContentAndTakeTheirNameFromItsText()
    {
        var on = new Signal<bool>(false);
        int clicks = 0;
        ContentSlot Content(string text) => Slot(() => Row(Icon(Glyphs.Search), Text(text)).Gap(8));
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Button(Content("Find"), () => clicks++),
            AccentButton(Content("Find next"), () => clicks++),
            SubtleButton(Content("Find all"), () => clicks++),
            HyperlinkButton(Content("Help"), () => clicks++),
            RepeatButton(Content("More"), () => clicks++),
            ToggleButton(Content("Match case"), () => on.Value, v => on.Value = v)), new Size(400, 400));
        foreach (string name in new[] { "Find", "Find next", "Find all", "More" })
            Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, name), SemanticAction.Click));
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Link, "Help"), SemanticAction.Click));
        Assert.AreEqual(5, clicks);
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Match case"), SemanticAction.Click));
        ui.RunUntilIdle();
        Assert.IsTrue(on.Value);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.Button, "Match case").Toggled);
    }

    [TestMethod]
    public void AnIconButtonsNameAndTooltipFollowWhatTheyRead()
    {
        var name = new Signal<string>("Find");
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = IconButton(Glyphs.Search, Slot(() => name.Value), () => { })).Padding(100));
        name.Value = "Suchen";
        Hover(ui, button);
        ui.Window.Wait(TimeSpan.FromMilliseconds(1200));
        ui.Pump();
        Assert.AreEqual("Suchen", Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content);

        using var test = Fuju.Testing.UITest.Mount(() => Column(IconButton(Glyphs.Search, Slot(() => name.Value), () => { })), new Size(200, 200));
        name.Value = "Chercher";
        test.RunUntilIdle();
        test.FindAccessible(SemanticRole.Button, "Chercher");
    }

    [TestMethod]
    public void ContentGivenWithANameNamesAButtonAndAnIconButtonShowsItAsTheTooltip()
    {
        Assert.ThrowsExactly<ArgumentException>(() => IconButton(Glyphs.Search, Slot(() => Text("Find")), () => { }));
        StackLayout icon = null!;
        using var ui = Harness.Open(() => Column(
            icon = IconButton(Glyphs.Search, Slot(() => Text("Ctrl+F"), "Find"), () => { })).Padding(100));
        Hover(ui, icon);
        ui.Window.Wait(TimeSpan.FromMilliseconds(1200));
        ui.Pump();
        Assert.AreEqual("Ctrl+F", Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content);

        using var test = Fuju.Testing.UITest.Mount(() => Column(
            Button(Slot(() => Text("99+"), "Inbox"), () => { }),
            IconButton(Glyphs.Search, Slot(() => Text("Ctrl+F"), "Find"), () => { })), new Size(200, 200));
        test.FindAccessible(SemanticRole.Button, "Inbox");
        test.FindAccessible(SemanticRole.Button, "Find");
    }
}
