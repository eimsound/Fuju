using Fuju;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace ControlsBasic.Tests;

[TestClass]
public sealed class ControlsTests
{
    [TestMethod]
    public void LabelsIconsAndItemContainersFollowWhatTheyWereGiven()
    {
        using var ui = UITest.Mount(() => new SlotExamples());
        SlotExamples examples = ui.Find<SlotExamples>();
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Unread mail"));
        Assert.IsTrue(ui.FindAccessible(SemanticRole.Button, "Archive").IsDisabled);

        examples.Unread = 0;
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Inbox (0)"));
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.Button, "Inbox 0"));
        Assert.IsFalse(ui.FindAccessible(SemanticRole.Button, "Archive").IsDisabled);
        ui.Click("home");
    }

    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Buttons()))
        {
            ui.Click(ui.FindByText("Save"));
            ui.Click(ui.FindByText("Privacy statement"));
            Assert.AreEqual(2, ui.Find<Buttons>().Clicks);
        }

        using (var ui = UITest.Mount(() => new Toggles()))
        {
            ui.Click(ui.FindByText("Bold"));
            ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Switch, "Wi-Fi"), SemanticAction.Click);
            Assert.IsTrue(ui.Find<Toggles>().Wifi);
        }

        using (var ui = UITest.Mount(() => new Crusts()))
        {
            ui.Click(ui.FindByText("Thick"));
            Assert.AreEqual(Crust.Thick, ui.Find<Crusts>().Choice);
        }

        using (var ui = UITest.Mount(() => new Sizes()))
        {
            ui.Click(ui.FindAllContainingText("Medium")[^1]);
            Assert.AreEqual(1, ui.Find<Sizes>().Picked);
        }

        using (var ui = UITest.Mount(() => new Printers()))
        {
            ui.Click(ui.FindByText("Hall"));
            Assert.AreEqual("hall", ui.Find<Printers>().Chosen);
        }

        using (var ui = UITest.Mount(() => new Values()))
        {
            ui.Focus(ui.Find<SliderNode>());
            ui.Press(NamedKey.ArrowRight);
            Assert.AreEqual(55, ui.Find<Values>().Volume);
        }

        var tally = new Tally();
        using (var ui = UITest.Mount(() => new TallySlider(tally)))
        {
            ui.Focus(ui.Find<SliderNode>());
            ui.Press(NamedKey.ArrowRight);
            Assert.AreEqual(1, tally.Count);
            ui.Click(ui.Find<SliderNode>());
            Assert.AreEqual(5, tally.Count);
            Assert.AreEqual(1, tally.Edits);
        }

        var row = new FileRow("Report.txt");
        using (var ui = UITest.Mount(() => Column(row)))
        {
            ui.DoubleClick(ui.FindByText("Report.txt"));
            Assert.AreEqual(1, row.Opened);
        }

        var sketch = new Sketch();
        using (var ui = UITest.Mount(() => Column(sketch)))
        {
            ui.RightClick(sketch);
            Assert.AreEqual("Secondary up", sketch.Last);
        }

        var legend = new Legend(["Rain", "Sun"]);
        using (var ui = UITest.Mount(() => Column(legend)))
        {
            ui.Hover(ui.FindByText("Sun"));
            Assert.AreEqual("Sun", legend.Highlighted);
        }
    }

    [TestMethod]
    public void ThePickerExamplesRun()
    {
        using (var ui = UITest.Mount(() => new Player()))
            Assert.IsNotNull(ui.Find<SliderNode>());
        using (var ui = UITest.Mount(() => new Order()))
            Assert.HasCount(2, ui.FindAll<NumberBoxNode>());
        using (var ui = UITest.Mount(() => new Booking()))
            Assert.HasCount(2, ui.FindAll<CalendarDatePickerNode>());
        using (var ui = UITest.Mount(() => new Reservation()))
            Assert.IsNotNull(ui.Find<CalendarDatePickerNode>());
        using (var ui = UITest.Mount(() => new Duration()))
            Assert.HasCount(2, ui.FindAll<PickerColumnNode>());
        using (var ui = UITest.Mount(() => new Colors()))
            Assert.IsNotNull(ui.Find<ColorPickerNode>());
    }
}
