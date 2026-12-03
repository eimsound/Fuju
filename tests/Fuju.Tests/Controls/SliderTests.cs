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
}
