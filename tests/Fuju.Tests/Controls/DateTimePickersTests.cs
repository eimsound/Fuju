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
            AssertSameAsFullRepaint(ui, "CalendarView initial month");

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

        // RTL mirrors Next / Previous buttons.
        CalendarViewNode rtlCal = null!;
        using (var ui = Harness.Open(() => Column(
            rtlCal = CalendarView(new DateOnly(2025, 6, 10))).Direction(LayoutDirection.RightToLeft), 400, 420))
        {
            Assert.IsGreaterThan(
                rtlCal.NextButton.BoundsInWindow.Left,
                rtlCal.PreviousButton.BoundsInWindow.Left,
                "Previous button sits on the right side in RTL");
        }
    }

    [TestMethod]
    public void CalendarDatePickerDatePickerAndTimePickerPopupsCommitCancelAndClamp()
    {
        var cdpDate = new Signal<DateOnly?>(new DateOnly(2025, 5, 10));
        CalendarDatePickerNode cdp = null!;
        using (var ui = Harness.Open(() => Column(
            cdp = CalendarDatePicker(() => cdpDate.Value, d => cdpDate.Value = d, placeholder: "Choose")), 400, 420))
        {
            cdp.Open();
            Finish(ui);
            Assert.IsTrue(cdp.IsOpen);
            Assert.HasCount(2, ui.Platform.Windows);

            ui.Window.Press(NamedKey.Escape);
            Finish(ui);
            Assert.IsFalse(cdp.IsOpen);
            Assert.AreEqual(new DateOnly(2025, 5, 10), cdpDate.Value);

            cdp.Open();
            Finish(ui);
            TestWindow popupWin = ui.Platform.Windows[1];
            popupWin.Settle(400);
            popupWin.Click(Find<TextNode>(cdp.Popup.Opened!.Root!, t => t.Content == "18"));
            Finish(ui);
            Assert.IsFalse(cdp.IsOpen);
            Assert.AreEqual(new DateOnly(2025, 5, 18), cdpDate.Value);
        }

        // DatePicker & TimePicker open/close and minute increment / 24h width contract.
        var pickedDate = new Signal<DateOnly>(new DateOnly(2024, 7, 1));
        var pickedTime12 = new Signal<TimeOnly>(new TimeOnly(14, 30));
        var pickedTime24 = new Signal<TimeOnly>(new TimeOnly(14, 30));
        DatePickerNode dp = null!;
        TimePickerNode tp12 = null!;
        TimePickerNode tp24 = null!;

        using (var ui = Harness.Open(() => ScrollView(Column(
            dp = DatePicker(() => pickedDate.Value, d => pickedDate.Value = d, minYear: 2020, maxYear: 2030),
            tp12 = TimePicker(() => pickedTime12.Value, t => pickedTime12.Value = t, use24HourClock: false, minuteIncrement: 15),
            tp24 = TimePicker(() => pickedTime24.Value, t => pickedTime24.Value = t, use24HourClock: true, minuteIncrement: 15)).AlignItems(Align.Start).Gap(8), ScrollAxes.Both), 420, 400))
        {
            Assert.IsLessThan(tp12.Size.Width, tp24.Size.Width, "24-hour TimePicker omits AM/PM column");
            AssertSameAsFullRepaint(ui, "DatePicker and TimePicker initial");

            dp.Open();
            Finish(ui);
            Assert.IsTrue(dp.IsOpen);
            dp.Close();
            Finish(ui);
            Assert.IsFalse(dp.IsOpen);

            tp12.Open();
            Finish(ui);
            Assert.IsTrue(tp12.IsOpen);
            Assert.IsNull(TryFind<TextNode>(tp12.Popup.Opened!.Root!, t => t.Content == "07"), "minuteIncrement=15 omits 07");
            Assert.IsNotNull(TryFind<TextNode>(tp12.Popup.Opened!.Root!, t => t.Content == "45"));
            tp12.Close();
            Finish(ui);
            Assert.IsFalse(tp12.IsOpen);
        }
    }
}
