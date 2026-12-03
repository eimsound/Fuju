using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The toggle, hyperlink and repeat buttons.</summary>
[TestClass]
public sealed class ButtonFormTests
{
    private sealed class Model : Observable
    {
        public bool On { get => Get(ref field); set => Set(ref field, value); }

        public int Count { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    // ---- ToggleButton ----

    [TestMethod]
    public void AToggleButtonTogglesOnClickSpaceAndEnterAndTakesTheAccentLookWhenChecked()
    {
        var model = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = ToggleButton("Bold", () => model.On, v => model.On = v)).Padding(10));
        AssertColor(Light(FluentColors.ControlFillColorDefault), FillOf(ui, button).Background);

        Click(ui, button);
        Assert.IsTrue(model.On);
        ui.Window.Move(1000, 1000);
        Finish(ui);
        AssertColor(Light(FluentColors.AccentFillColorDefault), FillOf(ui, button).Background);
        AssertColor(Light(FluentColors.TextOnAccentFillColorPrimary), ui.Scene.MonoSprites[0].Color);

        ui.Host.Input.ClearFocus();
        ui.Window.Tab();
        ui.Window.Press(Key.Space);
        Assert.IsFalse(model.On);
        ui.Window.Press(Key.Enter);
        Assert.IsTrue(model.On, "a toggle button takes Enter");
        SettleComparing(ui, "after the keys");
    }

    [TestMethod]
    public void TheToggleButtonsBackgroundFadesBetweenLooks()
    {
        var model = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = ToggleButton("Bold", () => model.On, v => model.On = v)));
        model.On = true;
        int frames = SettleComparing(ui, "check");
        Assert.IsGreaterThan(1, frames, "fades between looks: " + frames);
        AssertColor(Light(FluentColors.AccentFillColorDefault), FillOf(ui, button).Background);
    }

    // ---- HyperlinkButton ----

    [TestMethod]
    public void AHyperlinkButtonIsAccentTextWithASubtleHoverAndThePointingHand()
    {
        int clicks = 0;
        StackLayout link = null!;
        using var ui = Harness.Open(() => Column(link = HyperlinkButton("Learn more", () => clicks++)).Padding(10));
        AssertColor(Light(FluentColors.AccentTextFillColorPrimary), ui.Scene.MonoSprites[0].Color);
        Hover(ui, link);
        Assert.AreEqual(CursorShape.PointingHand, ui.Window.Cursor);
        AssertColor(Light(FluentColors.SubtleFillColorSecondary), FillOf(ui, link).Background);
        AssertColor(Light(FluentColors.AccentTextFillColorSecondary), ui.Scene.MonoSprites[0].Color);
        Click(ui, link);
        ui.Window.Tab();
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(2, clicks);
    }

    // ---- RepeatButton ----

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
        Assert.IsFalse(ui.Window.FramePending, "waiting asks for no frame");
        Assert.IsNotNull(ui.Window.DelayedFrameAt);
        ui.Window.Wait(TimeSpan.FromMilliseconds(380));
        Assert.AreEqual(1, model.Count, "not before 500 ms");
        ui.Window.Wait(TimeSpan.FromMilliseconds(1000));
        // From 500 ms to about 1.4 s, every 33 ms: some 27 repeats (the fake clock's 16 ms frames blur the ends).
        Assert.IsTrue(model.Count is >= 24 and <= 32, "repeats: " + model.Count);
        int held = model.Count;

        ui.Window.Move(1000, 1000);
        Finish(ui);
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        Assert.IsTrue(model.Count - held <= 1, "paused while the pointer is off it");
        held = model.Count;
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
    public void ADisabledRepeatButtonDoesNothing()
    {
        var model = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = RepeatButton("More", () => model.Count++).Enabled(false)));
        Point c = UITest.CenterOf(button);
        ui.Window.Down(c.X, c.Y);
        ui.Window.Wait(TimeSpan.FromSeconds(1));
        ui.Window.Up(c.X, c.Y);
        Assert.AreEqual(0, model.Count);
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
}
