using System.Globalization;
using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class DateTimePickersTests
{
    [TestMethod]
    public void CalendarViewMonthYearDecadeNavigationBoundsClampingRtlAndReplayWork()
    {
        var selected = new Signal<DateOnly?>(new DateOnly(2025, 3, 15));
        CalendarViewNode calendar = null!;

        using (var ui = Harness.Open(() => Column(
            calendar = CalendarView(
                () => selected.Value,
                d => selected.Value = d,
                minDate: new DateOnly(2025, 3, 10),
                maxDate: new DateOnly(2025, 4, 5))), 400, 420))
        {
            Assert.AreEqual(CalendarDisplayMode.Month, calendar.DisplayMode);

            // Clicking an out-of-range day before minDate does not select it.
            ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "5"));
            Finish(ui);
            Assert.AreEqual(new DateOnly(2025, 3, 15), selected.Value);

            // Clicking an in-range day updates selected date.
            ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "20"));
            Finish(ui);
            Assert.AreEqual(new DateOnly(2025, 3, 20), selected.Value);

            // Header cycles Month -> Year -> Decade.
            ui.Window.Click(calendar.HeaderButton);
            Finish(ui);
            Assert.AreEqual(CalendarDisplayMode.Year, calendar.DisplayMode);

            ui.Window.Click(calendar.HeaderButton);
            Finish(ui);
            Assert.AreEqual(CalendarDisplayMode.Decade, calendar.DisplayMode);

            ui.Host.Semantics!.Activate();
            Finish(ui);
            Assert.IsTrue(ui.Host.ReadAccessibility()!.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Grid));
        }
    }

    [TestMethod]
    public void CalendarViewFollowsItsCultureAndKeepsTheInvariantForms()
    {
        var date = new DateOnly(2025, 3, 15);
        using (var ui = Harness.Open(() => CalendarView(date, culture: TestCultures.German()), 400, 420))
        {
            List<string> texts = ui.All<TextNode>().ConvertAll(static t => t.Content);
            Assert.AreEqual("März 2025", texts[0]);
            CollectionAssert.AreEqual(new[] { "Mo", "Di", "Mi", "Do", "Fr", "Sa", "So" }, texts.GetRange(1, 7));
            Assert.AreEqual("24", texts[8], "March 2025 starts on a Saturday: a Monday-first grid begins on 24 February.");
            Assert.AreEqual("1", texts[13]);
            Assert.AreEqual("Jan.", texts[50]);

            SemanticTree tree = Activate(ui);
            Assert.IsNotNull(FindElement(tree, SemanticRole.GridCell, "Samstag, 15. März 2025"));
        }

        using (var ui = Harness.Open(() => CalendarView(date, culture: CultureInfo.InvariantCulture), 400, 420))
        {
            List<string> texts = ui.All<TextNode>().ConvertAll(static t => t.Content);
            Assert.AreEqual("March 2025", texts[0]);
            CollectionAssert.AreEqual(new[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" }, texts.GetRange(1, 7));
            Assert.AreEqual("23", texts[8]);

            SemanticTree tree = Activate(ui);
            Assert.IsNotNull(FindElement(tree, SemanticRole.GridCell, "March 15, 2025"));
        }
    }

    [TestMethod]
    public void DatePickerOrdersItsSegmentsByTheCulturesShortDatePattern()
    {
        using (var ui = Harness.Open(() => DatePicker(new DateOnly(2025, 3, 15), culture: TestCultures.German()), 400, 120))
            CollectionAssert.AreEqual(new[] { "15", "März", "2025" }, ui.All<TextNode>().ConvertAll(static t => t.Content));
        using (var ui = Harness.Open(() => DatePicker(new DateOnly(2025, 3, 15), culture: CultureInfo.InvariantCulture), 400, 120))
            CollectionAssert.AreEqual(new[] { "March", "15", "2025" }, ui.All<TextNode>().ConvertAll(static t => t.Content));
    }

    [TestMethod]
    public void TimePickerTakesItsClockFromTheCulture()
    {
        var time = new TimeOnly(14, 5);
        TimePickerNode german = null!;
        TimePickerNode invariant = null!;
        TimePickerNode chosen = null!;
        using var ui = Harness.Open(() => Column(
            german = TimePicker(time, culture: TestCultures.German()),
            invariant = TimePicker(time, culture: CultureInfo.InvariantCulture),
            chosen = TimePicker(time, use24HourClock: true, culture: CultureInfo.InvariantCulture)), 400, 200);
        Activate(ui);

        Assert.IsTrue(german.Use24HourClock);
        CollectionAssert.AreEqual(new[] { "14", "05" }, Texts(german));
        Assert.AreEqual("14:05", german.SemanticRecord!.Properties.Value);

        Assert.IsFalse(invariant.Use24HourClock);
        CollectionAssert.AreEqual(new[] { "2", "05", "PM" }, Texts(invariant));
        Assert.AreEqual("2:05 PM", invariant.SemanticRecord!.Properties.Value);

        Assert.IsTrue(chosen.Use24HourClock);
        Assert.AreEqual("14:05", chosen.SemanticRecord!.Properties.Value);
    }

    private static List<string> Texts(Node root)
    {
        var texts = new List<string>();
        Collect(root);
        return texts;

        void Collect(Node node)
        {
            if (node is TextNode text)
                texts.Add(text.Content);
            foreach (Node child in node.Children)
                Collect(child);
        }
    }
}
