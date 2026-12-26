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
}
