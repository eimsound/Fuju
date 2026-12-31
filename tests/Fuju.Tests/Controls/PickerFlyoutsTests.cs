using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The date, time and calendar flyouts of any node, and the look the popups of these controls take from the design.</summary>
[TestClass]
public sealed class PickerFlyoutsTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void AButtonOpensADatePickersColumnsUnderItsMiddleAndAcceptingWritesTheDate()
    {
        var date = new Signal<DateOnly?>(new DateOnly(2030, 4, 17));
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Until", static () => { })
            .DatePickerFlyout(() => date.Value, d => date.Value = d, new DatePickerFlyoutOptions { IsDayVisible = false })).AlignItems(Align.Center), 700, 600);
        PickerFlyoutBehaviour flyout = PickerFlyoutBehaviour.Of(button)!;

        button.Focus();
        ui.Window.KeyDown(Key.Enter);
        ui.Settle();
        Assert.IsTrue(flyout.IsOpen, "the button's click opens it");
        PopupRequest request = ui.Window.Popups[0].Request;
        Assert.AreEqual(button.BoundsInWindow, request.Anchor);
        Assert.AreEqual(PopupAlignment.Center, request.Alignment);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Settle();
        flyout.Close();
        ui.Settle();
        Assert.AreEqual(new DateOnly(2030, 4, 17), date.Value, "dismissed");

        flyout.Open();
        ui.Settle();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Settle();
        Press(ui, "Accept");
        Assert.AreEqual(new DateOnly(2030, 5, 17), date.Value, "the day that was not asked for is kept");
        Assert.IsFalse(flyout.IsOpen);
    }

    [TestMethod]
    public void ATimePickersColumnsOpenFromAnyNodeWithTheirOwnClockAndStep()
    {
        TimeOnly? time = new TimeOnly(9, 30);
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Alarm", static () => { })
            .TimePickerFlyout(() => time, t => time = t, new TimePickerFlyoutOptions { Use24HourClock = true, MinuteIncrement = 15 })), 700, 600);
        PickerFlyoutBehaviour.Of(button)!.Open();
        ui.Settle();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        ui.Settle();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Settle();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Settle();
        Press(ui, "Accept");
        Assert.AreEqual(new TimeOnly(8, 45), time);
    }

    [TestMethod]
    public void ACalendarInAFlyoutHasTheFlyoutsSurfaceAndClosesOnTheDateChosen()
    {
        var date = new Signal<DateOnly?>(new DateOnly(2025, 3, 15));
        var days = new HashSet<DateOnly>();
        CalendarViewNode calendar = null!, several = null!;
        StackLayout one = null!, many = null!;
        using var ui = Harness.Open(() => Column(
            one = Button("Due", static () => { }).CalendarFlyout(() => calendar = CalendarView(() => date.Value, d => date.Value = d)),
            many = Button("Days off", static () => { }).CalendarFlyout(() => several = CalendarView(days.Contains, d => days.Add(d)))), 700, 700);

        PickerFlyoutBehaviour.Of(one)!.Open();
        ui.Settle();
        Assert.AreEqual(default, calendar.CornerRadii, "its card is the flyout's");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Window.KeyDown(Key.Enter);
        ui.Settle();
        Assert.AreEqual(new DateOnly(2025, 3, 16), date.Value, "it opened at the selected day");
        Assert.IsFalse(PickerFlyoutBehaviour.Of(one)!.IsOpen);

        PickerFlyoutBehaviour.Of(many)!.Open();
        ui.Settle();
        ui.Window.KeyDown(Key.Enter);
        ui.Settle();
        Assert.HasCount(1, days);
        Assert.IsTrue(several.IsMounted, "more may be chosen");
    }

    [TestMethod]
    public void EachOfACalendarsGridsIsOneTabStop()
    {
        CalendarViewNode calendar = null!;
        StackLayout after = null!;
        using var ui = Harness.Open(() => Column(calendar = CalendarView(new DateOnly(2025, 3, 15)), after = Button("After", static () => { })), 500, 600);
        calendar.NextButton.Focus();
        ui.Window.Press(Key.Tab);
        Assert.AreEqual("15", DayIn(ui), "Tab enters at the selected day");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual("22", DayIn(ui));
        ui.Window.Press(Key.Tab);
        Assert.IsTrue(after.IsFocused, "and leaves the grid from any");
        ui.Window.Press(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual("15", DayIn(ui));

        calendar.DisplayMode = CalendarDisplayMode.Year;
        ui.Pump();
        calendar.NextButton.Focus();
        ui.Window.Press(Key.Tab);
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.AreEqual(2026, calendar.DisplayDate.Year, "the arrows go on into the next year");
    }

    [TestMethod]
    public void TheirPopupsLookAsTheDesignsPopupsDo()
    {
        Fuju.Theming.Design previous = AppTheme.Design;
        AppTheme.Design = new ChequeredDesign();
        try
        {
            DatePickerNode date = null!;
            TimePickerNode time = null!;
            CalendarDatePickerNode calendar = null!;
            NumberBoxNode number = null!;
            StackLayout target = null!;
            var tip = new Signal<bool>(false);
            using var ui = Harness.Open(() => Column(
                date = DatePicker(new DateOnly(2025, 3, 15)),
                time = TimePicker(new TimeOnly(9, 30)),
                calendar = CalendarDatePicker(new DateOnly(2025, 3, 15)),
                number = NumberBox(3),
                target = Button("Target", static () => { }).TeachingTip("Title", isOpen: () => tip.Value, onClosed: () => tip.Value = false)), 700, 700);

            number.SpinButtonPlacement = NumberBoxSpinButtonPlacement.Compact;
            date.Open();
            Look(ui);
            date.Close();
            ui.Settle();
            time.Open();
            Look(ui);
            time.Close();
            ui.Settle();
            calendar.Open();
            Look(ui);
            calendar.Close();
            ui.Settle();
            number.Field.Focus();
            Look(ui);
            target.Focus();
            ui.Settle();
            tip.Value = true;
            Look(ui, card: 0);
        }
        finally
        {
            AppTheme.Design = previous;
        }

        static void Look(Harness ui, int card = -1)
        {
            ui.Settle();
            Assert.AreEqual(3, ui.Window.Popups[^1].Request.Margin);
            Node root = ui.Host.OpenPopupHosts.Single().Root!;
            Assert.AreEqual(new CornerRadii(13), (card < 0 ? root : root.Children[card]).CornerRadii);
        }
    }

    private sealed class ChequeredDesign : FluentDesign
    {
        public override PopupPresenter Popups { get; } = new Chequered();

        private sealed class Chequered : FluentPopupPresenter
        {
            public override float ShadowMargin => 3;

            public override Style Surface { get; } = new Style().CornerRadius(13);
        }
    }

    private static string DayIn(Harness ui) => ((TextNode)ui.Host.FocusedNode!.Children[0]).Content;

    private static void Press(Harness ui, string name)
    {
        SemanticTree tree = ui.Host.OpenPopupHosts.Single().Semantics!;
        tree.Activate();
        ui.Settle();
        Assert.IsTrue(tree.Perform(FindElement(tree, SemanticRole.Button, name).Id, new SemanticActionRequest(SemanticAction.Click)));
        ui.Settle();
    }
}
