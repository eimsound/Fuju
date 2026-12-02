using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SliderTests
{
    private sealed class Model : Observable
    {
        public double Value { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    /// <summary>A horizontal slider 218 wide: 200 px of travel, so one unit of 0..100 is 2 px.</summary>
    private static (Harness Ui, SliderNode Slider, Model Model) Open(LayoutDirection direction = LayoutDirection.LeftToRight, double step = 1, bool reversed = false,
        Orientation orientation = Orientation.Horizontal, double tickFrequency = 0, TickPlacement ticks = TickPlacement.Inline)
    {
        var model = new Model { Value = 50 };
        SliderNode slider = null!;
        Harness ui = Harness.Open(() => Column(slider = Slider(() => model.Value, v => model.Value = v, step: step, reversed: reversed,
                orientation: orientation, tickFrequency: tickFrequency, ticks: ticks)
            .Width(orientation == Orientation.Horizontal ? 218 : 32).Height(orientation == Orientation.Horizontal ? 32 : 218))
            .Padding(10).Direction(direction).AlignItems(Align.Start), width: 400, height: 300);
        return (ui, slider, model);
    }

    [TestMethod]
    public void TheValuePlacesTheThumbAndTheFillAndTheGeometryIsWinUIs()
    {
        var (ui, slider, model) = Open();
        using (ui)
        {
            Rect initialThumb = slider.Thumb.Bounds;
            Rect initialFill = slider.ValueFill.Bounds;
            Assert.AreEqual(slider.Size.Width / 2f, initialThumb.X + (initialThumb.Width / 2f), 1f, "50 centres the thumb");
            Assert.AreEqual(slider.Track.Bounds.Y + (slider.Track.Bounds.Height / 2f), initialThumb.Y + (initialThumb.Height / 2f), 0.5f, "thumb centres vertically on track");
            Assert.IsGreaterThan(slider.Track.Bounds.Height, initialThumb.Height);
            Assert.AreEqual(slider.Track.Bounds.X, initialFill.X, 0.5f);
            Assert.IsGreaterThan(initialThumb.X, initialFill.Right);
            Assert.IsLessThan(initialThumb.Right, initialFill.Right);

            model.Value = 100;
            Finish(ui);
            Assert.IsGreaterThanOrEqualTo(slider.Track.Bounds.Right, slider.Thumb.Bounds.Right);
            Assert.IsLessThan(slider.Track.Bounds.Right, slider.Thumb.Bounds.X + (slider.Thumb.Bounds.Width / 2f));
            Assert.IsGreaterThan(initialFill.Width, slider.ValueFill.Bounds.Width);
            Assert.IsGreaterThan(slider.Thumb.Bounds.X, slider.ValueFill.Bounds.Right);
        }
    }

    [TestMethod]
    public void PressingTheTrackJumpsToThePointerAndDraggingFollowsItSnappingToTheStep()
    {
        var (ui, slider, model) = Open(step: 10);
        using (ui)
        {
            Point o = Origin(slider);
            ui.Window.Move(o.X + 9 + 60, o.Y + 16);
            ui.Window.Down(o.X + 9 + 60, o.Y + 16); // 60 px of 200: 30.
            Finish(ui);
            Assert.AreEqual(30, model.Value);
            ui.Window.Move(o.X + 9 + 89, o.Y + 16); // 44.5: the thumb follows the pointer, the value snaps.
            Finish(ui);
            Assert.AreEqual(40, model.Value, "ties and below go down");
            Assert.AreEqual(89, slider.Thumb.Bounds.X + 2, 0.01f, "unsnapped while the pointer holds it");
            ui.Window.Up(o.X + 9 + 89, o.Y + 16);
            Finish(ui);
            Assert.AreEqual(80, slider.Thumb.Bounds.X + 2, 0.01f, "lands on the step");
        }
    }

    [TestMethod]
    public void DraggingTheThumbMovesItRelativelyWithoutAJump()
    {
        var (ui, slider, model) = Open();
        using (ui)
        {
            Point c = UITest.CenterOf(slider.Thumb);
            ui.Window.Move(c.X + 5, c.Y);
            ui.Window.Down(c.X + 5, c.Y); // Off the thumb's centre: no jump.
            Assert.AreEqual(50, model.Value);
            ui.Window.Move(c.X + 25, c.Y);
            Finish(ui);
            Assert.AreEqual(60, model.Value);
            ui.Window.Up(c.X + 25, c.Y);
        }
    }

    [TestMethod]
    public void TheArrowsStepByTheSmallChangeMirroredAndHomeAndEndGoToTheEnds()
    {
        var (ui, slider, model) = Open(LayoutDirection.RightToLeft);
        using (ui)
        {
            slider.Focus();
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(51, model.Value, "left increases in right-to-left layout");
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(49, model.Value);
            PressKey(ui, NamedKey.ArrowUp);
            Assert.AreEqual(50, model.Value);
            PressKey(ui, NamedKey.End);
            Assert.AreEqual(100, model.Value);
            PressKey(ui, NamedKey.Home);
            Assert.AreEqual(0, model.Value);
            Assert.IsFalse(ui.Window.Press(Key.FromNamed(NamedKey.PageUp)), "Page Up is WinUI's slider's no-op");
            Assert.AreEqual(218 - 22 + 2, slider.Thumb.Bounds.X, 0.01f, "the minimum is at the right, mirrored");
        }
    }

    [TestMethod]
    public void TheArrowsLandOnTheStepUnlessASmallChangeIsGiven()
    {
        var (ui, slider, model) = Open(step: 5);
        using (ui)
        {
            slider.Focus();
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(55, model.Value, "the step is the arrows' default");
            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(45, model.Value);
        }

        var given = new Model { Value = 50 };
        SliderNode continuous = null!, explicitSmall = null!;
        using Harness two = Harness.Open(() => Column(
            continuous = Slider(() => given.Value, v => given.Value = v, step: 0),
            explicitSmall = Slider(() => given.Value, v => given.Value = v, step: 5, smallChange: 10)));
        continuous.Focus();
        PressKey(two, NamedKey.ArrowRight);
        Assert.AreEqual(51, given.Value, "a continuous slider steps by 1");
        explicitSmall.Focus();
        PressKey(two, NamedKey.ArrowRight);
        Assert.AreEqual(60, given.Value, "a given small change wins");
    }

    [TestMethod]
    public void AVerticalSliderGrowsUpwardsAndAReversedOneDownwards()
    {
        var (ui, slider, model) = Open(orientation: Orientation.Vertical);
        using (ui)
        {
            Assert.AreEqual(new Size(32, 218), slider.Size);
            Assert.AreEqual(100, slider.Thumb.Bounds.Y + 2, "the middle of 200 px of travel");
            model.Value = 100;
            Finish(ui);
            Assert.AreEqual(-2, slider.Thumb.Bounds.Y, "the maximum at the top");
            Assert.AreEqual(new Rect(14, 18, 4, 200), slider.ValueFill.Bounds);
            slider.Focus();
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(99, model.Value);
        }

        var (ui2, reversed, model2) = Open(orientation: Orientation.Vertical, reversed: true);
        using (ui2)
        {
            model2.Value = 0;
            Finish(ui2);
            Assert.AreEqual(-2, reversed.Thumb.Bounds.Y, "reversed: the minimum at the top");
        }
    }

    [TestMethod]
    public void TickMarksAreOneDevicePixelEveryTickFrequencyAtLeastTwentyPixelsApart()
    {
        var (ui, slider, _) = Open(tickFrequency: 5, ticks: TickPlacement.Outside);
        using (ui)
        {
            Point o = Origin(slider);
            var ticks = ui.Scene.Quads.ToArray().Where(q => q.Bounds.Width == 1 && q.Bounds.Height == 4 && q.Bounds.Y == o.Y + 6).ToList();
            // Every 5 of 100 is 10 px, under 20: every other one, 11 marks from 8.5 px.
            Assert.HasCount(11, ticks);
            Assert.AreEqual(o.X + 9, ticks[0].Bounds.X, "aligned with the thumb's centre, snapped");
            AssertColor(Light(FluentColors.ControlStrongFillColorDefault), ticks[0].Background);
        }
    }

    [TestMethod]
    public void ADisabledSliderIgnoresInputAndShowsItsDisabledColours()
    {
        var (ui, slider, model) = Open();
        using (ui)
        {
            slider.IsEnabled = false;
            Finish(ui);
            Point o = Origin(slider);
            ui.Window.Click(o.X + 20, o.Y + 16);
            Finish(ui);
            Assert.AreEqual(50, model.Value);
            AssertColor(Light(FluentColors.AccentFillColorDisabled), FillOf(ui, slider.ValueFill).Background);
            AssertColor(Light(FluentColors.ControlStrongFillColorDisabled), QuadAt(ui, slider.Track).Background);
        }
    }

    [TestMethod]
    public void DraggingFramesEqualAFullRepaintLayOutOnlyTheSliderAndAllocateNothing()
    {
        var (ui, slider, model) = Open();
        using (ui)
        {
            Point c = UITest.CenterOf(slider.Thumb);
            ui.Window.Move(c.X, c.Y);
            SettleComparing(ui, "hover");
            ui.Window.Down(c.X, c.Y);
            SettleComparing(ui, "press");
            ui.Window.Move(c.X + 30, c.Y);
            SettleComparing(ui, "drag");
            ui.Window.Up(c.X + 30, c.Y);
            SettleComparing(ui, "release");

            Assert.AreEqual(0, Allocations(() =>
            {
                ui.Window.Move(c.X, c.Y);
                ui.Window.Down(c.X, c.Y);
                for (int i = 1; i <= 10; i++)
                {
                    ui.Window.Move(c.X + (i * 7), c.Y);
                    Finish(ui);
                }

                ui.Window.Up(c.X + 70, c.Y);
                Finish(ui);
                ui.Window.Move(1000, 1000);
                Finish(ui);
                model.Value = 50;
                Finish(ui);
            }), "hover, press and drag frames");
        }
    }
}
