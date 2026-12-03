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
            var seen = new List<bool?>();
            for (int i = 0; i < 4; i++)
            {
                Click(ui, row);
                seen.Add(model.Tri);
            }

            CollectionAssert.AreEqual(new bool?[] { true, null, false, true }, seen);
            model.Tri = null;
            ui.Window.Move(1000, 1000);
            Finish(ui);
            StackLayout box = BoxOf(row);
            AssertColor(Light(FluentColors.AccentFillColorDefault), QuadAt(ui, box).Background);
            var glyph = (Fuju.Fluent.CheckGlyphNode)box.Children[0];
            Assert.IsNull(glyph.State, "the dash shows");
            Assert.IsFalse(glyph.IsAnimating, "to indeterminate there is no animation");
        }
    }
}
