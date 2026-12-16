using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Localization;

[TestClass]
public sealed class ControlCultureTests
{
    // TestPlatform has no preferred languages by default. CI also runs this under a German process culture:
    // without any platform preferences the controls must still show their English fallback.
    [TestMethod]
    public void TheNumberBoxCalendarAndTimePickerShowTheSameTextInEveryCulture()
    {
        NumberBoxNode box = null!;
        TimePickerNode time = null!;
        using var ui = Harness.Open(() => Column(
            box = NumberBox(1.5),
            CalendarView(new DateOnly(2025, 3, 15)),
            time = TimePicker(new TimeOnly(14, 5))), 400, 700);
        SemanticTree tree = Activate(ui);

        Assert.AreEqual("1.5", box.Field.Text);
        Assert.AreEqual("March 2025", Find<TextNode>(ui.Root, static t => t.Content.EndsWith("2025", StringComparison.Ordinal)).Content);
        Assert.AreEqual(6, FindElement(tree, SemanticRole.GridCell, "March 15, 2025").Properties.ColumnIndex);
        Assert.AreEqual(0, FindElement(tree, SemanticRole.ColumnHeader, "Sunday").Properties.ColumnIndex);
        Assert.AreEqual("2:05 PM", time.SemanticRecord!.Properties.Value);
    }
}
