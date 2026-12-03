using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class InputPickersAndPagersTests
{
    [TestMethod]
    public void ColorPickerSyncsHexChannelSlidersSpectrumSemanticsAndReplays()
    {
        var color = new Signal<Color>(Color.Rgba(64, 128, 255, 255));
        ColorPickerNode picker = null!;

        using var ui = Harness.Open(() => Column(
            picker = ColorPicker(
                () => color.Value,
                c => color.Value = c,
                isAlphaEnabled: true,
                isHexInputVisible: true,
                isChannelInputsVisible: true)).Padding(8), 460, 560);

        Assert.AreEqual("#FF4080FF", picker.HexField!.Text);
        AssertSameAsFullRepaint(ui, "ColorPicker initial");

        // Hex edit updates CurrentColor and RedBox.
        picker.HexField.Focus();
        Finish(ui);
        picker.HexField.Text = "#80102030";
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(16, (byte)Math.Round(color.Value.R * 255));
        Assert.AreEqual(32, (byte)Math.Round(color.Value.G * 255));
        Assert.AreEqual(48, (byte)Math.Round(color.Value.B * 255));
        Assert.AreEqual(128, (byte)Math.Round(color.Value.A * 255));

        // Keyboard adjustment on HueSlider and AlphaSlider mutates colour.
        Color beforeHue = picker.CurrentColor;
        picker.HueSlider.Focus();
        Finish(ui);
        PressKey(ui, NamedKey.ArrowRight);
        picker.AlphaSlider!.Focus();
        Finish(ui);
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreNotEqual(beforeHue, picker.CurrentColor);

        // Accessibility contract exposes group, canvas spectrum, image preview, and sliders.
        ui.Host.Semantics!.Activate();
        Finish(ui);
        var elements = ui.Host.ReadAccessibility()!.DescendantsAndSelf().ToArray();
        Assert.IsTrue(elements.Any(e => e.Role == SemanticRole.Canvas && e.Name == "Color spectrum"));
        Assert.IsTrue(elements.Any(e => e.Role == SemanticRole.Image && e.Name == "Color preview"));
        Assert.IsGreaterThanOrEqualTo(2, elements.Count(e => e.Role == SemanticRole.Slider));
        AssertSameAsFullRepaint(ui, "ColorPicker after adjustments");
    }

    [TestMethod]
    public void NumberBoxClampsStepsWithButtonsAndKeysAndRevertsInvalidText()
    {
        var value = new Signal<double>(50);
        NumberBoxNode box = null!;

        using var ui = Harness.Open(() => Column(
            box = NumberBox(
                () => value.Value,
                v => value.Value = v,
                minimum: 0,
                maximum: 100,
                smallChange: 5,
                largeChange: 25,
                spinButtonPlacement: NumberBoxSpinButtonPlacement.Inline)).Padding(8), 320, 160);

        Assert.AreEqual("50", box.Field.Text);
        AssertSameAsFullRepaint(ui, "NumberBox initial");

        // Inline spin buttons step by SmallChange.
        ui.Window.Click(box.UpButton!);
        Finish(ui);
        Assert.AreEqual(55d, value.Value);
        ui.Window.Click(box.DownButton!);
        Finish(ui);
        Assert.AreEqual(50d, value.Value);

        // Keyboard PageUp/PageDown/Up/Down step and clamp at bounds.
        box.Field.Focus();
        Finish(ui);
        PressKey(ui, NamedKey.PageUp);
        Assert.AreEqual(75d, value.Value);
        PressKey(ui, NamedKey.PageUp);
        Assert.AreEqual(100d, value.Value);
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual(100d, value.Value, "clamped at Maximum");

        // Invalid text reverts to previous valid numeric text on commit.
        box.Field.Text = "not-a-number";
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(100d, value.Value);
        Assert.AreEqual("100", box.Field.Text);
    }

    [TestMethod]
    public void PipsPagerNavigatesSlidesWindowMirrorsRtlAndReplays()
    {
        var pages = new Signal<int>(9);
        var current = new Signal<int>(0);
        PipsPagerNode pager = null!;

        using (var ui = Harness.Open(() => Column(
            pager = PipsPager(
                () => pages.Value,
                () => current.Value,
                i => current.Value = i,
                maxVisiblePips: 5,
                previousButtonVisibility: PipsPagerButtonVisibility.Visible,
                nextButtonVisibility: PipsPagerButtonVisibility.Visible)).Padding(8), 320, 140))
        {
            AssertSameAsFullRepaint(ui, "PipsPager initial");

            ui.Window.Click(pager.NextButton);
            Finish(ui);
            Assert.AreEqual(1, current.Value);

            pager.Focus();
            Finish(ui);
            for (int i = 0; i < 6; i++)
                PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(7, current.Value);

            ui.Window.Click(pager.PreviousButton);
            Finish(ui);
            Assert.AreEqual(6, current.Value);
            AssertSameAsFullRepaint(ui, "PipsPager after window slide");
        }

        // RTL mirrors Next/Previous buttons and ArrowLeft advances.
        var rtlPage = new Signal<int>(1);
        PipsPagerNode rtlPager = null!;
        using (var ui = Harness.Open(() => Column(
            rtlPager = PipsPager(
                () => 4,
                () => rtlPage.Value,
                i => rtlPage.Value = i,
                previousButtonVisibility: PipsPagerButtonVisibility.Visible,
                nextButtonVisibility: PipsPagerButtonVisibility.Visible)).Direction(LayoutDirection.RightToLeft), 320, 140))
        {
            Assert.IsGreaterThan(
                rtlPager.NextButton.BoundsInWindow.Left,
                rtlPager.PreviousButton.BoundsInWindow.Left,
                "Previous sits on the right side in RTL");
            rtlPager.Focus();
            Finish(ui);
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(2, rtlPage.Value, "ArrowLeft advances page in RTL");
        }
    }
}
