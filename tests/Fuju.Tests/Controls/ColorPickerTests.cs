using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ColorPickerTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void ThePartsStandAloneAndTheSlidersTakeSteps()
    {
        var color = new Signal<HsvColor>(new HsvColor(100, 0.5, 0.5));
        var phases = new List<DragPhase>();
        var steps = new List<double>();
        CanvasNode spectrum = null!, hue = null!, value = null!;
        TextEditorNode hex = null!;
        using var ui = Harness.Open(() => Column(
            spectrum = ColorSpectrum(() => color.Value, c => color.Value = c, ColorSpectrumComponents.HueSaturation, ColorSpectrumShape.Ring,
                onDrag: e => phases.Add(e.Phase)).Width(200),
            hue = ColorSlider(ColorChannel.Hue, () => color.Value, c => color.Value = c),
            value = ColorSlider(ColorChannel.Value, () => color.Value, c => color.Value = c).OnStep(steps.Add),
            hex = ColorHexBox(() => color.Value.ToColor(), c => color.Value = HsvColor.FromColor(c, color.Value), isAlphaEnabled: false))
            .Width(200), 400, 500);

        hue.Focus();
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual(101, color.Value.Hue, 1e-9);
        PressKey(ui, NamedKey.PageUp);
        Assert.AreEqual(111, color.Value.Hue, 1e-9);
        value.Focus();
        PressKey(ui, NamedKey.ArrowRight);
        PressKey(ui, NamedKey.PageDown);
        CollectionAssert.AreEqual(new[] { 1.0, -10.0 }, steps);
        Assert.AreEqual(0.5, color.Value.Value);

        // Straight up from the ring's centre to its edge: a quarter turn of hue, full saturation.
        Point center = UITest.CenterOf(spectrum);
        ui.Window.Down(center);
        ui.Window.Move(new Point(center.X, center.Y - 100));
        ui.Window.Up(new Point(center.X, center.Y - 100));
        Finish(ui);
        Assert.AreEqual(90, color.Value.Hue, 0.5);
        Assert.AreEqual(1, color.Value.Saturation, 0.01);
        Assert.AreEqual(DragPhase.Started, phases[0]);
        Assert.AreEqual(DragPhase.Ended, phases[^1]);

        hex.Focus();
        hex.Text = "00F";
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(240, color.Value.Hue, 1e-9);
        Assert.AreEqual("#0000FF", hex.Text);
    }

    [TestMethod]
    public void APickersSectionsRangesAndSpectrumChangeWhileShown()
    {
        var color = new Signal<Color>(Color.Rgb(255, 0, 0));
        ColorPickerNode picker = null!;
        using var ui = Harness.Open(() => Column(picker = ColorPicker(() => color.Value, c => color.Value = c,
            isAlphaEnabled: false, isHexInputVisible: false, isChannelInputsVisible: false)), 700, 700);
        Assert.IsNull(picker.HexField);
        Assert.IsNull(picker.RedBox);
        Assert.IsNull(picker.AlphaSlider);

        picker.IsHexInputVisible = true;
        picker.IsChannelInputsVisible = true;
        picker.IsAlphaEnabled = true;
        Finish(ui);
        Assert.AreEqual("#FFFF0000", picker.HexField!.Text);
        Assert.IsTrue(picker.AlphaBox!.IsEffectivelyVisible);
        color.Value = Color.Rgb(0, 255, 0); // What was made late follows the colour too.
        Finish(ui);
        Assert.AreEqual("#FF00FF00", picker.HexField.Text);
        Assert.AreEqual("255", picker.GreenBox!.Field.Text);

        picker.IsMoreButtonVisible = true;
        Finish(ui);
        Assert.IsFalse(picker.HexField.IsEffectivelyVisible);
        Click(ui, Find<TextNode>(picker, t => t.Content == "More"));
        Assert.IsTrue(picker.HexField.IsEffectivelyVisible);

        Assert.AreEqual(picker.HueSlider.Bounds.Width, picker.AlphaSlider!.Bounds.Width);
        picker.SpectrumComponents = ColorSpectrumComponents.HueValue;
        picker.ValueRange(0, 0.5).SaturationRange(0, 0.25);
        SemanticTree tree = ui.Host.Semantics!;
        tree.Activate();
        Finish(ui);
        Assert.IsTrue(tree.Perform(FindElement(tree, SemanticRole.Slider, "Saturation").Id, new SemanticActionRequest(SemanticAction.SetValue) { Number = 80 }));
        Finish(ui);
        Assert.AreEqual(0.25, picker.Saturation, 1e-9);

        float tall = picker.Bounds.Height;
        picker.Orientation = Orientation.Horizontal;
        Finish(ui);
        Assert.IsLessThan(tall, picker.Bounds.Height);
        Assert.IsGreaterThan(picker.Spectrum.Bounds.Width, picker.Bounds.Width);

        picker.IsAlphaEnabled = false;
        Finish(ui);
        Assert.IsNull(picker.AlphaSlider);
        Assert.AreEqual(1f, color.Value.A);
        Assert.AreEqual(7, picker.HexField.Text.Length);
    }
}
