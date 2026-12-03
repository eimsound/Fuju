using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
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

    private static (Harness Ui, ColumnLayout Switch, ToggleSwitchTrack Track, Model Model) Open()
    {
        var model = new Model();
        ColumnLayout control = null!;
        Harness ui = Harness.Open(() => Column(control = ToggleSwitch(() => model.On, v => model.On = v)).Padding(10));
        return (ui, control, Find<ToggleSwitchTrack>(control), model);
    }

    private static Node KnobOf(ToggleSwitchTrack track) => track.Children[0];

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
}
