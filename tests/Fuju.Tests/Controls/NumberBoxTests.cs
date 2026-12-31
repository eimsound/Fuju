using Fuju.Testing;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class NumberBoxTests
{
    [TestMethod]
    public void ItsNumberIsShapedWithTabularFigures()
    {
        using var ui = Harness.Open(() => Column(NumberBox(static () => 12, static _ => { })), 400, 300,
            configure: static p => ((TestTextSystem)p.TextSystem).Runs = []);
        Assert.IsTrue(ui.Text.Runs!.Exists(r => r.Features?.ValueOf("tnum") == 1), "figures of one width, so the number keeps its place as it changes");
    }

    [TestMethod]
    public void CompactButtonsStayOpenUnderThePointerAndCloseWhenItGoesOrTheyDo()
    {
        NumberBoxNode box = null!;
        Node other = null!;
        using var ui = Harness.Open(() => Column(
            box = NumberBox(static () => 12, static _ => { }, spinButtonPlacement: NumberBoxSpinButtonPlacement.Compact),
            other = Button("Other", static () => { })), 400, 300);
        box.Field.Focus();
        ui.Settle();
        TestWindow popup = MoveOverButtons();
        other.Focus();
        ui.Settle();
        Assert.IsTrue(box.Popup!.IsOpen, "the pointer is over the buttons");
        popup.Leave();
        ui.Settle();
        Assert.IsFalse(box.Popup.IsOpen);

        box.Field.Focus();
        ui.Settle();
        MoveOverButtons();
        box.SpinButtonPlacement = NumberBoxSpinButtonPlacement.Hidden;
        ui.Settle();
        box.SpinButtonPlacement = NumberBoxSpinButtonPlacement.Compact;
        other.Focus();
        ui.Settle();
        Assert.IsFalse(box.Popup.IsOpen, "the pointer left with the buttons it was over");

        TestWindow MoveOverButtons()
        {
            WindowHost host = ui.Host.OpenPopupHosts.Single();
            TestWindow window = ui.Platform.Windows[^1];
            window.Move(UITest.CenterOf(Find<IconNode>(host.Root!)));
            Assert.IsTrue(host.Root!.IsHovered);
            return window;
        }
    }

    [TestMethod]
    public void ACommaReadsOnlyAsAGroupSeparator()
    {
        var plain = new Signal<double>(0);
        var grouped = new Signal<double>(0);
        var expression = new Signal<double>(0);
        NumberBoxNode plainBox = null!;
        NumberBoxNode groupedBox = null!;
        NumberBoxNode expressionBox = null!;
        using var ui = Harness.Open(() => Column(
            plainBox = NumberBox(() => plain.Value, v => plain.Value = v),
            groupedBox = NumberBox(() => grouped.Value, v => grouped.Value = v, numberFormat: "N0"),
            expressionBox = NumberBox(() => expression.Value, v => expression.Value = v, acceptsExpression: true)), 400, 300);

        plainBox.Field.Focus();
        Assert.AreEqual(TextInputPurpose.Number, ui.Window.TextInput.Purpose);
        expressionBox.Field.Focus();
        Assert.AreEqual(TextInputPurpose.Text, ui.Window.TextInput.Purpose);
        Commit(ui, plainBox, "1.5");
        Assert.AreEqual(1.5, plain.Value);
        Commit(ui, plainBox, "1,5");
        Assert.AreEqual(1.5, plain.Value, "\"1,5\" is not 15.");
        Assert.AreEqual("1.5", plainBox.Field.Text);
        Commit(ui, plainBox, "1,234.5");
        Assert.AreEqual(1234.5, plain.Value);

        Commit(ui, groupedBox, "1234567");
        Assert.AreEqual("1,234,567", groupedBox.Field.Text);
        Commit(ui, groupedBox, "2,345,678");
        Assert.AreEqual(2345678, grouped.Value);

        Commit(ui, expressionBox, "1.5 * 2");
        Assert.AreEqual(3, expression.Value);
        Commit(ui, expressionBox, "2,75 + 1");
        Assert.AreEqual(3, expression.Value, "\"2,75\" is not 275.");
        Commit(ui, expressionBox, "1,000 + 0.5");
        Assert.AreEqual(1000.5, expression.Value);
    }

    [TestMethod]
    public void ItWritesAndReadsNumbersAsTheRegionDoes()
    {
        var value = new Signal<double>(1234.5);
        var locale = new Signal<UiLocale>(new UiLocale("de-DE", "de-DE"));
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => value.Value = v, acceptsExpression: true))
            .Provide(UiLocale.Key, locale), 400, 300);
        Finish(ui);
        Assert.AreEqual("1234,5", box.Field.Text);

        Commit(ui, box, "1,5");
        Assert.AreEqual(1.5, value.Value);
        Commit(ui, box, "1.234,25");
        Assert.AreEqual(1234.25, value.Value);
        Commit(ui, box, "1,5 * 2");
        Assert.AreEqual(3, value.Value);
        Commit(ui, box, "1.5");
        Assert.AreEqual(3, value.Value, "\".\" separates groups here, and \"1.5\" has no whole group.");

        value.Value = 0.5;
        Finish(ui);
        locale.Value = new UiLocale("fr-FR", "fr-FR");
        Finish(ui);
        Assert.AreEqual("0,5", box.Field.Text);
        Commit(ui, box, "1 234,5");
        Assert.AreEqual(1234.5, value.Value);
        locale.Value = new UiLocale("en-US", "en-US");
        Finish(ui);
        Assert.AreEqual("1234.5", box.Field.Text);
    }

    [TestMethod]
    public void AFormatterWritesAndReadsTheText()
    {
        var value = new Signal<double>(0.25);
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => value.Value = v)
            .Formatter(v => $"{v * 100:0} %", text => double.TryParse(text.TrimEnd('%', ' '), out double n) ? n / 100 : null)), 400, 300);
        Finish(ui);
        Assert.AreEqual("25 %", box.Field.Text);
        Commit(ui, box, "40 %");
        Assert.AreEqual(0.4, value.Value);
        Commit(ui, box, "lots");
        Assert.AreEqual(0.4, value.Value);
        Assert.AreEqual("40 %", box.Field.Text);
    }

    [TestMethod]
    public void AClearedBoxHasNoValue()
    {
        var value = new Signal<double>(7);
        int writes = 0;
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => { value.Value = v; writes++; })), 400, 300);

        Commit(ui, box, "");
        Assert.IsTrue(double.IsNaN(value.Value));
        Assert.AreEqual("", box.Field.Text);
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(1, writes, "An empty box says so once.");
    }

    [TestMethod]
    public void ValidationIsTheFieldsAndTheSpinButtonsStayBesideItsFrame()
    {
        var value = new Signal<double>(12);
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => value.Value = v)
            .Validation(() => value.Value > 8 ? Validation.Error("At most 8") : Validation.None)), 400, 300);
        Finish(ui);

        Assert.AreEqual(ValidationState.Error, box.Field.ValidationStatus.State);
        Assert.IsLessThan(box.Field.Bounds.Height, box.Field.FrameArea.Height);
        Assert.AreEqual(box.Field.FrameArea.Height, box.UpButton!.Bounds.Height);

        value.Value = 3;
        Finish(ui);
        Assert.AreEqual(Validation.None, box.ValidationStatus);
        Assert.AreEqual(box.Field.Bounds.Height, box.Field.FrameArea.Height);
    }

    [TestMethod]
    public void LimitsFormatAndButtonsFollowWhatTheyReadWhileShown()
    {
        var value = new Signal<double>(5);
        var maximum = new Signal<double>(10);
        var format = new Signal<string?>(null);
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() => Column(box = NumberBox(() => value.Value, v => value.Value = v)
            .Limits(static () => 0, () => maximum.Value)
            .Format(() => format.Value)), 400, 300);

        maximum.Value = 3;
        Commit(ui, box, "8");
        Assert.AreEqual(3, value.Value);
        format.Value = "F2";
        Finish(ui);
        Assert.AreEqual("3.00", box.Field.Text);

        box.SpinButtonPlacement = NumberBoxSpinButtonPlacement.Hidden;
        Finish(ui);
        Assert.IsFalse(box.UpButton!.IsVisible);
        box.SpinButtonPlacement = NumberBoxSpinButtonPlacement.Inline;
        Finish(ui);
        Assert.IsTrue(box.UpButton!.IsVisible);
    }

    [TestMethod]
    public void InlineButtonsStandBesideTheFieldUnderItsHeader()
    {
        NumberBoxNode box = null!;
        using var ui = Harness.Open(() =>
        {
            box = NumberBox(1);
            box.Field.Header("Quantity").HelpText("In stock");
            return Column(box);
        }, 400, 300);
        Finish(ui);

        Rect up = box.UpButton!.Bounds;
        float header = box.Field.Bounds.Height - up.Height;
        Assert.AreEqual(32, up.Height, "The button is as tall as the field's frame.");
        Assert.IsTrue(up.Y > box.Field.Bounds.Y && up.Bottom < box.Field.Bounds.Bottom, $"between the header and the description ({up}, {header})");
    }

    private static void Commit(Harness ui, NumberBoxNode box, string text)
    {
        box.Field.Focus();
        box.Field.Text = text;
        PressKey(ui, NamedKey.Enter);
    }
}
