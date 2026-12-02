using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ToggleSwitchTests
{
    private sealed class Model : Observable
    {
        public bool On { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, ColumnLayout Switch, ToggleSwitchTrack Track, Model Model) Open(LayoutDirection direction = LayoutDirection.LeftToRight, string? header = null)
    {
        var model = new Model();
        ColumnLayout control = null!;
        Harness ui = Harness.Open(() => Column(control = ToggleSwitch(header, () => model.On, v => model.On = v)).Padding(10).Direction(direction));
        return (ui, control, Find<ToggleSwitchTrack>(control), model);
    }

    private static Node KnobOf(ToggleSwitchTrack track) => track.Children[0];

    [TestMethod]
    public void AClickTogglesItAndTheKnobSlidesTwentyPixels()
    {
        var (ui, control, track, model) = Open();
        using (ui)
        {
            float offX = KnobOf(track).Position.X;
            Assert.AreEqual("Off", Find<TextNode>(control).Content);

            Click(ui, track);
            Assert.IsTrue(model.On);
            ui.Window.Move(1000, 1000);
            Finish(ui);
            Assert.IsGreaterThan(0f, track.KnobOffset);
            Assert.AreEqual(offX + track.KnobOffset, KnobOf(track).Position.X, 0.01f);
            Assert.AreEqual("On", Find<TextNode>(control).Content);
            AssertColor(Light(FluentColors.AccentFillColorDefault), QuadAt(ui, track).Background);
            AssertColor(Light(FluentColors.TextOnAccentFillColorPrimary), FillOf(ui, KnobOf(track)).Background);
        }
    }

    [TestMethod]
    public void TheKnobGrowsUnderThePointerAndWidensWhilePressed()
    {
        var (ui, _, track, _) = Open();
        using (ui)
        {
            Size restSize = KnobOf(track).Size;
            Hover(ui, track);
            Size hoverSize = KnobOf(track).Size;
            Assert.IsGreaterThan(restSize.Width, hoverSize.Width);
            Assert.IsGreaterThan(restSize.Height, hoverSize.Height);
            Point c = UITest.CenterOf(track);
            ui.Window.Down(c.X, c.Y);
            Finish(ui);
            Size pressedSize = KnobOf(track).Size;
            Assert.IsGreaterThan(hoverSize.Width, pressedSize.Width);
            Assert.IsGreaterThan(0f, KnobOf(track).Position.X, "keeps slot inset");
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.Primary));
            ui.Window.Move(1000, 1000);
            Finish(ui);
            Assert.AreEqual(restSize, KnobOf(track).Size);
        }
    }

    [TestMethod]
    public void AfterAnIdleWhileTheKnobStillAnimatesFromTheNextFrame()
    {
        var (ui, _, track, model) = Open();
        using (ui)
        {
            ui.Window.Wait(TimeSpan.FromSeconds(1)); // The clock's last frame is long past.
            Point c = UITest.CenterOf(track);
            ui.Window.Move(c.X, c.Y);
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(ui.Window.Frame());
            float w = track.KnobSize.Width;
            Assert.IsTrue(w is > 12 and < 14, "partway to the hover size: " + w);
            Finish(ui);
            model.On = true;
            Assert.IsTrue(ui.Window.Frame()); // The binding retargets; the slide starts at the next frame.
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(track.KnobOffset is > 0 and < 20, "partway along: " + track.KnobOffset);
        }
    }

    [TestMethod]
    public void DraggingPastHalfwayTogglesAndShortOfItSpringsBack()
    {
        var (ui, _, track, model) = Open();
        using (ui)
        {
            Point c = UITest.CenterOf(KnobOf(track));
            ui.Window.Move(c.X, c.Y);
            ui.Window.Down(c.X, c.Y);
            ui.Window.Move(c.X + 6, c.Y);
            Finish(ui);
            Assert.AreEqual(6, track.KnobOffset, 0.01f, "the knob follows the pointer");
            ui.Window.Up(c.X + 6, c.Y);
            Finish(ui);
            Assert.IsFalse(model.On, "short of halfway, and the release does not click");
            Assert.AreEqual(0, track.KnobOffset, 0.01f);

            ui.Window.Down(c.X, c.Y);
            ui.Window.Move(c.X + 40, c.Y);
            Finish(ui);
            Assert.AreEqual(20, track.KnobOffset, 0.01f, "clamped");
            ui.Window.Up(c.X + 40, c.Y);
            Finish(ui);
            Assert.IsTrue(model.On);
        }
    }

    [TestMethod]
    public void MirroredTheKnobStartsAtTheRightAndDraggingLeftTurnsItOn()
    {
        var (ui, _, track, model) = Open(LayoutDirection.RightToLeft);
        using (ui)
        {
            Assert.AreEqual(40 - 9.5f - 6, KnobOf(track).Position.X, 0.01f);
            Point c = UITest.CenterOf(KnobOf(track));
            ui.Window.Move(c.X, c.Y);
            ui.Window.Down(c.X, c.Y);
            ui.Window.Move(c.X - 15, c.Y);
            ui.Window.Up(c.X - 15, c.Y);
            Finish(ui);
            Assert.IsTrue(model.On);
        }
    }

    [TestMethod]
    public void SpaceTogglesOnReleaseAndEnterAndArrowsDoNothing()
    {
        var (ui, _, _, model) = Open(header: "Wi-Fi");
        using (ui)
        {
            ui.Window.Tab();
            ui.Window.Press(Key.Enter);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.IsFalse(model.On);
            ui.Window.KeyDown(Key.Space);
            Assert.IsFalse(model.On);
            ui.Window.KeyUp(Key.Space);
            Assert.IsTrue(model.On);
            ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadSubtract, '-', KeyModifiers.None));
            Assert.IsTrue(model.On, "no keypad keys");
        }
    }

    [TestMethod]
    public void EveryFrameOfHoverPressAndToggleEqualsAFullRepaintAndAllocatesNothing()
    {
        var (ui, _, track, _) = Open();
        using (ui)
        {
            Point c = UITest.CenterOf(track);
            ui.Window.Move(c.X, c.Y);
            SettleComparing(ui, "hover");
            ui.Window.Down(c.X, c.Y);
            SettleComparing(ui, "press");
            ui.Window.Up(c.X, c.Y);
            SettleComparing(ui, "toggle");
            Assert.AreEqual(0, Allocations(() =>
            {
                ui.Window.Move(c.X, c.Y);
                Finish(ui);
                ui.Window.Down(c.X, c.Y);
                Finish(ui);
                ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.Primary));
                Finish(ui);
                ui.Window.Move(1000, 1000);
                Finish(ui);
            }), "hover and press; a toggle changes the label, which is shaped again");
        }
    }

    [TestMethod]
    public void TheKnobStaysVerticallyCentredAtFractionalDpiAndFractionalOffsets()
    {
        foreach ((float scale, float padding) in new (float, float)[] { (1.5f, 11f), (1.25f, 10f), (1.25f, 11f) })
        {
            var model = new Model();
            ToggleSwitchTrack track = null!;
            using Harness ui = Harness.Open(
                () =>
                {
                    ColumnLayout control = ToggleSwitch(() => model.On, v => model.On = v);
                    track = Find<ToggleSwitchTrack>(control);
                    return Column(control).Padding(padding);
                },
                scale: scale);

            static void AssertKnobCentred(Harness ui, ToggleSwitchTrack track, string stage)
            {
                Assert.HasCount(2, ui.Scene.Quads, stage + ": track and knob quads");
                Fuju.Graphics.Quad trackQuad = ui.Scene.Quads[0];
                Fuju.Graphics.Quad knobQuad = ui.Scene.Quads[1];
                float trackCenterY = trackQuad.Bounds.Y + (trackQuad.Bounds.Height * 0.5f);
                float knobCenterY = knobQuad.Bounds.Y + (knobQuad.Bounds.Height * 0.5f);
                Assert.AreEqual(trackCenterY, knobCenterY, 0.02f, stage + $" at scale {ui.Host.Scale}");
                _ = track;
            }

            AssertKnobCentred(ui, track, "rest");

            Point center = UITest.CenterOf(track);
            ui.Window.Move(center.X, center.Y);
            while (Step(ui, 1) == 1)
                AssertKnobCentred(ui, track, "hover animating");
            AssertSameAsFullRepaint(ui, $"hover settled at scale {scale}");
            AssertKnobCentred(ui, track, "hover settled");

            ui.Window.Down(center.X, center.Y);
            while (Step(ui, 1) == 1)
                AssertKnobCentred(ui, track, "press animating");
            AssertSameAsFullRepaint(ui, $"press settled at scale {scale}");
            AssertKnobCentred(ui, track, "press settled");
        }
    }
}
