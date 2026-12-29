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
public sealed class DateTimePickersTests
{
    [TestMethod]
    public void CalendarViewHonoursTheMinimumDateAndNavigatesFromMonthToYearToDecade()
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
    public void ADayTheTestRefusesIsDisabledAndTheArrowsPassOverIt()
    {
        var selected = new Signal<DateOnly?>(new DateOnly(2025, 3, 14)); // A Friday.
        var booked = new Signal<bool>(false);
        CalendarViewNode calendar = null!;
        using var ui = Harness.Open(() => Column(calendar = CalendarView(() => selected.Value, d => selected.Value = d)
            .SelectableDates(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !(booked.Value && d.Day == 18))), 400, 420);
        Finish(ui);

        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "15"));
        Finish(ui);
        Assert.AreEqual(new DateOnly(2025, 3, 14), selected.Value, "a Saturday is not chosen");

        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "14"));
        Finish(ui);
        PressKey(ui, NamedKey.ArrowRight);
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(new DateOnly(2025, 3, 17), selected.Value, "from Friday to Monday");

        booked.Value = true;
        Finish(ui);
        PressKey(ui, NamedKey.ArrowRight);
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(new DateOnly(2025, 3, 19), selected.Value, "a date refused since the calendar was made is passed over");
    }

    [TestMethod]
    public void TheWeekStartsOnSundayUnlessSetOrTakenFromTheRegion()
    {
        var locale = new Signal<UiLocale>(new UiLocale("en-US", "en-US"));
        CalendarViewNode calendar = null!;
        using var ui = Harness.Open(() => Column(calendar = CalendarView(new DateOnly(2025, 3, 15)))
            .Provide(UiLocale.Key, locale), 400, 420);
        Finish(ui);
        Assert.AreEqual("Su", FirstHeading(calendar));

        calendar.StartsWeekOn(DayOfWeek.Monday);
        Finish(ui);
        Assert.AreEqual("Mo", FirstHeading(calendar));
        // 1 March 2025 is a Saturday: the sixth column of a week that starts on Monday.
        TextNode first = Find<TextNode>(ui.Root, t => t.Content == "1");
        TextNode third = Find<TextNode>(ui.Root, t => t.Content == "3");
        Assert.IsTrue(first.Parent!.Bounds.X > third.Parent!.Bounds.X);

        calendar.StartsWeekAsRegion();
        locale.Value = new UiLocale("de-DE", "de-DE");
        Finish(ui);
        Assert.AreEqual(DayOfWeek.Monday, calendar.FirstDayOfWeek);
        locale.Value = new UiLocale("en-US", "en-US");
        Finish(ui);
        Assert.AreEqual("Su", FirstHeading(calendar));
    }

    [TestMethod]
    public void TheDateRangeFollowsWhatItReads()
    {
        var start = new Signal<DateOnly?>(new DateOnly(2025, 3, 10));
        var selected = new Signal<DateOnly?>(new DateOnly(2025, 3, 20));
        CalendarViewNode calendar = null!;
        using var ui = Harness.Open(() => Column(calendar = CalendarView(() => selected.Value, d => selected.Value = d)
            .DateRange(() => start.Value, static () => null)), 400, 420);
        Finish(ui);

        start.Value = new DateOnly(2025, 3, 18);
        Finish(ui);
        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "12"));
        Finish(ui);
        Assert.AreEqual(new DateOnly(2025, 3, 20), selected.Value);

        start.Value = new DateOnly(2025, 6, 2);
        Finish(ui);
        Assert.AreEqual(6, calendar.DisplayDate.Month, "the display moves into the range");
    }

    [TestMethod]
    public void SeveralDatesAreSelectedByTheApplicationsTest()
    {
        var chosen = new Signal<DateOnly[]>([new DateOnly(2025, 3, 12)]);
        CalendarViewNode calendar = null!;
        using var ui = Harness.Open(() => Column(calendar = CalendarView(
            d => chosen.Value.Contains(d),
            d => chosen.Value = chosen.Value.Contains(d) ? chosen.Value.Where(c => c != d).ToArray() : [.. chosen.Value, d])), 400, 420);
        calendar.DisplayDate = new DateOnly(2025, 3, 1);
        Finish(ui);

        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "14"));
        Finish(ui);
        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "12"));
        Finish(ui);
        CollectionAssert.AreEqual(new[] { new DateOnly(2025, 3, 14) }, chosen.Value);
        Assert.IsTrue(calendar.IsDateSelected(new DateOnly(2025, 3, 14)));
    }

    private static string FirstHeading(CalendarViewNode calendar) =>
        Find<TextNode>(calendar, t => t.Content.Length == 2 && char.IsLetter(t.Content[0]) && t.IsEffectivelyVisible).Content;
}
