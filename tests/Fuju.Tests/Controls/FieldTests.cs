using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The title, validation message and description around controls: a field's, a combo box's and the pickers'.</summary>
[TestClass]
public sealed class FieldTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void AFieldNamesDescribesAndInvalidatesAnyControl()
    {
        var accepts = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Field(Slider(static () => 3, static _ => { })).Header("Volume").HelpText("Of the alarm").Validation(Validation.Error("Too loud")),
            Field(CheckBox("I accept", () => accepts.Value, v => accepts.Value = v)).Header("Terms")
                .Validation(() => accepts.Value ? Validation.None : Validation.Error("Accept the terms")),
            Field(RadioButtons(static () => 0, static _ => { }, "A", "B")).Header("Grade").Validation(Validation.Warning("Check it")),
            Field(ColorPicker(Color.Rgb(200, 0, 0))).Header("Fill").Validation(Validation.Error("Too bright"))), 600, 900);
        SemanticTree tree = ui.Host.Semantics!;
        tree.Activate();
        Finish(ui);

        AccessibleElement volume = Read(ui, SemanticRole.Slider, "Volume");
        Assert.IsTrue(volume.IsInvalid);
        Assert.AreEqual("Too loud Of the alarm", volume.Description);
        AccessibleElement terms = Read(ui, SemanticRole.CheckBox, "I accept");
        Assert.IsTrue(terms.IsInvalid, "its own label stays its name");
        Assert.AreEqual("Terms Accept the terms", terms.Description);
        Assert.AreEqual("Check it", Read(ui, SemanticRole.RadioGroup, "Grade").Description);
        Assert.IsTrue(Read(ui, SemanticRole.Group, "Fill").IsInvalid);

        accepts.Value = true;
        Finish(ui);
        terms = Read(ui, SemanticRole.CheckBox, "I accept");
        Assert.IsFalse(terms.IsInvalid);
        Assert.AreEqual("Terms", terms.Description);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AComboBoxsTitleAndDescriptionStandAroundItsFrameWhichAloneOpensIt(bool rtl)
    {
        ComboBoxNode<string, string> box = null!;
        using var ui = Harness.Open(() => Column(box = ComboBox(static () => "One", static _ => { }, ["One", "Two"])
            .Header("Count").HelpText("How many of them you would like to have").Validation(Validation.Error("No")).Width(300))
            .Direction(rtl ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight), 600, 500);
        TextNode title = Find<TextNode>(box, t => t.Content == "Count"), help = Find<TextNode>(box, t => t.Content.StartsWith("How", StringComparison.Ordinal));
        TextNode message = Find<TextNode>(box, t => t.Content == "No");
        Rect outer = box.BoundsInWindow, frame = new(outer.X, outer.Y + box.FrameArea.Y, box.FrameArea.Width, box.FrameArea.Height);
        Assert.AreEqual(32, frame.Height);
        Assert.AreEqual(frame.Y - 8, title.BoundsInWindow.Bottom);
        Assert.IsTrue(message.BoundsInWindow.Y >= frame.Bottom && help.BoundsInWindow.Y >= message.BoundsInWindow.Bottom);
        Assert.AreEqual(rtl ? frame.Right : frame.X, rtl ? title.BoundsInWindow.Right : title.BoundsInWindow.X, "at the start");
        Assert.AreEqual(rtl ? frame.Right : frame.X, rtl ? help.BoundsInWindow.Right : help.BoundsInWindow.X);
        Rect icon = Find<IconNode>(message.Parent!).BoundsInWindow;
        Assert.AreEqual(rtl ? frame.Right : frame.X, rtl ? icon.Right : icon.X);

        Click(ui, title);
        Assert.IsFalse(box.IsDropDownOpen);
        ui.Window.Click(frame.X + 20, frame.Y + 10);
        Finish(ui);
        Assert.IsTrue(box.IsDropDownOpen);

        SemanticTree tree = ui.Host.Semantics!;
        tree.Activate();
        Finish(ui);
        AccessibleElement element = Read(ui, SemanticRole.ComboBox, "Count");
        Assert.AreEqual("No How many of them you would like to have", element.Description);
    }

    private static AccessibleElement Read(Harness ui, SemanticRole role, string name) =>
        ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Role == role && e.Name == name);
}
