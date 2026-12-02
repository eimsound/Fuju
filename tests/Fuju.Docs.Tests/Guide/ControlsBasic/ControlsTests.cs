using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsBasic.Tests;

[TestClass]
public sealed class ControlsTests
{
    [TestMethod]
    public void ButtonsClick()
    {
        using var ui = UITest.Mount(() => new Buttons());
        ui.Click(ui.FindByText("Save"));
        ui.Click(ui.FindByText("More"));
        ui.Click(ui.FindByText("Privacy statement"));
        ui.Click(ui.FindByText("Cancel"));
        Assert.AreEqual(2, ui.Find<Buttons>().Clicks);
    }

    [TestMethod]
    public void TheRepeatButtonRepeatsWhileHeld()
    {
        using var ui = UITest.Mount(() => new Buttons());
        Node plus = ui.FindByText("+").Parent!;
        ui.Focus(plus);
        ui.Window.KeyDown(Key.Space);
        ui.RunUntilIdle();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(600));
        ui.Window.KeyUp(Key.Space);
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Find<Buttons>().Volume > 1, $"{ui.Find<Buttons>().Volume}");
    }

    [TestMethod]
    public void TogglesWriteTheirValues()
    {
        using var ui = UITest.Mount(() => new Toggles());
        var toggles = ui.Find<Toggles>();

        ui.Click(ui.FindByText("Bold"));
        ui.Click(ui.FindByText("Done"));
        ui.Click(ui.FindByText("Wi-Fi").Parent!.Children[^1]);
        Assert.IsTrue(toggles.Bold);
        Assert.IsTrue(toggles.Done);
        Assert.IsTrue(toggles.Wifi);

        // Three states: unchecked, checked, indeterminate, unchecked.
        ui.Click(ui.FindByText("Select all"));
        Assert.AreEqual(true, toggles.SelectAll);
        ui.Click(ui.FindByText("Select all"));
        Assert.IsNull(toggles.SelectAll);
        ui.Click(ui.FindByText("Select all"));
        Assert.AreEqual(false, toggles.SelectAll);
    }

    [TestMethod]
    public void RadioButtonsSelect()
    {
        using var ui = UITest.Mount(() => new Crusts());
        var crusts = ui.Find<Crusts>();

        ui.Click(ui.FindByText("Thick"));
        Assert.AreEqual(Crust.Thick, crusts.Choice);

        ui.Click(ui.FindByText("Normal"));
        Assert.AreEqual(1, crusts.Speed);
        ui.Press(NamedKey.ArrowDown);
        Assert.AreEqual(2, crusts.Speed);
    }

    [TestMethod]
    public void EachRadioButtonIsATabStopAndTheGroupIsOne()
    {
        using var ui = UITest.Mount(() => new Crusts());
        var stops = new List<Node?>();
        for (int i = 0; i < 4; i++)
        {
            ui.Tab();
            stops.Add(ui.FocusedNode);
        }

        Assert.AreSame(ui.FindByText("Thin").Parent, stops[0]);
        Assert.AreSame(ui.FindByText("Thick").Parent, stops[1]);
        Assert.AreSame(ui.FindByText("Slow").Parent, stops[2]); // the selected one of the group
        Assert.AreSame(stops[0], stops[3]);                       // wrapped: one stop for the group
    }

    [TestMethod]
    public void EnterDoesNotToggleACheckboxButTogglesAToggleButton()
    {
        using var ui = UITest.Mount(() => new Toggles());
        var toggles = ui.Find<Toggles>();

        ui.Tab(); // the toggle button
        ui.Press(Key.Enter);
        ui.Tab(); // the checkbox
        ui.Press(Key.Enter);

        Assert.IsTrue(toggles.Bold);
        Assert.IsFalse(toggles.Done);
    }

    [TestMethod]
    public void TheSliderMovesByKeysAndSnapsToItsStep()
    {
        using var ui = UITest.Mount(() => new Values());
        var values = ui.Find<Values>();
        ui.Focus(ui.Find<SliderNode>());

        ui.Press(NamedKey.ArrowRight);
        Assert.AreEqual(55, values.Volume);
        ui.Press(NamedKey.End);
        Assert.AreEqual(100, values.Volume);
    }

    [TestMethod]
    public void TheToolTipOpensAfterTheHoverTime()
    {
        using var ui = UITest.Mount(() => new Values());
        Node share = ui.FindByText("Share").Parent!;
        ui.Hover(share);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        Assert.IsTrue(ToolTipBehaviour.Of(share)!.IsOpen);
    }

    [TestMethod]
    public void ProgressFollowsItsValueAndShowsTheErrorState()
    {
        using var ui = UITest.Mount(() => new Values());
        var values = ui.Find<Values>();
        ProgressBarNode bar = ui.FindAll<ProgressBarNode>()[0];
        ProgressBarNode indeterminate = ui.FindAll<ProgressBarNode>()[1];

        Assert.AreEqual(30, bar.Value);
        Assert.IsTrue(double.IsNaN(indeterminate.Value));
        Assert.AreEqual(ProgressStatus.Normal, bar.Status);

        values.Done = 80;
        values.Failed = true;
        ui.RunUntilIdle();

        Assert.AreEqual(80, bar.Value);
        Assert.AreEqual(ProgressStatus.Error, bar.Status);
        Assert.AreEqual(2, ui.FindAll<ProgressRingNode>().Count);
    }

    [TestMethod]
    public void SeparatorsAreOnePixelLines()
    {
        using var ui = UITest.Mount(() => new Values());
        SeparatorNode horizontal = ui.FindAll<SeparatorNode>()[0];
        SeparatorNode vertical = ui.FindAll<SeparatorNode>()[1];

        Assert.AreEqual(1, UITest.BoundsOf(horizontal).Height);
        Assert.AreEqual(Orientation.Vertical, vertical.FlowOrientation);
        Assert.AreEqual(1, UITest.BoundsOf(vertical).Width);
    }
}
