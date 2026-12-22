using System.Globalization;
using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// What a slider and a number box tell the application apart: a step (<c>.OnStep</c>), a value to set, and where a
/// slider's drag starts and ends.
/// </summary>
[TestClass]
public sealed class StepTests
{
    private readonly List<string> _calls = [];

    private void Set(double value) => _calls.Add("set " + value.ToString(CultureInfo.InvariantCulture));

    private void Step(double amount) => _calls.Add("step " + amount.ToString(CultureInfo.InvariantCulture));

    /// <summary>Asserts everything that reached the application since the last call, in order.</summary>
    private void Received(params string[] calls)
    {
        Assert.AreEqual(string.Join(", ", calls), string.Join(", ", _calls));
        _calls.Clear();
    }

    [TestMethod]
    public void ASliderReportsEachStepAsAskedForAndSetsNothingForIt()
    {
        // At the maximum, which no step of 5 lands on: a value worked out here would be snapped, limited or left out.
        SliderNode slider = null!;
        using var ui = UITest.Mount(() => slider = Slider(() => 12, Set, maximum: 12, step: 5).OnStep(Step));
        ui.Focus(slider);
        ui.Press(Key.ArrowRight);
        ui.Press(Key.ArrowUp);
        ui.Press(Key.ArrowLeft);
        ui.Press(Key.ArrowDown);
        Received("step 5", "step 5", "step -5", "step -5");

        AccessibleElement element = ui.AccessibleElementOf(slider)!;
        ui.PerformAccessibilityAction(element, SemanticAction.Increment);
        ui.PerformAccessibilityAction(element, SemanticAction.Decrement);
        Received("step 5", "step -5");

        // What names a value is set, as without the handler.
        ui.Press(Key.Home);
        ui.SetValue(slider, 7);
        Received("set 0", "set 7");
    }

    [TestMethod]
    public void OnlyASliderWithAHandlerTakesStepsAndItDoesAtTheMaximumToo()
    {
        SliderNode setting = null!, stepping = null!;
        using var ui = UITest.Mount(() => Column(setting = Slider(() => 100, Set), stepping = Slider(() => 100, Set).OnStep(Step)));
        Assert.IsFalse(setting.TakesSteps, "without a handler, a step sets the value");
        Assert.IsTrue(stepping.TakesSteps);
        Received(); // Asking is no step.

        // At the maximum there is nothing to set, but a handler still learns what the user asked for.
        ui.Focus(setting);
        ui.Press(Key.ArrowRight);
        ui.PerformAccessibilityAction(ui.AccessibleElementOf(setting)!, SemanticAction.Increment);
        Received();
        ui.Focus(stepping);
        ui.Press(Key.ArrowRight);
        ui.PerformAccessibilityAction(ui.AccessibleElementOf(stepping)!, SemanticAction.Increment);
        Received("step 1", "step 1");
    }

    [TestMethod]
    public void AStepsSignIsTheValuesDirectionWhicheverWayTheSliderRuns()
    {
        SliderNode mirrored = null!, reversed = null!, both = null!;
        using var ui = UITest.Mount(() => Column(
            Column(mirrored = Slider(() => 5, Set).OnStep(Step), both = Slider(() => 5, Set, reversed: true).OnStep(Step))
                .Direction(LayoutDirection.RightToLeft),
            reversed = Slider(() => 5, Set, reversed: true).OnStep(Step)));
        foreach (SliderNode slider in (SliderNode[])[mirrored, reversed, both])
        {
            ui.Focus(slider);
            ui.Press(Key.ArrowRight);
            ui.Press(Key.ArrowUp);
        }

        Received("step -1", "step 1", "step -1", "step -1", "step 1", "step -1");
    }

    [TestMethod]
    public void ANumberBoxReportsEachStepAsAskedForAndSetsNothingForIt()
    {
        foreach (NumberBoxSpinButtonPlacement placement in (NumberBoxSpinButtonPlacement[])[NumberBoxSpinButtonPlacement.Inline, NumberBoxSpinButtonPlacement.Compact])
        {
            NumberBoxNode box = null!;
            using var ui = UITest.Mount(() => Column(box = NumberBox(() => 3, Set, minimum: 3, maximum: 3, spinButtonPlacement: placement)
                .Width(160).OnStep(Step)).AlignItems(Align.Start));
            ui.Focus(box.Field);
            ui.Press(Key.ArrowUp);
            ui.Press(Key.ArrowDown);
            ui.Press(Key.PageUp);
            ui.Press(Key.PageDown);
            Received("step 1", "step -1", "step 10", "step -10");

            ui.Scroll(box.Field, 0, -40);
            ui.Scroll(box.Field, 0, 40);
            Received("step 1", "step -1");

            ui.Click(ui.FindByRole(SemanticRole.Button, ControlStrings.Current.Increase));
            ui.Click(ui.FindByRole(SemanticRole.Button, ControlStrings.Current.Decrease));
            Received("step 1", "step -1");

            AccessibleElement element = ui.AccessibleElementOf(box)!;
            ui.PerformAccessibilityAction(element, SemanticAction.Increment);
            ui.PerformAccessibilityAction(element, SemanticAction.Decrement);
            Received("step 1", "step -1");
            Assert.AreEqual("3", box.Field.Text, "the value the application holds, not one guessed from the steps");
        }
    }

    [TestMethod]
    public void AStepFromANumberTypedIntoANumberBoxIsSetAndTheNextIsAStep()
    {
        var value = new Signal<double>(3);
        NumberBoxNode box = null!;
        using var ui = UITest.Mount(() => Column(box = NumberBox(() => value.Value, v =>
        {
            Set(v);
            value.Value = v;
        }).Width(160).OnStep(Step)).AlignItems(Align.Start));
        ui.Fill(box.Field, "12"); // Typed: a text the program puts in the field is no edit of the user's.
        ui.Press(Key.ArrowUp);
        Received("set 13"); // Once, from the typed number: nothing the application holds is overlooked.
        ui.Press(Key.ArrowUp);
        Received("step 1");
        ui.Fill(box.Field, "7");
        ui.Press(Key.Enter);
        Received("set 7");
    }

    [TestMethod]
    public void ASlidersDragIsReportedAroundTheValuesItSetsAndEndsOnce()
    {
        var value = new Signal<double>(50);
        Action? afterSet = null;
        SliderNode slider = null!;
        using var ui = UITest.Mount(() => Column(slider = Slider(() => value.Value, v =>
        {
            Set(v);
            value.Value = v;
            afterSet?.Invoke();
        }).Width(218).OnDrag(e => _calls.Add(e.Phase.ToString()))).AlignItems(Align.Start));

        ui.Window.Move(At(60)); // 200 px of travel, so one unit is 2 px.
        ui.Window.Down(At(60));
        ui.Window.Move(At(80));
        ui.Window.Up(At(80));
        Received("Started", "set 30", "set 40", "Moved", "Ended");

        ui.RunUntilIdle();
        ui.Window.Down(At(0));
        ui.Host.CancelPress();
        ui.Window.Up(At(0));
        Received("Started", "set 0", "Cancelled");

        // Setting a value can end the press itself, as a dialog that opens over the window does.
        ui.RunUntilIdle();
        ui.Window.Down(At(100));
        afterSet = ui.Host.CancelPress;
        ui.Window.Move(At(120));
        ui.Window.Up(At(120));
        Received("Started", "set 50", "set 60", "Cancelled");

        Point At(float along)
        {
            Rect bounds = UITest.BoundsOf(slider);
            return new Point(bounds.X + 9 + along, bounds.Y + 16);
        }
    }
}
