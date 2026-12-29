using Fuju.Fluent;
using Fuju.Accessibility;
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

    [TestMethod]
    public void TheHeaderAndStateLabelsFollowWhatTheyRead()
    {
        var german = new Signal<bool>(false);
        var on = new Signal<bool>(true);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(ToggleSwitch(
            Slot(() => german.Value ? "WLAN" : "Wi-Fi"), () => on.Value, v => on.Value = v,
            onContent: Slot(() => german.Value ? "Ein" : "Connected"))), new Size(400, 300));
        Assert.AreEqual("Connected", ui.FindAccessible(SemanticRole.Switch, "Wi-Fi").StateDescription);
        german.Value = true;
        ui.RunUntilIdle();
        Assert.AreEqual("Ein", ui.FindAccessible(SemanticRole.Switch, "WLAN").StateDescription);
    }

    [TestMethod]
    public void AHeaderAndStateContentOfAnyKindNameTheSwitchAndShowTheState()
    {
        var on = new Signal<bool>(false);
        TextNode shown = null!, hidden = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(ToggleSwitch(
            Slot(() => Row(Icon(Glyphs.Search), Text("Indexing"))), () => on.Value, v => on.Value = v,
            onContent: Slot(() => shown = Text("Running")), offContent: Slot(() => hidden = Text("Paused")))), new Size(400, 300));
        AccessibleElement element = ui.FindAccessible(SemanticRole.Switch, "Indexing");
        Assert.AreEqual("Off", element.StateDescription);
        Assert.IsGreaterThan(0, hidden.Bounds.Size.Width);
        Assert.AreEqual(0, shown.Parent!.Bounds.Size.Width);

        ui.Click(hidden);
        ui.RunUntilIdle();
        Assert.IsTrue(on.Value, "a click on the content toggles");
        Assert.AreEqual("On", ui.FindAccessible(SemanticRole.Switch, "Indexing").StateDescription);
        Assert.IsGreaterThan(0, shown.Bounds.Size.Width);
    }

    [TestMethod]
    public void ContentGivenWithNamesIsWhatTheSwitchAndItsStateAreCalled()
    {
        var on = new Signal<bool>(true);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(ToggleSwitch(
            Slot(() => Icon(Glyphs.Search), "Indexing"), () => on.Value, v => on.Value = v,
            onContent: Slot(() => Icon(Glyphs.Checkmark), "Running"))), new Size(400, 300));
        Assert.AreEqual("Running", ui.FindAccessible(SemanticRole.Switch, "Indexing").StateDescription);
    }
}
