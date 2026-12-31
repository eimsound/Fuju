using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// What a date picker flyout attached with <see cref="FluentModifiers.DatePickerFlyout{T}(T, Func{DateOnly?}, Action{DateOnly}, DatePickerFlyoutOptions?)"/>
/// asks for and where it opens: WinUI's <c>DatePickerFlyout</c>.
/// </summary>
public sealed class DatePickerFlyoutOptions
{
    /// <summary>Where to open; below the target, centred on it, by default.</summary>
    public FlyoutPlacement Placement { get; init; } = FlyoutPlacement.Bottom;

    /// <summary>The earliest selectable year, 1900 by default.</summary>
    public int MinYear { get; init; } = 1900;

    /// <summary>The latest selectable year, 2100 by default.</summary>
    public int MaxYear { get; init; } = 2100;

    /// <summary>Whether the month is asked for; a part left out keeps the value the date had.</summary>
    public bool IsMonthVisible { get; init; } = true;

    /// <summary>Whether the day is asked for.</summary>
    public bool IsDayVisible { get; init; } = true;

    /// <summary>Whether the year is asked for.</summary>
    public bool IsYearVisible { get; init; } = true;

    /// <summary>The .NET custom date format of the months, such as <c>MM</c>; the month's name if <see langword="null"/>.</summary>
    public string? MonthFormat { get; init; }

    /// <summary>The .NET custom date format of the days, such as <c>dd ddd</c>; the day's number if <see langword="null"/>.</summary>
    public string? DayFormat { get; init; }

    /// <summary>The .NET custom date format of the years, such as <c>yy</c>; the year's number if <see langword="null"/>.</summary>
    public string? YearFormat { get; init; }
}

/// <summary>
/// What a time picker flyout attached with <see cref="FluentModifiers.TimePickerFlyout{T}(T, Func{TimeOnly?}, Action{TimeOnly}, TimePickerFlyoutOptions?)"/>
/// offers and where it opens: WinUI's <c>TimePickerFlyout</c>.
/// </summary>
public sealed class TimePickerFlyoutOptions
{
    /// <summary>Where to open; below the target, centred on it, by default.</summary>
    public FlyoutPlacement Placement { get; init; } = FlyoutPlacement.Bottom;

    /// <summary>The step between the minutes, clamped to <c>1..59</c>; 1 by default.</summary>
    public int MinuteIncrement { get; init; } = 1;

    /// <summary>Whether the hours are <c>00..23</c> instead of 12 with AM and PM; <see langword="null"/>, the default, follows the user's clock.</summary>
    public bool? Use24HourClock { get; init; }
}

/// <summary>
/// The date, time or calendar flyout attached to a node: whether it is open, and how to open and close it from code.
/// </summary>
/// <remarks>
/// Accessibility: the target gains ExpandCollapse and says what opens (a dialog, a calendar's grid), which it controls
/// while it is open.
/// </remarks>
public sealed class PickerFlyoutBehaviour : ISemanticBehaviour
{
    private readonly Signal<bool> _open = new(false);
    private readonly PopupKind _kind;

    internal PickerFlyoutBehaviour(Node target, FlyoutPlacement placement, PopupKind kind, Func<PickerFlyoutBehaviour, IPickerContent> content)
    {
        Target = target;
        _kind = kind;
        Popup = PickerHelpers.Popup(_open, content(this), target, placement);
        Popup.Behaviour = this;
        target.AttachFragment(Popup);
    }

    /// <summary>The node the flyout is attached to.</summary>
    public Node Target { get; }

    /// <summary>The popup the flyout opens in.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <summary>The picker flyout attached to a node, if any.</summary>
    /// <param name="node">The node.</param>
    public static PickerFlyoutBehaviour? Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is PopupNode { Behaviour: PickerFlyoutBehaviour found })
                return found;
        }

        return null;
    }

    /// <summary>Opens the flyout, unless its target is disabled.</summary>
    public void Open()
    {
        if (Target.IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the flyout, leaving the value as it was.</summary>
    public void Close() => _open.Value = false;

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Expanded(open).HasPopup(_kind).Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Expand:
                Open();
                return true;
            case SemanticAction.Collapse:
                Close();
                return true;
            default:
                return false;
        }
    }
}

/// <summary>What a picker shows in its flyout, made anew each time it opens.</summary>
internal interface IPickerContent
{
    /// <summary>Makes the content, without a surface.</summary>
    Node Build();

    /// <summary>The flyout has opened: scrolls to what is selected and gives it focus.</summary>
    void OnOpened(WindowHost popup);
}

/// <summary>The parts of a date a picker asks for and how it writes them.</summary>
internal sealed class DatePickerParts
{
    public Signal<byte> Shown { get; } = new(7);

    public Signal<string?> MonthFormat { get; } = new(null);

    public Signal<string?> DayFormat { get; } = new(null);

    public Signal<string?> YearFormat { get; } = new(null);

    public int MinYear { get; set; }

    public int MaxYear { get; set; }

    public bool IsMonthVisible => (Shown.Value & 1) != 0;

    public bool IsDayVisible => (Shown.Value & 2) != 0;

    public bool IsYearVisible => (Shown.Value & 4) != 0;

    public void Show(bool month, bool day, bool year) => Shown.Value = (byte)((month ? 1 : 0) | (day ? 2 : 0) | (year ? 4 : 0));

    public string MonthLabel(int month) => MonthFormat.Value is { } format
        ? PickerHelpers.Format(new DateOnly(2000, month, 1), format)
        : UiLocale.Current.Dates.Format.GetMonthName(month);

    public string DayLabel(DateOnly date) =>
        DayFormat.Value is { } format ? PickerHelpers.Format(date, format) : PickerHelpers.Number(date.Day);

    public string YearLabel(int year) => YearFormat.Value is { } format
        ? PickerHelpers.Format(new DateOnly(year, 1, 1), format)
        : PickerHelpers.Number(year);
}

/// <summary>The month, day and year columns over accept and dismiss.</summary>
internal sealed class DatePickerContent(DatePickerParts parts, Func<DateOnly?> date, Action<DateOnly> setDate, Action close) : IPickerContent
{
    private readonly Signal<int> _year = new(2000);
    private readonly Signal<int> _month = new(1);
    private readonly Signal<int> _day = new(1);
    private PickerColumnNode[] _columns = [];

    public Node Build()
    {
        DateOnly current = Reactive.Untracked(date) ?? DateOnly.FromDateTime(DateTime.Today);
        int minYear = parts.MinYear;
        int maxYear = Math.Max(parts.MaxYear, minYear);
        // A year that is not asked for is kept, inside the range or not.
        int year = Reactive.Untracked(() => parts.IsYearVisible) ? Math.Clamp(current.Year, minYear, maxYear) : current.Year;
        _year.Value = year;
        _month.Value = current.Month;
        _day.Value = Math.Clamp(current.Day, 1, DateTime.DaysInMonth(year, current.Month));

        var monthCol = new PickerColumnNode(static () => 12, i => UI.Slot(() => parts.MonthLabel(i + 1)),
            () => _month.Value - 1, i => SelectMonth(i + 1), null);
        var dayCol = new PickerColumnNode(() => DateTime.DaysInMonth(_year.Value, _month.Value),
            i => UI.Slot(() => parts.DayLabel(new DateOnly(_year.Value, _month.Value,
                Math.Min(i + 1, DateTime.DaysInMonth(_year.Value, _month.Value))))),
            () => _day.Value - 1, i => _day.Value = i + 1, null);
        var yearCol = new PickerColumnNode(() => maxYear - minYear + 1, i => UI.Slot(() => parts.YearLabel(minYear + i)),
            () => _year.Value - minYear, i => SelectYear(minYear + i), null);
        _columns = [monthCol, dayCol, yearCol];
        PickerHelpers.CloseWith(close, _columns);

        RowLayout columnsRow = PickerHelpers.DateRow(
            monthCol.Grow(2), dayCol.Grow(1), yearCol.Grow(1), () => parts.Shown.Value, flyout: true);
        return UI.Column(
                columnsRow,
                FluentUI.Separator().AccessibilityHidden(),
                PickerHelpers.ActionBar(Accept, close))
            .AlignItems(Align.Stretch)
            .MinWidth(DatePickerStyles.MinWidth);
    }

    // Focus starts in the column the region puts first, among those shown.
    public void OnOpened(WindowHost popup)
    {
        PickerHelpers.ScrollToSelected(_columns);
        if (_columns[0].Parent is not { } row || !PickerHelpers.FocusFirst(row))
            popup.MoveFocus();
    }

    private void SelectMonth(int month)
    {
        _month.Value = month;
        SyncDayRange();
    }

    private void SelectYear(int year)
    {
        _year.Value = year;
        SyncDayRange();
    }

    private void SyncDayRange()
    {
        int maxDay = DateTime.DaysInMonth(_year.Peek(), _month.Peek());
        if (_day.Peek() > maxDay)
            _day.Value = maxDay;
    }

    private void Accept()
    {
        int year = _year.Peek();
        int month = _month.Peek();
        int day = Math.Clamp(_day.Peek(), 1, DateTime.DaysInMonth(year, month));
        setDate(new DateOnly(year, month, day));
        close();
    }
}

/// <summary>How a time picker writes and steps the time.</summary>
internal sealed class TimePickerParts(Node owner, bool? use24HourClock, int minuteIncrement)
{
    private int _minuteIncrement = Math.Clamp(minuteIncrement, 1, 59);

    public Signal<sbyte> Clock { get; } = new(use24HourClock is { } full ? (sbyte)(full ? 1 : 0) : (sbyte)-1);

    public bool Use24HourClock
    {
        get => Clock.Value is var clock && clock >= 0 ? clock == 1 : (owner.IsMounted ? UiLocale.At(owner) : UiLocale.Current).Use24HourClock;
        set => Clock.Value = (sbyte)(value ? 1 : 0);
    }

    public int MinuteIncrement
    {
        get => _minuteIncrement;
        set => _minuteIncrement = Math.Clamp(value, 1, 59);
    }

    public string FormatHour(int hour24)
    {
        if (Use24HourClock)
            return PickerHelpers.Number(hour24, "00");
        int hour12 = hour24 % 12;
        return PickerHelpers.Number(hour12 == 0 ? 12 : hour12);
    }

    public static string Period(bool afternoon)
    {
        System.Globalization.DateTimeFormatInfo format = UiLocale.Current.Dates.Format;
        return afternoon ? format.PMDesignator : format.AMDesignator;
    }

    public RowLayout TimeRow(Node hour, Node minute, Node period, Node? icon,
        PickerColumnNode? hours = null, PickerColumnNode? periods = null)
    {
        bool flyout = icon is null;
        Node first = flyout ? PickerHelpers.FlyoutVerticalDivider() : PickerHelpers.ButtonDivider();
        Node second = flyout ? PickerHelpers.FlyoutVerticalDivider() : PickerHelpers.ButtonDivider();
        var row = new RowLayout();
        if (flyout)
            row.AlignItems(Align.Stretch).Height(DatePickerStyles.FlyoutColumnHeight);
        else
            row.AlignItems(Align.Baseline).MinHeight(TimePickerStyles.MinHeight);

        bool? previous = null;
        Binding<UiLocale>.Start(row, static () => UiLocale.Current, (_, locale) => Order(locale));
        Binding<int>.Start(row, () => Clock.Value, (_, _) => Reactive.Untracked(() =>
        {
            Order(UiLocale.Current);
            return true;
        }));
        return row;

        void Order(UiLocale locale)
        {
            bool full = Clock.Peek() is var clock && clock >= 0 ? clock == 1 : locale.Use24HourClock;
            bool changed = previous.HasValue && full != previous && hours is not null;
            bool refocus = changed && (hours!.IsFocusInside() || periods!.IsFocusInside());
            previous = full;
            string pattern = locale.Dates.TimePattern(full);
            bool periodFirst = !full && pattern.IndexOf('t') < pattern.IndexOf('h');
            Node left = periodFirst ? period : hour;
            Node middle = periodFirst ? hour : minute;
            Node right = periodFirst ? minute : period;
            row.MinimumWidth = full ? TimePickerStyles.MinWidth24Hour : TimePickerStyles.MinWidth12Hour;
            row.ReplaceChildren(icon is null
                ? [left, first, middle, second, right]
                : [left, first, middle, second, right, icon]);
            period.IsVisible = second.IsVisible = !full;
            if (refocus)
                Reactive.Untracked(hours!.FocusSelected);
        }
    }
}

/// <summary>The hour, minute and AM/PM columns over accept and dismiss.</summary>
internal sealed class TimePickerContent(TimePickerParts parts, Func<TimeOnly?> time, Action<TimeOnly> setTime, Action close) : IPickerContent
{
    private readonly Signal<int> _hour = new(0);
    private readonly Signal<int> _minuteIndex = new(0);
    private int[] _minutes = [0];
    private PickerColumnNode[] _columns = [];

    public Node Build()
    {
        TimeOnly current = Reactive.Untracked(time) ?? TimeOnly.FromDateTime(DateTime.Now);
        var minutes = new int[(59 / parts.MinuteIncrement) + 1];
        for (int i = 0; i < minutes.Length; i++)
            minutes[i] = i * parts.MinuteIncrement;
        _minutes = minutes;
        _hour.Value = current.Hour;
        _minuteIndex.Value = NearestMinuteIndex(current.Minute);

        var hourCol = new PickerColumnNode(() => parts.Use24HourClock ? 24 : 12,
            i => UI.Slot(() => parts.FormatHour(parts.Use24HourClock ? i : i + 1)), HourIndex, SelectHour, null);
        var minuteCol = new PickerColumnNode(() => minutes.Length,
            i => UI.Slot(() => PickerHelpers.Number(minutes[i], "00")),
            () => _minuteIndex.Value, i => _minuteIndex.Value = i, null);
        var periodCol = new PickerColumnNode(static () => 2, i => UI.Slot(() => TimePickerParts.Period(i == 1)),
            () => _hour.Value / 12, i => _hour.Value = (_hour.Peek() % 12) + (i * 12), null);
        _columns = [hourCol, minuteCol, periodCol];
        PickerHelpers.CloseWith(close, _columns);

        return UI.Column(
                parts.TimeRow(hourCol.Grow(1), minuteCol.Grow(1), periodCol.Grow(1), null, hourCol, periodCol),
                FluentUI.Separator().AccessibilityHidden(),
                PickerHelpers.ActionBar(Accept, close))
            .AlignItems(Align.Stretch);
    }

    // Focus starts in the hour, also where the language puts the AM/PM column before it.
    public void OnOpened(WindowHost popup)
    {
        PickerHelpers.ScrollToSelected(_columns);
        if (!_columns[0].FocusSelected())
            popup.MoveFocus();
    }

    // Keep the draft as an hour of the day. Changing clock, period order or language only changes the
    // rows that represent it, including the selected row at noon or midnight.
    private int HourIndex() => parts.Use24HourClock ? _hour.Value : (_hour.Value + 11) % 12;

    private void SelectHour(int index) =>
        _hour.Value = parts.Use24HourClock ? index : (_hour.Peek() / 12 * 12) + ((index + 1) % 12);

    private int NearestMinuteIndex(int minute)
    {
        int bestIndex = 0;
        int bestDiff = Math.Abs(minute - _minutes[0]);
        for (int i = 1; i < _minutes.Length; i++)
        {
            int diff = Math.Abs(minute - _minutes[i]);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private void Accept()
    {
        setTime(new TimeOnly(_hour.Peek(), _minutes[Math.Clamp(_minuteIndex.Peek(), 0, _minutes.Length - 1)]));
        close();
    }
}

/// <summary>A calendar in a flyout, whose surface is its own; choosing a date closes it unless the calendar selects several.</summary>
internal sealed class CalendarContent(Func<CalendarViewNode> create, Action close) : IPickerContent
{
    private CalendarViewNode? _calendar;

    public Node Build()
    {
        CalendarViewNode calendar = create() ?? throw new InvalidOperationException("The calendar flyout's function returned no calendar.");
        calendar.JoinFlyout(close);
        return _calendar = calendar;
    }

    public void OnOpened(WindowHost popup)
    {
        if (_calendar is null || !_calendar.FocusActiveCell())
            popup.MoveFocus();
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Attaches the flyout of a <c>DatePicker</c> to any node, as WinUI's <c>DatePickerFlyout</c>: a click on the node (or
    /// <c>Enter</c> or <c>Space</c> while it has focus) opens month, day and year columns, and accepting writes the date. The
    /// click is the flyout's, in place of one the node had.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="date">Reads the date the flyout starts at, as it opens; today for <see langword="null"/>.</param>
    /// <param name="setDate">Takes the accepted date.</param>
    /// <param name="options">The columns, the range of years and the placement, where they differ from a date picker's.</param>
    /// <exception cref="ArgumentOutOfRangeException">The options' years are outside <c>1..9999</c>, or the latest is before the earliest.</exception>
    /// <example><c>Button("Snooze until").DatePickerFlyout(() =&gt; Until, d =&gt; Until = d)</c></example>
    /// <remarks><see cref="PickerFlyoutBehaviour.Of"/> returns the flyout, to open or close it from code.</remarks>
    public static T DatePickerFlyout<T>(this T node, Func<DateOnly?> date, Action<DateOnly> setDate, DatePickerFlyoutOptions? options = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(setDate);
        options ??= new DatePickerFlyoutOptions();
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MinYear, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.MaxYear, 9999, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxYear, options.MinYear, nameof(options));
        var parts = new DatePickerParts { MinYear = options.MinYear, MaxYear = options.MaxYear };
        parts.Show(options.IsMonthVisible, options.IsDayVisible, options.IsYearVisible);
        parts.MonthFormat.Value = options.MonthFormat;
        parts.DayFormat.Value = options.DayFormat;
        parts.YearFormat.Value = options.YearFormat;
        return AttachPicker(node, new PickerFlyoutBehaviour(node, options.Placement, PopupKind.Dialog,
            flyout => new DatePickerContent(parts, date, setDate, flyout.Close)));
    }

    /// <summary>
    /// Attaches the flyout of a <c>TimePicker</c> to any node, as WinUI's <c>TimePickerFlyout</c>: a click on the node opens
    /// hour and minute columns, and accepting writes the time. Otherwise as
    /// <see cref="DatePickerFlyout{T}(T, Func{DateOnly?}, Action{DateOnly}, DatePickerFlyoutOptions?)"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="time">Reads the time the flyout starts at, as it opens; the current time for <see langword="null"/>.</param>
    /// <param name="setTime">Takes the accepted time.</param>
    /// <param name="options">The clock, the step of the minutes and the placement, where they differ from a time picker's.</param>
    /// <example><c>Button("Add an alarm").TimePickerFlyout(static () =&gt; null, Alarms.Add)</c></example>
    public static T TimePickerFlyout<T>(this T node, Func<TimeOnly?> time, Action<TimeOnly> setTime, TimePickerFlyoutOptions? options = null)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(setTime);
        options ??= new TimePickerFlyoutOptions();
        var parts = new TimePickerParts(node, options.Use24HourClock, options.MinuteIncrement);
        return AttachPicker(node, new PickerFlyoutBehaviour(node, options.Placement, PopupKind.Dialog,
            flyout => new TimePickerContent(parts, time, setTime, flyout.Close)));
    }

    /// <summary>
    /// Attaches a calendar to any node, as a <c>CalendarView</c> in a flyout: a click on the node opens it with the
    /// selected day focused, and choosing a date closes it, as a <c>CalendarDatePicker</c>'s does. A calendar that selects
    /// several dates stays open. Otherwise as
    /// <see cref="DatePickerFlyout{T}(T, Func{DateOnly?}, Action{DateOnly}, DatePickerFlyoutOptions?)"/>.
    /// </summary>
    /// <param name="node">The target.</param>
    /// <param name="calendar">Creates the calendar each time the flyout opens; the flyout's surface takes the place of its own.</param>
    /// <param name="placement">Where to open; below the target, centred on it, by default.</param>
    /// <example><c>Button("Due").CalendarFlyout(() =&gt; CalendarView(() =&gt; Due, d =&gt; Due = d).StartsWeekAsRegion())</c></example>
    public static T CalendarFlyout<T>(this T node, Func<CalendarViewNode> calendar, FlyoutPlacement placement = FlyoutPlacement.Bottom)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(calendar);
        return AttachPicker(node, new PickerFlyoutBehaviour(node, placement, PopupKind.Grid, flyout => new CalendarContent(calendar, flyout.Close)));
    }

    private static T AttachPicker<T>(T node, PickerFlyoutBehaviour flyout)
        where T : Node
    {
        node.Clickable(flyout.Open);
        node.AddSemanticBehaviour(flyout);
        return node;
    }
}
