using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class RadioButtonTests
{
    private sealed class Model : Observable
    {
        public int Choice { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout CircleOf(Node row) => Find<StackLayout>(row, s => s.Parent != row && s.Children.Length > 0);

    [TestMethod]
    public void RadioButtonsBoundToOneValueSelectOnClickAndSpaceButNotEnterAndNeverDeselect()
    {
        var model = new Model { Choice = 0 };
        int selections = 0;
        RowLayout a = null!, b = null!;
        using var ui = Harness.Open(() => Column(
            a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0),
            b = RadioButton("B", () => model.Choice == 1, () => { selections++; model.Choice = 1; })).Padding(10));
        Color aSelected = QuadAt(ui, CircleOf(a)).Background;
        Color bUnselected = QuadAt(ui, CircleOf(b)).Background;
        Assert.AreNotEqual(aSelected, bUnselected);

        Click(ui, Find<TextNode>(b));
        Assert.AreEqual(1, model.Choice);
        ui.Window.Move(0, 0);
        Finish(ui);
        Assert.AreEqual(bUnselected, QuadAt(ui, CircleOf(a)).Background);
        Assert.AreEqual(aSelected, QuadAt(ui, CircleOf(b)).Background);
        Click(ui, b);
        Assert.AreEqual(1, selections, "clicking the selected button does not select it again");

        a.Focus();
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(1, model.Choice, "Enter is ignored");
        ui.Window.Press(Key.Space);
        Assert.AreEqual(0, model.Choice);
    }

    [TestMethod]
    public void StandaloneArrowsMoveFocusAmongSiblingsWrappingWithoutSelecting()
    {
        var model = new Model();
        RowLayout a = null!, b = null!, c = null!;
        using var ui = Harness.Open(() => Column(
            a = RadioButton("A", () => model.Choice == 0, () => model.Choice = 0),
            b = RadioButton("B", () => model.Choice == 1, () => model.Choice = 1).Enabled(false),
            c = RadioButton("C", () => model.Choice == 2, () => model.Choice = 2)));
        ui.Window.Tab();
        Assert.AreEqual(a, ui.Host.FocusedNode);
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(c, ui.Host.FocusedNode, "skips the disabled one");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(a, ui.Host.FocusedNode, "wraps");
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual(c, ui.Host.FocusedNode);
        Assert.AreEqual(0, model.Choice, "focus only");
    }

    [TestMethod]
    public void AGroupIsOneTabStopAndItsArrowsSelectWithoutWrapping()
    {
        var model = new Model { Choice = 1 };
        ColumnLayout group = null!;
        using var ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            group = RadioButtons(() => model.Choice, i => model.Choice = i, "A", "B", "C"),
            Button("After", () => { })));
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual(group.Children[1], ui.Host.FocusedNode, "Tab enters at the selected button");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(2, model.Choice, "selection follows focus");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(2, model.Choice, "no wrap");
        Assert.AreEqual(group.Children[2], ui.Host.FocusedNode);
        PressKey(ui, NamedKey.ArrowUp, KeyModifiers.Control);
        Assert.AreEqual(group.Children[1], ui.Host.FocusedNode, $"focused {System.Array.IndexOf(group.Children.ToArray(), ui.Host.FocusedNode)} choice {model.Choice}");
        Assert.AreEqual(2, model.Choice, "Control moves focus only");
        PressKey(ui, NamedKey.ArrowUp, KeyModifiers.Shift);
        Assert.AreEqual(0, model.Choice, "Shift changes nothing");
        ui.Window.Tab();
        Assert.AreEqual("After", ((TextNode)ui.Host.FocusedNode!.Children[0]).Content, "one stop");
    }

    [TestMethod]
    public void AGroupsDisabledButtonIsGreyedAndSkippedByTabArrowsAndClicks()
    {
        var model = new Model { Choice = -1 };
        var locked = new Signal<bool>(true);
        ColumnLayout group = null!;
        using var ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            group = RadioButtons(() => model.Choice, i => model.Choice = i, ["A", "B", "C"], i => i != 1 || !locked.Value)));
        Assert.IsFalse(group.Children[1].IsEnabled, "B is disabled");
        Click(ui, group.Children[1]);
        Assert.AreEqual(-1, model.Choice, "a disabled button ignores clicks");

        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual(group.Children[0], ui.Host.FocusedNode, "Tab enters at the first enabled button when none is selected");
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual(group.Children[2], ui.Host.FocusedNode, "the arrow skips the disabled one");
        Assert.AreEqual(2, model.Choice);

        locked.Value = false;
        Finish(ui);
        Assert.IsTrue(group.Children[1].IsEnabled, "isEnabled is tracked");
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual(1, model.Choice);
    }

    [TestMethod]
    public void AGroupOverAListFollowsItAndMovesInItsOrder()
    {
        var sizes = new StateList<(string Key, string Name)> { ("s", "Small"), ("l", "Large") };
        var selected = new Signal<string?>("s");
        using Harness ui = Harness.Open(() => RadioButtons(() => sizes, i => i.Key, i => i.Name, () => selected.Value, k => selected.Value = k,
            itemContainer: (i, button) => button.TestId(i.Key)));
        ui.Window.Tab();
        sizes.Insert(1, ("m", "Medium"));
        Finish(ui);
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual("m", selected.Value);
        Node medium = ui.Host.FocusedNode!;
        sizes[1] = ("m", "Middling");
        Finish(ui);
        Assert.AreSame(medium, ui.Host.FocusedNode, "a value replaced under its key keeps the button");
        Assert.AreSame(medium, ui.FindAccessible(SemanticRole.RadioButton, "Middling").Node);
        sizes.RemoveAt(0);
        Finish(ui);
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual("m", selected.Value, "the first now, without wrapping");
    }

    [TestMethod]
    public void ALabelFollowsStateOrShowsAnyContent()
    {
        var word = new Signal<string>("Yes");
        var selected = new Signal<int>(-1);
        using Harness ui = Harness.Open(() => RadioButtons(() => selected.Value, i => selected.Value = i,
            [Slot(() => word.Value), Slot(() => Icon(Glyphs.Clock), "Later")]));
        word.Value = "Ja";
        Finish(ui);
        ui.FindAccessible(SemanticRole.RadioButton, "Ja");
        Click(ui, ui.FindAccessible(SemanticRole.RadioButton, "Later").Node!);
        Assert.AreEqual(1, selected.Value);
    }
}
