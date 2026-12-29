using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class DateTimePickersTests
{
    [TestMethod]
    public void APickersValidationShowsBelowItsFrameAndItsFlyoutStillOpensAtTheFrame()
    {
        var date = new Signal<DateOnly?>(null);
        CalendarDatePickerNode calendar = null!;
        DatePickerNode parts = null!;
        TimePickerNode time = null!;
        Validation Check() => date.Value is null ? Validation.Error("Choose a date") : Validation.None;
        using var ui = Harness.Open(() => Column(
            calendar = CalendarDatePicker(() => date.Value, d => date.Value = d).Validation(Check),
            parts = DatePicker(() => date.Value, d => date.Value = d).Validation(Check),
            time = TimePicker(new TimeOnly(9, 30)).Validation(Validation.Warning("Outside opening hours")))
            .AlignItems(Align.Start), 500, 600);
        Finish(ui);

        ui.Host.Semantics!.Activate();
        Finish(ui);
        foreach (Node picker in (Node[])[calendar, parts])
        {
            Assert.IsLessThan(picker.Bounds.Height, picker.FrameArea.Height, "the message is below the frame");
            AccessibleElement element = ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Node == picker);
            Assert.IsTrue(element.IsInvalid);
            Assert.AreEqual("Choose a date", element.Description);
            Assert.IsFalse(element.Name?.Contains("Choose", StringComparison.Ordinal) == true, "the message is no part of the name");
        }

        AccessibleElement warned = ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Node == time);
        Assert.IsFalse(warned.IsInvalid, "a warning is not an error");
        Assert.AreEqual("Outside opening hours", warned.Description);

        ui.Window.Click(Find<TextNode>(calendar, t => t.Content == "Choose a date"));
        Finish(ui);
        Assert.IsFalse(calendar.IsOpen, "a click on the message is not one on the picker");

        ui.Window.Click(calendar.Children[0]);
        Finish(ui);
        Assert.IsTrue(calendar.IsOpen);
        Assert.AreSame(calendar.Children[0], calendar.Popup.Options.Anchor);
        Assert.AreEqual(calendar.FrameArea.Height, calendar.Children[0].Bounds.Height);
        calendar.Close();

        date.Value = new DateOnly(2025, 3, 14);
        Finish(ui);
        Assert.AreEqual(calendar.Bounds.Height, calendar.FrameArea.Height, "no message, no room taken");
        AccessibleElement valid = ui.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Node == calendar);
        Assert.IsFalse(valid.IsInvalid);
        Assert.IsTrue(string.IsNullOrEmpty(valid.Description));
    }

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

    [TestMethod]
    public void AnUnsetDateSaysItsFieldsAndAcceptingWritesTheColumnsShown()
    {
        var date = new Signal<DateOnly?>(null);
        DatePickerNode picker = null!;
        using var ui = Harness.Open(() => Column(picker = DatePicker(() => date.Value, d => date.Value = d, 2000, 2040)), 500, 600);
        Find<TextNode>(picker, t => t.Content == "month");
        Find<TextNode>(picker, t => t.Content == "year");

        date.Value = new DateOnly(2030, 4, 17);
        picker.VisibleColumns(day: false).ColumnFormats(month: "MM", year: "yy");
        Finish(ui);
        Find<TextNode>(picker, t => t.Content == "04" && t.IsEffectivelyVisible);
        Find<TextNode>(picker, t => t.Content == "30" && t.IsEffectivelyVisible);
        TextNode day = Find<TextNode>(picker, t => t.Content == "17");
        Assert.IsFalse(day.IsEffectivelyVisible);

        picker.Open();
        ui.Settle(); // The popup's frames too: a row far down a column is reached after a layout.
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight)); // Past the hidden day, to the year.
        ui.Settle();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Settle();
        Assert.AreEqual("31", Find<TextNode>(popup.FocusedNode!).Content);
        SemanticTree tree = popup.Semantics!;
        tree.Activate();
        Finish(ui);
        Assert.IsTrue(tree.Perform(FindElement(tree, SemanticRole.Button, "Accept").Id, new SemanticActionRequest(SemanticAction.Click)));
        Finish(ui);
        Assert.AreEqual(new DateOnly(2031, 4, 17), date.Value);
    }

    [TestMethod]
    public void AColumnOfItsOwnReachesRowsNotYetBuiltAndPassesOverDisabledOnes()
    {
        var selected = new Signal<int>(0);
        PickerColumnNode column = null!;
        using var ui = Harness.Open(() => Column(column = PickerColumn(static () => 1000, static i => $"item {i}",
            () => selected.Value, i => selected.Value = i, static (i, item) =>
            {
                item.TestId("row-" + i);
                if (i == 1)
                    item.IsEnabled = false;
            })), 400, 500);
        Finish(ui);
        column.FocusSelected();
        Finish(ui);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Finish(ui);
        Assert.AreEqual(2, selected.Value);
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Finish(ui);
        Assert.AreEqual(999, selected.Value);
        Assert.AreEqual("item 999", Find<TextNode>(ui.Host.FocusedNode!).Content);
        ui.Window.Press(Key.FromNamed(NamedKey.PageUp));
        Finish(ui);
        Assert.AreEqual("item 994", Find<TextNode>(ui.Host.FocusedNode!).Content);
    }

    private static string FirstHeading(CalendarViewNode calendar) =>
        Find<TextNode>(calendar, t => t.Content.Length == 2 && char.IsLetter(t.Content[0]) && t.IsEffectivelyVisible).Content;

    [TestMethod]
    public void DayCellsShowWhatIsReadForTheirDateAndAPlaceholderMayBeContent()
    {
        var booked = new Signal<bool>(false);
        CalendarViewNode calendar = null!;
        CalendarDatePickerNode picker = null!;
        using var ui = Harness.Open(() => Column(
            calendar = CalendarView(new DateOnly(2030, 4, 17)),
            picker = CalendarDatePicker(placeholder: Slot(() => Text("Any day"), "Whenever"))), 500, 600);
        calendar.DayContent(d => booked.Value && d == new DateOnly(2030, 4, 20) ? "Full" : null);
        Finish(ui);
        Assert.IsNull(TryFind<TextNode>(calendar, t => t.Content == "Full"));

        booked.Value = true;
        Finish(ui);
        Assert.IsNotNull(TryFind<TextNode>(calendar, t => t.Content == "Full"));
        calendar.DisplayDate = new DateOnly(2030, 6, 1);
        Finish(ui);
        Assert.IsNull(TryFind<TextNode>(calendar, t => t.Content == "Full"));

        Assert.IsTrue(Find<TextNode>(picker, t => t.Content == "Any day").IsEffectivelyVisible);
        Assert.AreEqual("Whenever", picker.PlaceholderText);

        var pattern = new Signal<string?>("yyyy");
        CalendarDatePickerNode dated = CalendarDatePicker(new DateOnly(2030, 4, 17)).Format(() => pattern.Value);
        Assert.AreEqual("yyyy", dated.DateFormat);
        pattern.Value = "MM";
        Assert.AreEqual("MM", dated.DateFormat);
    }
}
