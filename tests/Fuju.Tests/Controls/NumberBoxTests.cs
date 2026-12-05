using System.Globalization;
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
    public void ReadsAndShowsNumbersInItsCultureAndRejectsMisplacedGroupSeparators()
    {
        var german = new Signal<double>(0);
        var invariant = new Signal<double>(0);
        NumberBoxNode germanBox = null!;
        NumberBoxNode invariantBox = null!;
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            using var ui = Harness.Open(() => Column(
                germanBox = NumberBox(() => german.Value, v => german.Value = v, culture: TestCultures.German()),
                invariantBox = NumberBox(() => invariant.Value, v => invariant.Value = v)), 400, 200);

            Commit(ui, germanBox, "1,5");
            Assert.AreEqual(1.5, german.Value);
            Assert.AreEqual("1,5", germanBox.Field.Text);
            Commit(ui, germanBox, "1.234,5");
            Assert.AreEqual(1234.5, german.Value);
            Assert.AreEqual("1234,5", germanBox.Field.Text);
            Commit(ui, germanBox, "1.5");
            Assert.AreEqual(1234.5, german.Value, "A group separator out of place is invalid, not a thousand times the value.");
            Assert.AreEqual("1234,5", germanBox.Field.Text);

            // Built without a culture, the box reads the current one: here the invariant culture of the default configuration.
            Commit(ui, invariantBox, "1.5");
            Assert.AreEqual(1.5, invariant.Value);
            Commit(ui, invariantBox, "1,5");
            Assert.AreEqual(1.5, invariant.Value, "\"1,5\" is not 15.");
            Assert.AreEqual("1.5", invariantBox.Field.Text);
            Commit(ui, invariantBox, "1,234.5");
            Assert.AreEqual(1234.5, invariant.Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void ExpressionsReadNumbersInTheCulture()
    {
        var german = new Signal<double>(0);
        var invariant = new Signal<double>(0);
        NumberBoxNode germanBox = null!;
        NumberBoxNode invariantBox = null!;
        using var ui = Harness.Open(() => Column(
            germanBox = NumberBox(() => german.Value, v => german.Value = v, acceptsExpression: true, culture: TestCultures.German()),
            invariantBox = NumberBox(() => invariant.Value, v => invariant.Value = v, acceptsExpression: true, culture: CultureInfo.InvariantCulture)), 400, 200);

        Commit(ui, germanBox, "1,5 + 2,25 * 2");
        Assert.AreEqual(6, german.Value);
        Commit(ui, germanBox, "(1.000 + 0,5) * 2");
        Assert.AreEqual(2001, german.Value);
        Commit(ui, germanBox, "1.5 * 2");
        Assert.AreEqual(2001, german.Value);

        Commit(ui, invariantBox, "1.5 * 2");
        Assert.AreEqual(3, invariant.Value);
        Commit(ui, invariantBox, "2,75 + 1");
        Assert.AreEqual(3, invariant.Value, "\"2,75\" is not 275.");
    }

    private static void Commit(Harness ui, NumberBoxNode box, string text)
    {
        box.Field.Focus();
        box.Field.Text = text;
        PressKey(ui, NamedKey.Enter);
    }
}
