using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class CheckBoxTests
{
    private sealed class Model : Observable
    {
        public bool Done { get => Get(ref field); set => Set(ref field, value); }

        public bool? Tri { get => Get(ref field); set => Set(ref field, value); }

        public bool Enabled { get => Get(ref field); set => Set(ref field, value); } = true;
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Harness Ui, RowLayout Box, Model Model) Open(bool threeState = false, float scale = 1, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        var model = new Model();
        RowLayout box = null!;
        Harness ui = Harness.Open(() => Column(
                box = (threeState ? CheckBox("Tri", () => model.Tri, v => model.Tri = v) : CheckBox("Done", () => model.Done, v => model.Done = v))
                    .Enabled(() => model.Enabled))
            .Padding(10).Direction(direction), scale: scale);
        return (ui, box, model);
    }

    private static StackLayout BoxOf(RowLayout row) => (StackLayout)row.Children[0].Children[0];

    [TestMethod]
    public void SpaceTogglesOnReleaseEnterDoesNothingAndTheKeypadSetsTheValue()
    {
        var (ui, row, model) = Open();
        using (ui)
        {
            ui.Window.Tab();
            Assert.AreEqual(row, ui.Host.FocusedNode);
            ui.Window.KeyDown(Key.Space);
            Finish(ui);
            Assert.IsFalse(model.Done, "not on the press");
            AssertColor(Light(FluentColors.ControlAltFillColorQuarternary), QuadAt(ui, BoxOf(row)).Background, "pressed while held");
            ui.Window.KeyUp(Key.Space);
            Assert.IsTrue(model.Done);

            ui.Window.Press(Key.Enter);
            Assert.IsTrue(model.Done, "Enter is ignored, as by WinUI's checkbox");

            ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadSubtract, '-', KeyModifiers.None));
            Assert.IsFalse(model.Done);
            ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.NumpadAdd, '+', KeyModifiers.None));
            Assert.IsTrue(model.Done);
        }
    }

    [TestMethod]
    public void AThreeStateCheckboxCyclesUncheckedCheckedIndeterminate()
    {
        var (ui, row, model) = Open(threeState: true);
        using (ui)
        {
            model.Tri = false;
            Finish(ui);
            Click(ui, row);
            Assert.AreEqual(true, model.Tri);
            Click(ui, row);
            Assert.IsNull(model.Tri);
            Click(ui, row);
            Assert.AreEqual(false, model.Tri);

            model.Tri = null;
            ui.Window.Move(1000, 1000);
            Step(ui, 1);
            StackLayout box = BoxOf(row);
            var glyph = (Fuju.Fluent.CheckGlyphNode)box.Children[0];
            Assert.IsNull(glyph.State, "the dash shows");
            Assert.IsFalse(glyph.IsAnimating, "to indeterminate there is no animation");
            Finish(ui);
            AssertColor(Light(FluentColors.AccentFillColorDefault), QuadAt(ui, box).Background);
        }
    }

    [TestMethod]
    public void AnyContentKeepsTheLabelsPlaceAndAClickOnItToggles()
    {
        var done = new Signal<bool>(false);
        RowLayout text = null!, content = null!;
        using var ui = Harness.Open(() => Column(
            text = CheckBox("Done", () => done.Value, v => done.Value = v),
            content = CheckBox(Slot(() => Row(Text("Done"))), () => done.Value, v => done.Value = v)).Padding(10));
        Finish(ui);
        Node plain = Find<TextNode>(text), custom = Find<TextNode>(content);
        Assert.AreEqual(plain.BoundsInWindow.X + 8, custom.BoundsInWindow.X, 0.01f, "8 px after the box, which the label's node includes");
        Assert.AreEqual(plain.BoundsInWindow.Y - text.BoundsInWindow.Y, custom.BoundsInWindow.Y - content.BoundsInWindow.Y, 0.01f, "on the same baseline");
        Assert.AreEqual(text.Bounds.Size, content.Bounds.Size);

        Click(ui, custom);
        Assert.IsTrue(done.Value);
    }

    [TestMethod]
    public void ACheckBoxIsNamedByItsTrackedLabelOrTheTextOfItsContent()
    {
        var label = new Signal<string>("Done");
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            CheckBox(Slot(() => label.Value), () => false, _ => { }),
            CheckBox(Slot(() => Row(Icon(Glyphs.Search), Text("Indexed"))), () => (bool?)null, _ => { })), new Size(300, 200));
        label.Value = "Fertig";
        ui.RunUntilIdle();
        ui.FindAccessible(Fuju.Accessibility.SemanticRole.CheckBox, "Fertig");
        ui.FindAccessible(Fuju.Accessibility.SemanticRole.CheckBox, "Indexed");
    }

    [TestMethod]
    public void TheCheckGlyphOnItsOwnDrawsItselfOn()
    {
        var state = new Signal<bool?>(false);
        Node glyph = null!;
        using var ui = Harness.Open(() => Column(glyph = CheckGlyph(() => state.Value)));
        state.Value = true;
        Step(ui, 1);
        Assert.IsTrue(((Fuju.Fluent.CheckGlyphNode)glyph).IsAnimating);
        Finish(ui);
        Assert.AreEqual(new Size(15, 15), glyph.Bounds.Size);
    }
}
