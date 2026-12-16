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

        // What the box writes reads back.
        Commit(ui, groupedBox, "1234567");
        Assert.AreEqual("1,234,567", groupedBox.Field.Text);
        Commit(ui, groupedBox, groupedBox.Field.Text);
        Assert.AreEqual(1234567, grouped.Value);

        Commit(ui, expressionBox, "1.5 * 2");
        Assert.AreEqual(3, expression.Value);
        Commit(ui, expressionBox, "2,75 + 1");
        Assert.AreEqual(3, expression.Value, "\"2,75\" is not 275.");
        Commit(ui, expressionBox, "1,000 + 0.5");
        Assert.AreEqual(1000.5, expression.Value);
    }

    private static void Commit(Harness ui, NumberBoxNode box, string text)
    {
        box.Field.Focus();
        box.Field.Text = text;
        PressKey(ui, NamedKey.Enter);
    }
}
