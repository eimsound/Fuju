using Fuju.Controls;
using System.Globalization;
using System.Runtime.CompilerServices;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>Which level of granularity a <see cref="CalendarViewNode"/> is currently displaying.</summary>
public enum CalendarDisplayMode : byte
{
    /// <summary>Shows the days of a single month in a 7-column by 6-row grid.</summary>
    Month,

    /// <summary>Shows the 12 months of a single year in a 4-column by 3-row grid.</summary>
    Year,

    /// <summary>Shows 12 years spanning a decade in a 4-column by 3-row grid.</summary>
    Decade,
}

/// <summary>
/// The Fluent 2 looks and geometry of <see cref="CalendarViewNode"/>, from WinUI's
/// <c>CalendarView_themeresources.xaml</c>.
/// </summary>
public static class CalendarViewStyles
{
    /// <summary>The default width of a calendar view card, in logical pixels.</summary>
    public const float DefaultWidth = 294;

    /// <summary>The height of the header bar containing the title and navigation buttons, in logical pixels.</summary>
    public const float HeaderHeight = 40;

    /// <summary>The side length of the Previous and Next navigation buttons, in logical pixels.</summary>
    public const float NavButtonSize = 32;

    /// <summary>The side length of the navigation caret glyphs, in logical pixels.</summary>
    public const float NavGlyphSize = 12;

    /// <summary>The height of the day-of-week column header row, in logical pixels.</summary>
    public const float DayOfWeekHeight = 32;

    /// <summary>The side length of each day cell button in month view, in logical pixels.</summary>
    public const float DayCellSize = 40;

    /// <summary>The corner radius of a circular day cell button, in logical pixels.</summary>
    public const float DayCellCornerRadius = 20;

    /// <summary>The side length of each month or year cell button in year and decade views, in logical pixels.</summary>
    public const float GridCellSize = 64;

    /// <summary>The corner radius of a circular month or year cell button, in logical pixels.</summary>
    public const float GridCellCornerRadius = 32;

    /// <summary>The height of each row in the 4-by-3 year and decade grids, in logical pixels.</summary>
    public const float YearDecadeRowHeight = 88;

    /// <summary>The vertical spacing between rows in the 4-by-3 year and decade grids, in logical pixels.</summary>
    public const float YearDecadeRowGap = 4;

    /// <summary>The card background of a standalone calendar view: <c>CardBackgroundFillColorDefault</c>, Window in high contrast.</summary>
    public static readonly ColorToken SurfaceBackground =
        ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorDefault, HighContrastRole.Window);

    /// <summary>The card border of a standalone calendar view: <c>ControlStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SurfaceBorder =
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The 1 px horizontal divider below the header: <c>DividerStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken DividerColor =
        ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The day-of-week column header text colour: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken DayOfWeekForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The border colour of the today ring indicator: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken TodayBorder =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>The text colour for today when unselected: <c>AccentTextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken TodayForeground =
        ColorToken.DefineAlias(FluentColors.AccentTextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>A transparent border token used to keep border thickness uniform across cell states.</summary>
    public static readonly ColorToken TransparentBorder =
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary>Unselected cell and navigation button backgrounds across interaction states.</summary>
    public static readonly StateTokens CellBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>In-scope cell and header button text colours across interaction states.</summary>
    public static readonly StateTokens CellForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Out-of-month and out-of-decade cell text colours across interaction states.</summary>
    public static readonly StateTokens OutOfScopeForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorTertiary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected cell backgrounds across interaction states: <c>AccentFillColorDefault</c> family.</summary>
    public static readonly StateTokens SelectedBackground = new(
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.ButtonFace));

    /// <summary>Selected cell text colours across interaction states: <c>TextOnAccentFillColorPrimary</c> family.</summary>
    public static readonly StateTokens SelectedForeground = new(
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.GrayText));

    private static Style? s_surface, s_headerButton, s_navButton;
    private static Style? s_dayCell, s_outOfMonthCell, s_todayCell, s_selectedCell;
    private static Style? s_gridCell, s_outOfDecadeCell, s_currentPeriodCell, s_selectedGridCell;

    /// <summary>The standalone calendar card style: <see cref="SurfaceBackground"/>, 1 px border and 8 px corner radius.</summary>
    public static Style Surface => s_surface ??= Freeze(new Style()
        .Background(SurfaceBackground)
        .Border(1, SurfaceBorder)
        .Foreground(FluentColors.TextFillColorPrimary)
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .BackgroundInsideBorder(true));

    /// <summary>The clickable header title button style.</summary>
    public static Style HeaderButton => s_headerButton ??= BuildSubtleStyle(FluentMetrics.ControlCornerRadius);

    /// <summary>The Previous and Next 32 by 32 navigation button style.</summary>
    public static Style NavButton => s_navButton ??= BuildSubtleStyle(FluentMetrics.ControlCornerRadius);

    /// <summary>An unselected in-month day cell style.</summary>
    public static Style DayCell => s_dayCell ??= BuildCellStyle(
        CellBackground, CellForeground, TransparentBorder, TransparentBorder, DayCellCornerRadius, bold: false, insideBorder: true);

    /// <summary>An unselected out-of-month day cell style with dimmed text.</summary>
    public static Style OutOfMonthCell => s_outOfMonthCell ??= BuildCellStyle(
        CellBackground, OutOfScopeForeground, TransparentBorder, TransparentBorder, DayCellCornerRadius, bold: false, insideBorder: true);

    /// <summary>An unselected today cell style with a 1 px <see cref="TodayBorder"/> ring.</summary>
    public static Style TodayCell => s_todayCell ??= BuildTodayStyle(DayCellCornerRadius);

    /// <summary>A selected day cell style filled with <see cref="SelectedBackground"/>.</summary>
    public static Style SelectedCell => s_selectedCell ??= BuildCellStyle(
        SelectedBackground, SelectedForeground, TransparentBorder, TransparentBorder, DayCellCornerRadius, bold: true, insideBorder: false);

    /// <summary>An unselected in-scope month or year cell style.</summary>
    public static Style GridCell => s_gridCell ??= BuildCellStyle(
        CellBackground, CellForeground, TransparentBorder, TransparentBorder, GridCellCornerRadius, bold: false, insideBorder: true);

    /// <summary>An unselected out-of-decade year cell style with dimmed text.</summary>
    public static Style OutOfDecadeCell => s_outOfDecadeCell ??= BuildCellStyle(
        CellBackground, OutOfScopeForeground, TransparentBorder, TransparentBorder, GridCellCornerRadius, bold: false, insideBorder: true);

    /// <summary>An unselected current-month or current-year cell style with a 1 px <see cref="TodayBorder"/> ring.</summary>
    public static Style CurrentPeriodCell => s_currentPeriodCell ??= BuildTodayStyle(GridCellCornerRadius);

    /// <summary>A selected month or year cell style filled with <see cref="SelectedBackground"/>.</summary>
    public static Style SelectedGridCell => s_selectedGridCell ??= BuildCellStyle(
        SelectedBackground, SelectedForeground, TransparentBorder, TransparentBorder, GridCellCornerRadius, bold: true, insideBorder: false);

    private static Style BuildSubtleStyle(MetricToken cornerRadius) => Freeze(new Style()
        .Background(CellBackground.Rest)
        .Foreground(CellForeground.Rest)
        .CornerRadius(cornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(CellBackground.Hover).Foreground(CellForeground.Hover))
        .Pressed(static s => s.Background(CellBackground.Pressed).Foreground(CellForeground.Pressed))
        .Disabled(static s => s.Background(CellBackground.Disabled).Foreground(CellForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style BuildTodayStyle(float cornerRadius) => Freeze(new Style()
        .Background(CellBackground.Rest)
        .Foreground(TodayForeground)
        .Border(1, TodayBorder)
        .CornerRadius(cornerRadius)
        .FontWeight(600)
        .BackgroundInsideBorder(true)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(CellBackground.Hover).Foreground(CellForeground.Hover).BorderColor(TodayBorder))
        .Pressed(static s => s.Background(CellBackground.Pressed).Foreground(CellForeground.Pressed).BorderColor(TodayBorder))
        .Disabled(static s => s.Background(CellBackground.Disabled).Foreground(CellForeground.Disabled).BorderColor(TransparentBorder))
        .FocusVisible(static s => s.FocusVisual()));

    private static Style BuildCellStyle(
        StateTokens background,
        StateTokens foreground,
        ColorToken borderRest,
        ColorToken borderDisabled,
        float cornerRadius,
        bool bold,
        bool insideBorder)
    {
        Style style = new Style()
            .Background(background.Rest)
            .Foreground(foreground.Rest)
            .Border(1, borderRest)
            .CornerRadius(cornerRadius)
            .BackgroundInsideBorder(insideBorder)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(background.Hover).Foreground(foreground.Hover))
            .Pressed(s => s.Background(background.Pressed).Foreground(foreground.Pressed))
            .Disabled(s => s.Background(background.Disabled).Foreground(foreground.Disabled).BorderColor(borderDisabled))
            .FocusVisible(static s => s.FocusVisual());
        if (bold)
            style.FontWeight(600);
        return Freeze(style);
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The Fluent 2 looks and geometry of <see cref="CalendarDatePickerNode"/>.</summary>
public static class CalendarDatePickerStyles
{
    /// <summary>The default minimum width of the calendar date picker button, in logical pixels.</summary>
    public const float MinWidth = 160;

    /// <summary>The minimum height of the calendar date picker button, in logical pixels.</summary>
    public const float MinHeight = 32;

    /// <summary>The side length of the trailing calendar icon, in logical pixels.</summary>
    public const float IconSize = 16;

    private static Style? s_icon;

    /// <summary>The trailing calendar or clock icon style: secondary at rest/hover, tertiary pressed, disabled when disabled.</summary>
    public static Style IconStyle => s_icon ??= BuildIconStyle();

    private static Style BuildIconStyle()
    {
        Style style = new Style()
            .Foreground(ComboBoxStyles.Chevron)
            .Pressed(static s => s.Foreground(FluentColors.TextFillColorTertiary))
            .Disabled(static s => s.Foreground(FluentColors.TextFillColorDisabled));
        style.Freeze();
        return style;
    }
}

/// <summary>The Fluent 2 looks and geometry of <see cref="DatePickerNode"/> and shared picker flyout columns.</summary>
public static class DatePickerStyles
{
    /// <summary>The default minimum width of the segmented date picker button, in logical pixels.</summary>
    public const float MinWidth = 240;

    /// <summary>The minimum height of the segmented date picker button, in logical pixels.</summary>
    public const float MinHeight = 32;

    /// <summary>The height of the scrollable column area inside the picker flyout, in logical pixels.</summary>
    public const float FlyoutColumnHeight = 280;

    /// <summary>The height of each selectable row inside a picker flyout column, in logical pixels.</summary>
    public const float FlyoutItemHeight = 36;

    /// <summary>The height of the bottom Accept and Dismiss button bar in the picker flyout, in logical pixels.</summary>
    public const float ActionBarHeight = 40;

    /// <summary>The side length of the Accept and Dismiss glyphs, in logical pixels.</summary>
    public const float ActionGlyphSize = 14;

    /// <summary>The 1 px vertical divider colour between button segments: <c>ControlStrokeColorDefault</c>.</summary>
    public static readonly ColorToken SegmentDividerColor =
        ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);

    private static Style? s_segmentDivider, s_flyoutDivider, s_flyoutItem, s_selectedFlyoutItem, s_actionButton;

    /// <summary>The 1 px vertical divider between segments of the closed picker button.</summary>
    public static Style SegmentDivider => s_segmentDivider ??= Freeze(new Style()
        .Background(SegmentDividerColor)
        .Disabled(static s => s.Background(SegmentDividerColor)));

    /// <summary>The 1 px divider between columns and action buttons inside the picker flyout.</summary>
    public static Style FlyoutDivider => s_flyoutDivider ??= Freeze(new Style().Background(CalendarViewStyles.DividerColor));

    /// <summary>An unselected row inside a picker flyout column.</summary>
    public static Style FlyoutItem => s_flyoutItem ??= Freeze(new Style()
        .Background(CalendarViewStyles.CellBackground.Rest)
        .Foreground(CalendarViewStyles.CellForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(CalendarViewStyles.CellBackground.Hover).Foreground(CalendarViewStyles.CellForeground.Hover))
        .Pressed(static s => s.Background(CalendarViewStyles.CellBackground.Pressed).Foreground(CalendarViewStyles.CellForeground.Pressed))
        .Disabled(static s => s.Background(CalendarViewStyles.CellBackground.Disabled).Foreground(CalendarViewStyles.CellForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The selected row inside a picker flyout column.</summary>
    public static Style SelectedFlyoutItem => s_selectedFlyoutItem ??= Freeze(new Style()
        .Background(CalendarViewStyles.SelectedBackground.Rest)
        .Foreground(CalendarViewStyles.SelectedForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .FontWeight(600)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(CalendarViewStyles.SelectedBackground.Hover).Foreground(CalendarViewStyles.SelectedForeground.Hover))
        .Pressed(static s => s.Background(CalendarViewStyles.SelectedBackground.Pressed).Foreground(CalendarViewStyles.SelectedForeground.Pressed))
        .Disabled(static s => s.Background(CalendarViewStyles.SelectedBackground.Disabled).Foreground(CalendarViewStyles.SelectedForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The Accept and Dismiss button style in the bottom bar of a picker flyout.</summary>
    public static Style ActionButton => s_actionButton ??= FlyoutItem;

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The Fluent 2 looks and geometry of <see cref="TimePickerNode"/>.</summary>
public static class TimePickerStyles
{
    /// <summary>The default minimum width of a 12-hour time picker button, in logical pixels.</summary>
    public const float MinWidth12Hour = 210;

    /// <summary>The default minimum width of a 24-hour time picker button, in logical pixels.</summary>
    public const float MinWidth24Hour = 160;

    /// <summary>The minimum height of the segmented time picker button, in logical pixels.</summary>
    public const float MinHeight = 32;

    /// <summary>The side length of the trailing clock icon, in logical pixels.</summary>
    public const float IconSize = 16;
}

/// <summary>
/// A calendar view with Month, Year and Decade views, keyboard navigation, date range bounds and today/selection
/// highlights: WinUI's <c>CalendarView</c>. Made by <see cref="FluentUI.CalendarView(Func{Nullable{DateOnly}}, Action{Nullable{DateOnly}}, Nullable{DateOnly}, Nullable{DateOnly})"/>
/// or <see cref="FluentUI.CalendarView(Nullable{DateOnly}, Nullable{DateOnly}, Nullable{DateOnly})"/>.
/// </summary>
/// <remarks>
/// Accessibility: each view is a grid of rows of cells, the month view under a row of weekday column headers; a cell
/// is named by its date, selected while it is the selected date, and the current date
/// (<see cref="SemanticCurrent.Date"/>) where today is ringed: today, this month, this year.
/// </remarks>
public sealed partial class CalendarViewNode : Layout
{
    private readonly Func<DateOnly?> _selectedDate;
    private readonly Action<DateOnly?> _select;
    private readonly Func<DateOnly, bool>? _isSelected;
    private readonly Action<DateOnly>? _toggle;
    private readonly Signal<Func<DateOnly?>> _minDate;
    private readonly Signal<Func<DateOnly?>> _maxDate;
    private readonly Signal<Func<DateOnly, bool>?> _selectable = new(null);
    private readonly Signal<Func<DateOnly, ContentSlot?>?> _dayContent = new(null);
    private bool _dayContentAdded;
    private readonly Scope? _buildScope = Scope.Current;
    private readonly Signal<byte> _firstDay = new((byte)DayOfWeek.Sunday);
    private readonly Signal<bool> _weekFollowsRegion = new(false);
    private readonly Signal<DateOnly> _displayDate;
    private UiDateFormats _formats = null!;
    private readonly Signal<byte> _displayMode = new((byte)CalendarDisplayMode.Month);
    private readonly Signal<bool> _focusInsideMonth = new(false);
    private readonly Signal<bool> _focusInsideYear = new(false);
    private readonly Signal<bool> _focusInsideDecade = new(false);
    private readonly RowLayout _headerButton;
    private readonly StackLayout _prevButton;
    private readonly StackLayout _nextButton;
    private readonly ColumnLayout _monthView;
    private readonly ColumnLayout _yearView;
    private readonly ColumnLayout _decadeView;
    private readonly StackLayout[] _dayCells = new StackLayout[42];
    private readonly TextNode[] _dayTexts = new TextNode[42];
    private readonly StackLayout[] _monthCells = new StackLayout[12];
    private readonly StackLayout[] _yearCells = new StackLayout[12];
    private readonly TextNode[] _yearTexts = new TextNode[12];
    private DateOnly? _lastBoundSelection;
    private bool _hasLastBoundSelection;

    internal CalendarViewNode(Func<DateOnly?> selectedDate, Action<DateOnly?> select, DateOnly? minDate, DateOnly? maxDate,
        bool inFlyout = false, Func<DateOnly, bool>? isSelected = null, Action<DateOnly>? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(selectedDate);
        ArgumentNullException.ThrowIfNull(select);
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));

        _selectedDate = selectedDate;
        _select = select;
        _isSelected = isSelected;
        _toggle = toggle;
        _minDate = new(() => minDate);
        _maxDate = new(() => maxDate);

        DateOnly initial = ClampMonthDate(Reactive.Untracked(selectedDate) ?? DateOnly.FromDateTime(DateTime.Today));
        _displayDate = new Signal<DateOnly>(new DateOnly(initial.Year, initial.Month, 1));

        TextNode header = UI.Text(Header).FontSize(14).FontWeight(600).FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        _headerButton = UI.Row(header)
            .AlignItems(Align.Center)
            .Padding(start: 8, end: 8)
            .Height(CalendarViewStyles.NavButtonSize)
            .Grow()
            .Style(CalendarViewStyles.HeaderButton)
            .Clickable(DrillOut)
            .TabStop(() => DisplayMode != CalendarDisplayMode.Decade);

        _prevButton = UI.Stack(UI.Icon(Glyphs.CaretUp).Width(CalendarViewStyles.NavGlyphSize).Height(CalendarViewStyles.NavGlyphSize))
            .AlignItems(Align.Center)
            .Width(CalendarViewStyles.NavButtonSize)
            .Height(CalendarViewStyles.NavButtonSize)
            .Style(CalendarViewStyles.NavButton)
            .Clickable(GoPrevious)
            .Semantics(static s => s.Name(ControlStrings.Current.Previous));

        _nextButton = UI.Stack(UI.Icon(Glyphs.CaretDown).Width(CalendarViewStyles.NavGlyphSize).Height(CalendarViewStyles.NavGlyphSize))
            .AlignItems(Align.Center)
            .Width(CalendarViewStyles.NavButtonSize)
            .Height(CalendarViewStyles.NavButtonSize)
            .Style(CalendarViewStyles.NavButton)
            .Clickable(GoNext)
            .Semantics(static s => s.Name(ControlStrings.Current.Next));

        RowLayout headerBar = UI.Row(_headerButton, _prevButton, _nextButton)
            .AlignItems(Align.Center)
            .Gap(4)
            .Padding(start: 8, top: 4, end: 4, bottom: 4)
            .MinHeight(CalendarViewStyles.HeaderHeight);

        _monthView = BuildMonthView();
        _yearView = BuildYearView();
        _decadeView = BuildDecadeView();

        StackLayout body = UI.Stack(_monthView, _yearView, _decadeView)
            .Padding(start: 7, top: 0, end: 7, bottom: 6);

        ColumnLayout root = UI.Column(headerBar, FluentUI.Separator().AccessibilityHidden(), body)
            .AlignItems(Align.Stretch);

        AddChild(root);
        this.Width(CalendarViewStyles.DefaultWidth).Role(SemanticRole.Group);
        if (!inFlyout)
            this.Style(CalendarViewStyles.Surface);

        this.OnControlKeyDown(OnKeyDown);
        Binding<UiDateFormats>.Start(this, static () => UiLocale.Current.Dates, static (n, formats) =>
        {
            var calendar = (CalendarViewNode)n;
            calendar._formats = formats;
            calendar.SyncDisplay();
        });
        Binding<DateOnly?>.Start(this, selectedDate, static (n, v) => ((CalendarViewNode)n).OnBoundSelectionChanged(v));
        Binding<DayStates>.Start(this, ReadDayStates, static (n, _) => ((CalendarViewNode)n).OnDayStatesChanged());
    }

    // What the displayed days depend on beside the display itself: the bounds, the dates that may be chosen and the day
    // the week starts on.
    private readonly struct DayStates(DateOnly? minimum, DateOnly? maximum, ulong selectable, DayOfWeek firstDay) : IEquatable<DayStates>
    {
        private readonly DateOnly? _minimum = minimum;
        private readonly DateOnly? _maximum = maximum;
        private readonly ulong _selectable = selectable;
        private readonly byte _firstDay = (byte)firstDay;

        public bool Equals(DayStates other) => _minimum == other._minimum && _maximum == other._maximum
            && _selectable == other._selectable && _firstDay == other._firstDay;

        public override bool Equals(object? obj) => obj is DayStates other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_minimum, _maximum, _selectable, _firstDay);
    }

    private DayStates ReadDayStates()
    {
        DateOnly display = DisplayDate;
        ulong selectable = 0;
        if (_selectable.Value is not null)
        {
            for (int i = 0; i < 42; i++)
            {
                if (TryGetDayCellDate(i, display, out DateOnly d) && IsDateSelectable(d))
                    selectable |= 1UL << i;
            }
        }

        return new DayStates(MinDate, MaxDate, selectable, FirstDayOfWeek);
    }

    private void OnDayStatesChanged()
    {
        // A range that no longer reaches the month shown moves the display to the nearest month it does.
        DateOnly clamped = ClampMonthDate(_displayDate.Peek());
        if (clamped != _displayDate.Peek())
            SetDisplayDate(clamped);
        else
            SyncDisplay();
    }

    /// <summary>
    /// The currently selected date, or <see langword="null"/> when none is selected; tracked. A calendar of several
    /// selected dates, made with a test and a toggle, has none here.
    /// </summary>
    public DateOnly? SelectedDate => _selectedDate();

    /// <summary>Whether a date is selected; tracked.</summary>
    public bool IsDateSelected(DateOnly date) => _isSelected is { } test ? test(date) : _selectedDate() == date;

    /// <summary>
    /// The day the week starts on; Sunday by default, as WinUI's <c>CalendarView.FirstDayOfWeek</c>. Tracked, and may be
    /// set while the calendar is shown.
    /// </summary>
    public DayOfWeek FirstDayOfWeek
    {
        get => _weekFollowsRegion.Value
            ? (IsMounted ? UiLocale.At(this) : UiLocale.Current).Dates.Format.FirstDayOfWeek
            : (DayOfWeek)_firstDay.Value;
        set
        {
            _weekFollowsRegion.Value = false;
            _firstDay.Value = (byte)value;
            SyncDisplay();
        }
    }

    /// <summary>Starts the week on <paramref name="day"/> (<see cref="FirstDayOfWeek"/>).</summary>
    public CalendarViewNode StartsWeekOn(DayOfWeek day)
    {
        FirstDayOfWeek = day;
        return this;
    }

    /// <summary>
    /// Starts the week on the day the region does (Monday in most of Europe and China), and follows the window's locale
    /// while the calendar is shown.
    /// </summary>
    public CalendarViewNode StartsWeekAsRegion()
    {
        _weekFollowsRegion.Value = true;
        SyncDisplay();
        return this;
    }

    /// <summary>
    /// Bounds the selectable dates by two functions, read again when what they read changes: an end date that may not
    /// precede the chosen start. Either may return <see langword="null"/> for no bound; a minimum after the maximum
    /// leaves no date to choose.
    /// </summary>
    /// <param name="minimum">Reads the earliest selectable date; tracked.</param>
    /// <param name="maximum">Reads the latest selectable date; tracked.</param>
    public CalendarViewNode DateRange(Func<DateOnly?> minimum, Func<DateOnly?> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        _minDate.Value = minimum;
        _maxDate.Value = maximum;
        OnDayStatesChanged();
        return this;
    }

    /// <summary>
    /// Says which dates may be chosen, as WinUI's <c>CalendarViewDayItem.IsBlackout</c> does for the others: a day the
    /// test refuses is disabled, to the pointer, the keyboard (arrows pass over it) and assistive technologies.
    /// </summary>
    /// <param name="isSelectable">Whether a date may be chosen; what it reads is tracked.</param>
    public CalendarViewNode SelectableDates(Func<DateOnly, bool> isSelectable)
    {
        ArgumentNullException.ThrowIfNull(isSelectable);
        _selectable.Value = isSelectable;
        SyncDisplay();
        return this;
    }

    /// <summary>
    /// Shows more in a day's cell, below its number: a mark for an event, a price, a holiday's name. A text, or the name
    /// given with other content, is also the cell's accessible description. The content is for show: the cell stays what
    /// is clicked and focused.
    /// </summary>
    /// <param name="content">
    /// What a date's cell shows, or <see langword="null"/> for nothing. What it reads is tracked: the cells follow data that
    /// arrives later. What a content function reads while it builds is not (<see cref="ContentSlot.ToNode"/>).
    /// </param>
    public CalendarViewNode DayContent(Func<DateOnly, ContentSlot?> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _dayContent.Value = content;
        if (!_dayContentAdded)
        {
            _dayContentAdded = true;
            // In the scope the calendar was built in, or its window's: the nodes follow state from there.
            new Scope(_buildScope ?? WindowHost?.RootScope, this).Run(AddDayContent);
        }

        return this;
    }

    private void AddDayContent()
    {
        for (int i = 0; i < 42; i++)
        {
            int index = i;
            DynamicNode extra = UI.Dynamic(() => TryGetDayCellDate(index, DisplayDate, out DateOnly d)
                ? _dayContent.Value?.Invoke(d)?.ToNode(static t => t.FontSize(10).MaxLines(1))
                : null);
            ColumnLayout foot = UI.Column(extra)
                .Justify(Justify.End)
                .AlignItems(Align.Center)
                .AlignSelf(Align.Stretch)
                .Padding(bottom: 2);
            foot.InteractionStateFrom(_dayCells[i]);
            _dayCells[i].Add(foot);
        }
    }

    /// <summary>The current view level (<see cref="CalendarDisplayMode.Month"/>, <see cref="CalendarDisplayMode.Year"/> or <see cref="CalendarDisplayMode.Decade"/>); tracked.</summary>
    public CalendarDisplayMode DisplayMode
    {
        get => (CalendarDisplayMode)_displayMode.Value;
        set => SetDisplayMode(value);
    }

    /// <summary>The date whose month, year or decade is currently displayed; tracked.</summary>
    public DateOnly DisplayDate
    {
        get => _displayDate.Value;
        set => SetDisplayDate(value);
    }

    /// <summary>The earliest selectable date, or <see langword="null"/> for no lower bound; tracked.</summary>
    public DateOnly? MinDate => _minDate.Value();

    /// <summary>The latest selectable date, or <see langword="null"/> for no upper bound; tracked.</summary>
    public DateOnly? MaxDate => _maxDate.Value();

    /// <summary>The clickable title button in the header bar.</summary>
    public Node HeaderButton => _headerButton;

    /// <summary>The button that navigates to the previous month, year or decade.</summary>
    public Node PreviousButton => _prevButton;

    /// <summary>The button that navigates to the next month, year or decade.</summary>
    public Node NextButton => _nextButton;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild root = children[0];
        Size size = root.Measure(constraints);
        root.Place(0, 0);
        return constraints.Constrain(size);
    }

    internal bool FocusActiveCell()
    {
        switch (DisplayMode)
        {
            case CalendarDisplayMode.Month:
            {
                int index = MonthEntryIndex();
                return index >= 0 && _dayCells[index].Focus();
            }

            case CalendarDisplayMode.Year:
            {
                int index = YearEntryIndex();
                return index >= 0 && _monthCells[index].Focus();
            }

            default:
            {
                int index = DecadeEntryIndex();
                return index >= 0 && _yearCells[index].Focus();
            }
        }
    }

    // A grid of selectable cells, as WinUI's CalendarView is (a cell has the selected state, which a button has not),
    // in rows, as ARIA's grid has them: each row is a layout node of its own, with the grid's columns, so its cells are
    // a row's cells for assistive technologies. The month's grid starts with a header row of the days of the week.
    private static ColumnLayout CalendarGrid(int rows, int columns, float rowGap)
    {
        var grid = new ColumnLayout();
        grid.AlignItems(Align.Stretch).Gap(rowGap).Role(SemanticRole.Grid).Semantics(s => s.TableSize(rows, columns));
        return grid;
    }

    private static GridLayout CalendarRow(ColumnLayout grid, int columns, GridTrack height, int rowIndex)
    {
        var tracks = new GridTrack[columns];
        Array.Fill(tracks, GridTrack.Star);
        var row = new GridLayout(tracks, [height]);
        row.Role(SemanticRole.Row).Semantics(s => s.RowIndex(rowIndex));
        grid.Add(row);
        return row;
    }

    private ColumnLayout BuildMonthView()
    {
        ColumnLayout grid = CalendarGrid(7, 7, 0);
        if (_toggle is not null)
            grid.Semantics(static s => s.Multiselectable());
        GridLayout header = CalendarRow(grid, 7, CalendarViewStyles.DayOfWeekHeight, 0);
        for (int c = 0; c < 7; c++)
        {
            int column = c;
            // WinUI's default FirstDayOfWeek is Sunday, independent of regional calendar conventions.
            DayOfWeek Day() => (DayOfWeek)(((int)FirstDayOfWeek + column) % 7);
            header.Add(UI.Text(() => UiLocale.Current.Dates.Format.GetShortestDayName(Day()))
                .FontSize(12)
                .FontWeight(600)
                .Color(CalendarViewStyles.DayOfWeekForeground)
                .AlignSelf(Align.Center)
                .Role(SemanticRole.ColumnHeader)
                .Semantics(s => s.Name(UiLocale.Current.Dates.Format.GetDayName(Day())).Cell(0, column)));
        }

        GridLayout week = header;

        for (int i = 0; i < 42; i++)
        {
            int index = i;
            if (index % 7 == 0)
                week = CalendarRow(grid, 7, CalendarViewStyles.DayCellSize, (index / 7) + 1);
            TextNode text = UI.Text(string.Empty).FontSize(14).FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
            StackLayout cell = UI.Stack(text)
                .AlignItems(Align.Center)
                .Width(CalendarViewStyles.DayCellSize)
                .Height(CalendarViewStyles.DayCellSize)
                .AlignSelf(Align.Center)
                .Style(() =>
                {
                    DateOnly display = DisplayDate;
                    if (!TryGetDayCellDate(index, display, out DateOnly d))
                        return CalendarViewStyles.OutOfMonthCell;
                    if (IsDateSelected(d))
                        return CalendarViewStyles.SelectedCell;
                    if (d == DateOnly.FromDateTime(DateTime.Today))
                        return CalendarViewStyles.TodayCell;
                    return d.Year == display.Year && d.Month == display.Month
                        ? CalendarViewStyles.DayCell
                        : CalendarViewStyles.OutOfMonthCell;
                })
                .Selectable(
                    () => TryGetDayCellDate(index, DisplayDate, out DateOnly d) && IsDateSelected(d),
                    () =>
                    {
                        if (TryGetDayCellDate(index, _displayDate.Peek(), out DateOnly d))
                            SelectDay(d);
                    },
                    enterSelects: true)
                .Role(SemanticRole.GridCell)
                .OnFocusChanged(focused => _focusInsideMonth.Value = focused || IsFocusIn(_dayCells))
                .Semantics(s =>
                {
                    s.Cell((index / 7) + 1, index % 7);
                    if (TryGetDayCellDate(index, DisplayDate, out DateOnly d))
                    {
                        s.Name(UiLocale.Current.Dates.LongDate(d));
                        if (_dayContent.Value?.Invoke(d)?.Name is { Length: > 0 } extra)
                            s.Description(extra);
                        if (d == DateOnly.FromDateTime(DateTime.Today))
                            s.Current(SemanticCurrent.Date); // Today, ringed on screen.
                    }
                });
            cell.Clickable(() =>
            {
                if (TryGetDayCellDate(index, _displayDate.Peek(), out DateOnly d))
                    SelectDay(d);
            });
            _dayTexts[i] = text;
            _dayCells[i] = cell;
            week.Add(cell);
        }

        for (int i = 0; i < 42; i++)
        {
            int index = i;
            _dayCells[i].TabStop(() => !_focusInsideMonth.Value && MonthEntryIndex() == index);
        }

        return grid;
    }

    private ColumnLayout BuildYearView()
    {
        ColumnLayout grid = CalendarGrid(3, 4, CalendarViewStyles.YearDecadeRowGap);
        GridLayout row = null!;
        for (int i = 0; i < 12; i++)
        {
            int month = i + 1;
            int index = i;
            if (index % 4 == 0)
                row = CalendarRow(grid, 4, CalendarViewStyles.YearDecadeRowHeight, index / 4);
            TextNode text = UI.Text(() => UiLocale.Current.Dates.Format.GetAbbreviatedMonthName(month)).FontSize(14).MaxLines(1);
            StackLayout cell = UI.Stack(text)
                .AlignItems(Align.Center)
                .Width(CalendarViewStyles.GridCellSize)
                .Height(CalendarViewStyles.GridCellSize)
                .AlignSelf(Align.Center)
                .Style(() =>
                {
                    int year = DisplayDate.Year;
                    if (SelectedDate is { } sel && sel.Year == year && sel.Month == month)
                        return CalendarViewStyles.SelectedGridCell;
                    DateOnly today = DateOnly.FromDateTime(DateTime.Today);
                    if (today.Year == year && today.Month == month)
                        return CalendarViewStyles.CurrentPeriodCell;
                    return CalendarViewStyles.GridCell;
                })
                .Selectable(
                    () => SelectedDate is { } sel && sel.Year == DisplayDate.Year && sel.Month == month,
                    () => SelectMonth(month),
                    enterSelects: true)
                .Role(SemanticRole.GridCell)
                .OnFocusChanged(focused => _focusInsideYear.Value = focused || IsFocusIn(_monthCells))
                .Semantics(s =>
                {
                    int year = DisplayDate.Year;
                    s.Name(YearMonth(new DateOnly(year, month, 1))).Cell(index / 4, index % 4);
                    DateOnly today = DateOnly.FromDateTime(DateTime.Today);
                    if (today.Year == year && today.Month == month)
                        s.Current(SemanticCurrent.Date); // This month, ringed on screen.
                });
            cell.Clickable(() => SelectMonth(month));
            _monthCells[i] = cell;
            row.Add(cell);
        }

        for (int i = 0; i < 12; i++)
        {
            int index = i;
            _monthCells[i].TabStop(() => !_focusInsideYear.Value && YearEntryIndex() == index);
        }

        return grid;
    }

    private ColumnLayout BuildDecadeView()
    {
        ColumnLayout grid = CalendarGrid(3, 4, CalendarViewStyles.YearDecadeRowGap);
        GridLayout row = null!;
        for (int i = 0; i < 12; i++)
        {
            int index = i;
            if (index % 4 == 0)
                row = CalendarRow(grid, 4, CalendarViewStyles.YearDecadeRowHeight, index / 4);
            TextNode text = UI.Text(string.Empty).FontSize(14).FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
            StackLayout cell = UI.Stack(text)
                .AlignItems(Align.Center)
                .Width(CalendarViewStyles.GridCellSize)
                .Height(CalendarViewStyles.GridCellSize)
                .AlignSelf(Align.Center)
                .Style(() =>
                {
                    int decadeStart = (DisplayDate.Year / 10) * 10;
                    int year = decadeStart + index;
                    if (year < 1 || year > 9999)
                        return CalendarViewStyles.OutOfDecadeCell;
                    if (SelectedDate is { } sel && sel.Year == year)
                        return CalendarViewStyles.SelectedGridCell;
                    if (DateOnly.FromDateTime(DateTime.Today).Year == year)
                        return CalendarViewStyles.CurrentPeriodCell;
                    return index < 10 && year >= decadeStart
                        ? CalendarViewStyles.GridCell
                        : CalendarViewStyles.OutOfDecadeCell;
                })
                .Selectable(
                    () =>
                    {
                        int year = ((DisplayDate.Year / 10) * 10) + index;
                        return SelectedDate is { } sel && sel.Year == year;
                    },
                    () =>
                    {
                        int year = ((_displayDate.Peek().Year / 10) * 10) + index;
                        SelectYear(year);
                    },
                    enterSelects: true)
                .Role(SemanticRole.GridCell)
                .OnFocusChanged(focused => _focusInsideDecade.Value = focused || IsFocusIn(_yearCells))
                .Semantics(s =>
                {
                    s.Cell(index / 4, index % 4);
                    if (DateOnly.FromDateTime(DateTime.Today).Year == ((DisplayDate.Year / 10) * 10) + index)
                        s.Current(SemanticCurrent.Date); // This year, ringed on screen.
                });
            cell.Clickable(() =>
            {
                int year = ((_displayDate.Peek().Year / 10) * 10) + index;
                SelectYear(year);
            });
            _yearTexts[i] = text;
            _yearCells[i] = cell;
            row.Add(cell);
        }

        for (int i = 0; i < 12; i++)
        {
            int index = i;
            _yearCells[i].TabStop(() => !_focusInsideDecade.Value && DecadeEntryIndex() == index);
        }

        return grid;
    }

    private void OnBoundSelectionChanged(DateOnly? value)
    {
        if (!_hasLastBoundSelection)
        {
            _hasLastBoundSelection = true;
            _lastBoundSelection = value;
            return;
        }

        if (value == _lastBoundSelection)
            return;
        _lastBoundSelection = value;
        if (value is { } d)
            SetDisplayDate(new DateOnly(d.Year, d.Month, 1));
    }

    private void SetDisplayMode(CalendarDisplayMode mode)
    {
        if ((byte)mode > (byte)CalendarDisplayMode.Decade)
            return;
        if (_displayMode.Peek() == (byte)mode)
            return;
        _displayMode.Value = (byte)mode;
        SyncDisplay();
    }

    private void SetDisplayDate(DateOnly value)
    {
        DateOnly clamped = ClampMonthDate(value);
        if (_displayDate.Peek() == clamped)
            return;
        _displayDate.Value = clamped;
        SyncDisplay();
    }

    private DateOnly ClampMonthDate(DateOnly value)
    {
        if (MinDate is { } min && new DateOnly(value.Year, value.Month, DateTime.DaysInMonth(value.Year, value.Month)) < min)
            return min;
        if (MaxDate is { } max && new DateOnly(value.Year, value.Month, 1) > max)
            return max;
        return value;
    }

    private void SyncDisplay()
    {
        DateOnly display = _displayDate.Peek();
        byte mode = _displayMode.Peek();

        _monthView.IsVisible = mode == (byte)CalendarDisplayMode.Month;
        _yearView.IsVisible = mode == (byte)CalendarDisplayMode.Year;
        _decadeView.IsVisible = mode == (byte)CalendarDisplayMode.Decade;

        _prevButton.IsEnabled = CanGoPrevious(display, mode);
        _nextButton.IsEnabled = CanGoNext(display, mode);

        for (int i = 0; i < 42; i++)
        {
            if (TryGetDayCellDate(i, display, out DateOnly d))
            {
                _dayTexts[i].Content = _formats.LocalizeDigits(d.Day.ToString(CultureInfo.InvariantCulture));
                _dayCells[i].IsEnabled = Reactive.Untracked(() => IsDateSelectable(d));
            }
            else
            {
                _dayTexts[i].Content = string.Empty;
                _dayCells[i].IsEnabled = false;
            }
        }

        for (int i = 0; i < 12; i++)
            _monthCells[i].IsEnabled = IsMonthInRange(display.Year, i + 1);

        int decadeStart = (display.Year / 10) * 10;
        for (int i = 0; i < 12; i++)
        {
            int year = decadeStart + i;
            if (year >= 1 && year <= 9999)
            {
                _yearTexts[i].Content = _formats.LocalizeDigits(year.ToString(CultureInfo.InvariantCulture));
                _yearCells[i].IsEnabled = IsYearInRange(year);
            }
            else
            {
                _yearTexts[i].Content = string.Empty;
                _yearCells[i].IsEnabled = false;
            }
        }
    }

    private void DrillOut()
    {
        byte mode = _displayMode.Peek();
        if (mode == (byte)CalendarDisplayMode.Month)
            SetDisplayMode(CalendarDisplayMode.Year);
        else if (mode == (byte)CalendarDisplayMode.Year)
            SetDisplayMode(CalendarDisplayMode.Decade);
    }

    private void GoPrevious()
    {
        DateOnly display = _displayDate.Peek();
        byte mode = _displayMode.Peek();
        if (!CanGoPrevious(display, mode))
            return;

        switch (mode)
        {
            case (byte)CalendarDisplayMode.Month:
            {
                int year = display.Month == 1 ? display.Year - 1 : display.Year;
                int month = display.Month == 1 ? 12 : display.Month - 1;
                SetDisplayDate(new DateOnly(year, month, 1));
                break;
            }

            case (byte)CalendarDisplayMode.Year:
            {
                int year = Math.Max(1, display.Year - 1);
                SetDisplayDate(ClampMonthInYear(year, display.Month));
                break;
            }

            default:
            {
                int year = Math.Max(1, display.Year - 10);
                SetDisplayDate(ClampMonthInYear(year, display.Month));
                break;
            }
        }
    }

    private void GoNext()
    {
        DateOnly display = _displayDate.Peek();
        byte mode = _displayMode.Peek();
        if (!CanGoNext(display, mode))
            return;

        switch (mode)
        {
            case (byte)CalendarDisplayMode.Month:
            {
                int year = display.Month == 12 ? display.Year + 1 : display.Year;
                int month = display.Month == 12 ? 1 : display.Month + 1;
                SetDisplayDate(new DateOnly(year, month, 1));
                break;
            }

            case (byte)CalendarDisplayMode.Year:
            {
                int year = Math.Min(9999, display.Year + 1);
                SetDisplayDate(ClampMonthInYear(year, display.Month));
                break;
            }

            default:
            {
                int year = Math.Min(9999, display.Year + 10);
                SetDisplayDate(ClampMonthInYear(year, display.Month));
                break;
            }
        }
    }

    private void SelectDay(DateOnly date)
    {
        if (!IsDateSelectable(date))
            return;
        DateOnly current = _displayDate.Peek();
        if (date.Year != current.Year || date.Month != current.Month)
            SetDisplayDate(new DateOnly(date.Year, date.Month, 1));
        if (_toggle is { } toggle)
            toggle(date);
        else
            _select(date);
    }

    private void SelectMonth(int month)
    {
        int year = _displayDate.Peek().Year;
        if (!IsMonthInRange(year, month))
            return;
        bool focusGrid = IsFocusIn(_monthCells);
        SetDisplayDate(new DateOnly(year, month, 1));
        SetDisplayMode(CalendarDisplayMode.Month);
        if (focusGrid)
            FocusActiveCell();
    }

    private void SelectYear(int year)
    {
        if (year < 1 || year > 9999 || !IsYearInRange(year))
            return;
        bool focusGrid = IsFocusIn(_yearCells);
        SetDisplayDate(ClampMonthInYear(year, _displayDate.Peek().Month));
        SetDisplayMode(CalendarDisplayMode.Year);
        if (focusGrid)
            FocusActiveCell();
    }

    private DateOnly ClampMonthInYear(int year, int preferredMonth)
    {
        int minMonth = MinDate is { } min && min.Year == year ? min.Month : 1;
        int maxMonth = MaxDate is { } max && max.Year == year ? max.Month : 12;
        return new DateOnly(year, Math.Min(Math.Max(preferredMonth, minMonth), maxMonth), 1);
    }

    private bool CanGoPrevious(DateOnly display, byte mode) => mode switch
    {
        (byte)CalendarDisplayMode.Month => (display.Year > 1 || display.Month > 1)
            && (MinDate is not { } min || display.Year > min.Year || (display.Year == min.Year && display.Month > min.Month)),
        (byte)CalendarDisplayMode.Year => display.Year > 1 && (MinDate is not { } min || display.Year > min.Year),
        _ => (display.Year / 10) * 10 > 0 && (MinDate is not { } min || (display.Year / 10) * 10 > min.Year),
    };

    private bool CanGoNext(DateOnly display, byte mode) => mode switch
    {
        (byte)CalendarDisplayMode.Month => (display.Year < 9999 || display.Month < 12)
            && (MaxDate is not { } max || display.Year < max.Year || (display.Year == max.Year && display.Month < max.Month)),
        (byte)CalendarDisplayMode.Year => display.Year < 9999 && (MaxDate is not { } max || display.Year < max.Year),
        _ => ((display.Year / 10) * 10) + 10 <= 9999 && (MaxDate is not { } max || ((display.Year / 10) * 10) + 9 < max.Year),
    };

    private bool IsDateInRange(DateOnly date) =>
        (MinDate is not { } min || date >= min) && (MaxDate is not { } max || date <= max);

    private bool IsDateSelectable(DateOnly date) => IsDateInRange(date) && _selectable.Value?.Invoke(date) != false;

    private bool IsMonthInRange(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        return (MinDate is not { } min || last >= min) && (MaxDate is not { } max || first <= max);
    }

    private bool IsYearInRange(int year)
    {
        var first = new DateOnly(year, 1, 1);
        var last = new DateOnly(year, 12, 31);
        return (MinDate is not { } min || last >= min) && (MaxDate is not { } max || first <= max);
    }

    private int MonthEntryIndex()
    {
        DateOnly display = DisplayDate;
        if (_isSelected is not null)
        {
            for (int i = 0; i < 42; i++)
            {
                if (TryGetDayCellDate(i, display, out DateOnly d) && IsDateSelected(d) && _dayCells[i] is { IsEffectivelyEnabled: true })
                    return i;
            }
        }
        else if (SelectedDate is { } sel)
        {
            int selIdx = FindDayCellIndex(sel, display);
            if (selIdx >= 0 && _dayCells[selIdx] is { IsEffectivelyEnabled: true })
                return selIdx;
        }

        int todayIdx = FindDayCellIndex(DateOnly.FromDateTime(DateTime.Today), display);
        if (todayIdx >= 0 && _dayCells[todayIdx] is { IsEffectivelyEnabled: true })
            return todayIdx;

        int monthStart = FindDayCellIndex(new DateOnly(display.Year, display.Month, 1), display);
        for (int i = Math.Max(0, monthStart); i < 42; i++)
        {
            if (_dayCells[i] is { IsEffectivelyEnabled: true })
                return i;
        }

        for (int i = 0; i < 42; i++)
        {
            if (_dayCells[i] is { IsEffectivelyEnabled: true })
                return i;
        }

        return -1;
    }

    private int YearEntryIndex()
    {
        int year = DisplayDate.Year;
        if (SelectedDate is { } sel && sel.Year == year && _monthCells[sel.Month - 1] is { IsEffectivelyEnabled: true })
            return sel.Month - 1;
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        if (today.Year == year && _monthCells[today.Month - 1] is { IsEffectivelyEnabled: true })
            return today.Month - 1;
        for (int i = 0; i < 12; i++)
        {
            if (_monthCells[i] is { IsEffectivelyEnabled: true })
                return i;
        }

        return -1;
    }

    private int DecadeEntryIndex()
    {
        int decadeStart = (DisplayDate.Year / 10) * 10;
        if (SelectedDate is { } sel)
        {
            int selIdx = sel.Year - decadeStart;
            if ((uint)selIdx < 12u && _yearCells[selIdx] is { IsEffectivelyEnabled: true })
                return selIdx;
        }

        int todayIdx = DateOnly.FromDateTime(DateTime.Today).Year - decadeStart;
        if ((uint)todayIdx < 12u && _yearCells[todayIdx] is { IsEffectivelyEnabled: true })
            return todayIdx;

        for (int i = 0; i < 12; i++)
        {
            if (_yearCells[i] is { IsEffectivelyEnabled: true })
                return i;
        }

        return -1;
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (mods != KeyModifiers.None)
            return;

        NamedKey key = e.Key.Named;
        if (key == NamedKey.PageUp)
        {
            bool inGrid = IsFocusInCurrentGrid();
            GoPrevious();
            if (inGrid)
                FocusActiveCell();
            e.Handled = true;
            return;
        }

        if (key == NamedKey.PageDown)
        {
            bool inGrid = IsFocusInCurrentGrid();
            GoNext();
            if (inGrid)
                FocusActiveCell();
            e.Handled = true;
            return;
        }

        if (e.Target is not StackLayout target)
            return;

        bool rtl = ResolvedDirection == LayoutDirection.RightToLeft;
        int horizontal = rtl ? -1 : 1;

        int dayIdx = Array.IndexOf(_dayCells, target);
        if (dayIdx >= 0)
        {
            HandleMonthKey(key, dayIdx, horizontal, e);
            return;
        }

        int monthIdx = Array.IndexOf(_monthCells, target);
        if (monthIdx >= 0)
        {
            HandleYearKey(key, monthIdx, horizontal, e);
            return;
        }

        int yearIdx = Array.IndexOf(_yearCells, target);
        if (yearIdx >= 0)
            HandleDecadeKey(key, yearIdx, horizontal, e);
    }

    private void HandleMonthKey(NamedKey key, int dayIdx, int horizontal, KeyEventArgs e)
    {
        DateOnly display = _displayDate.Peek();
        if (key == NamedKey.Home)
        {
            int start = Math.Max(0, FindDayCellIndex(new DateOnly(display.Year, display.Month, 1), display));
            for (int i = start; i < 42; i++)
            {
                if (_dayCells[i].IsEffectivelyEnabled && _dayCells[i].Focus())
                    break;
            }

            e.Handled = true;
            return;
        }

        if (key == NamedKey.End)
        {
            int daysInMonth = DateTime.DaysInMonth(display.Year, display.Month);
            int end = Math.Min(41, FindDayCellIndex(new DateOnly(display.Year, display.Month, daysInMonth), display));
            for (int i = end; i >= 0; i--)
            {
                if (_dayCells[i].IsEffectivelyEnabled && _dayCells[i].Focus())
                    break;
            }

            e.Handled = true;
            return;
        }

        int delta = key switch
        {
            NamedKey.ArrowLeft => -horizontal,
            NamedKey.ArrowRight => horizontal,
            NamedKey.ArrowUp => -7,
            NamedKey.ArrowDown => 7,
            _ => 0,
        };
        if (delta == 0 || !TryGetDayCellDate(dayIdx, display, out DateOnly currentDate))
            return;

        e.Handled = true;
        int targetDayNumber = currentDate.DayNumber + delta;
        if ((uint)targetDayNumber > (uint)DateOnly.MaxValue.DayNumber)
            return;

        DateOnly targetDate = DateOnly.FromDayNumber(targetDayNumber);
        if (MinDate is { } min && targetDate < min)
        {
            if (currentDate <= min)
                return;
            targetDate = min;
        }
        else if (MaxDate is { } max && targetDate > max)
        {
            if (currentDate >= max)
                return;
            targetDate = max;
        }

        // Past the dates that may not be chosen, in the direction of the step, as far as the range goes.
        for (int tries = 0; !IsDateSelectable(targetDate); tries++)
        {
            int next = targetDate.DayNumber + delta;
            if (tries == 366 || (uint)next > (uint)DateOnly.MaxValue.DayNumber || !IsDateInRange(DateOnly.FromDayNumber(next)))
                return;
            targetDate = DateOnly.FromDayNumber(next);
        }

        int nextIdx = FindDayCellIndex(targetDate, display);
        if ((uint)nextIdx < 42u && _dayCells[nextIdx].IsEffectivelyEnabled)
        {
            _dayCells[nextIdx].Focus();
            return;
        }

        SetDisplayDate(new DateOnly(targetDate.Year, targetDate.Month, 1));
        int newIdx = FindDayCellIndex(targetDate, _displayDate.Peek());
        if (newIdx >= 0)
            _dayCells[newIdx].Focus();
    }

    private void HandleYearKey(NamedKey key, int monthIdx, int horizontal, KeyEventArgs e)
    {
        if (key == NamedKey.Home)
        {
            FocusFirstEnabled(_monthCells, 0, 1);
            e.Handled = true;
            return;
        }

        if (key == NamedKey.End)
        {
            FocusFirstEnabled(_monthCells, 11, -1);
            e.Handled = true;
            return;
        }

        int delta = key switch
        {
            NamedKey.ArrowLeft => -horizontal,
            NamedKey.ArrowRight => horizontal,
            NamedKey.ArrowUp => -4,
            NamedKey.ArrowDown => 4,
            _ => 0,
        };
        if (delta == 0)
            return;

        e.Handled = true;
        int next = monthIdx + delta;
        int year = _displayDate.Peek().Year;
        if ((uint)next < 12u)
        {
            if (_monthCells[next].IsEffectivelyEnabled)
                _monthCells[next].Focus();
            return;
        }

        int targetYear = year + (next < 0 ? -1 : 1);
        int targetMonthIdx = next < 0 ? next + 12 : next - 12;
        if (targetYear < 1 || targetYear > 9999 || !IsMonthInRange(targetYear, targetMonthIdx + 1))
            return;

        SetDisplayDate(new DateOnly(targetYear, targetMonthIdx + 1, 1));
        if (_monthCells[targetMonthIdx].IsEffectivelyEnabled)
            _monthCells[targetMonthIdx].Focus();
    }

    private void HandleDecadeKey(NamedKey key, int yearIdx, int horizontal, KeyEventArgs e)
    {
        if (key == NamedKey.Home)
        {
            FocusFirstEnabled(_yearCells, 0, 1);
            e.Handled = true;
            return;
        }

        if (key == NamedKey.End)
        {
            FocusFirstEnabled(_yearCells, 11, -1);
            e.Handled = true;
            return;
        }

        int delta = key switch
        {
            NamedKey.ArrowLeft => -horizontal,
            NamedKey.ArrowRight => horizontal,
            NamedKey.ArrowUp => -4,
            NamedKey.ArrowDown => 4,
            _ => 0,
        };
        if (delta == 0)
            return;

        e.Handled = true;
        int next = yearIdx + delta;
        int decadeStart = (_displayDate.Peek().Year / 10) * 10;
        int targetYear = decadeStart + next;
        if (targetYear < 1 || targetYear > 9999 || !IsYearInRange(targetYear))
            return;

        if ((uint)next < 12u)
        {
            if (_yearCells[next].IsEffectivelyEnabled)
                _yearCells[next].Focus();
            return;
        }

        int newDecadeYear = Math.Clamp(targetYear, 1, 9999);
        SetDisplayDate(ClampMonthInYear(newDecadeYear, _displayDate.Peek().Month));
        int newIdx = targetYear - ((_displayDate.Peek().Year / 10) * 10);
        if ((uint)newIdx < 12u && _yearCells[newIdx].IsEffectivelyEnabled)
            _yearCells[newIdx].Focus();
    }

    private bool IsFocusInCurrentGrid() => DisplayMode switch
    {
        CalendarDisplayMode.Month => IsFocusIn(_dayCells),
        CalendarDisplayMode.Year => IsFocusIn(_monthCells),
        _ => IsFocusIn(_yearCells),
    };

    private bool IsFocusIn(StackLayout[] cells) =>
        WindowHost?.FocusedNode is { } focused && Array.IndexOf(cells, focused) >= 0;

    private static void FocusFirstEnabled(StackLayout[] cells, int start, int step)
    {
        for (int i = start; (uint)i < (uint)cells.Length; i += step)
        {
            if (cells[i].IsEffectivelyEnabled && cells[i].Focus())
                return;
        }
    }

    // How many days of the month before lie ahead of the first day of this one in its week.
    private int LeadingDays(DateOnly first) => ((int)first.DayOfWeek - (int)FirstDayOfWeek + 7) % 7;

    private bool TryGetDayCellDate(int index, DateOnly display, out DateOnly date)
    {
        var first = new DateOnly(display.Year, display.Month, 1);
        int offset = LeadingDays(first);
        int dayNumber = first.DayNumber - offset + index;
        if ((uint)dayNumber > (uint)DateOnly.MaxValue.DayNumber)
        {
            date = default;
            return false;
        }

        date = DateOnly.FromDayNumber(dayNumber);
        return true;
    }

    private int FindDayCellIndex(DateOnly target, DateOnly display)
    {
        var first = new DateOnly(display.Year, display.Month, 1);
        int offset = LeadingDays(first);
        int index = target.DayNumber - (first.DayNumber - offset);
        return (uint)index < 42u ? index : -1;
    }

    private static string FormatDecadeHeader(int year)
    {
        int start = (year / 10) * 10;
        int first = Math.Max(1, start);
        int last = Math.Min(9999, start + 9);
        return UiLocale.Current.Dates.LocalizeDigits($"{first.ToString(CultureInfo.InvariantCulture)} - {last.ToString(CultureInfo.InvariantCulture)}");
    }

    private static string YearMonth(DateOnly date)
    {
        UiDateFormats dates = UiLocale.Current.Dates;
        return dates.LocalizeDigits(date.ToString(dates.Format.YearMonthPattern, dates.Format));
    }

    private string Header() => DisplayMode switch
    {
        CalendarDisplayMode.Month => YearMonth(DisplayDate),
        CalendarDisplayMode.Year => PickerHelpers.Number(DisplayDate.Year),
        _ => FormatDecadeHeader(DisplayDate.Year),
    };
}

/// <summary>
/// A button that shows a formatted date (or placeholder) and opens a <see cref="CalendarViewNode"/> inside a
/// light-dismissed popup: WinUI's <c>CalendarDatePicker</c>. Made by
/// <see cref="FluentUI.CalendarDatePicker(Func{Nullable{DateOnly}}, Action{Nullable{DateOnly}}, ContentSlot?, Nullable{DateOnly}, Nullable{DateOnly}, string?)"/> or
/// <see cref="FluentUI.CalendarDatePicker(Nullable{DateOnly}, ContentSlot?, Nullable{DateOnly}, Nullable{DateOnly}, string?)"/>.
/// </summary>
public sealed partial class CalendarDatePickerNode : Layout
{
    private readonly Func<DateOnly?> _date;
    private readonly Action<DateOnly?> _setDate;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<Func<DateOnly?>> _minDate;
    private readonly Signal<Func<DateOnly?>> _maxDate;
    private Func<DateOnly, bool>? _selectable;
    private Func<DateOnly, ContentSlot?>? _dayContent;
    private DayOfWeek _firstDay = DayOfWeek.Sunday;
    private bool _weekFollowsRegion;
    private readonly TextNode _label;
    private readonly ContentSlot? _placeholder;
    private readonly Signal<Func<string?>?> _format = new(null);
    private readonly string? _dateFormat;
    private CalendarViewNode? _calendar;
    private readonly PickerValidation _validation;

    internal CalendarDatePickerNode(
        Func<DateOnly?> date,
        Action<DateOnly?> setDate,
        ContentSlot? placeholder,
        DateOnly? minDate,
        DateOnly? maxDate,
        string? dateFormat)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(setDate);
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));

        _date = date;
        _setDate = setDate;
        _placeholder = placeholder;
        _minDate = new(() => minDate);
        _maxDate = new(() => maxDate);
        _dateFormat = string.IsNullOrEmpty(dateFormat) ? null : dateFormat;

        _label = UI.Text(() => DateText ?? PlaceholderText).FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        _label.Style(() => Date is not null ? ComboBoxStyles.LabelStyle : ComboBoxStyles.PlaceholderStyle);
        _label.InteractionStateFrom(this);

        Node icon = UI.Icon(Glyphs.Calendar)
            .Width(CalendarDatePickerStyles.IconSize)
            .Height(CalendarDatePickerStyles.IconSize)
            .Style(CalendarDatePickerStyles.IconStyle);
        icon.InteractionStateFrom(this);

        StackLayout value = UI.Stack(_label).Grow().Padding(start: 12, top: 5, bottom: 7);
        // Content other than text takes the label's place while there is no date.
        if (placeholder is { IsText: false })
        {
            Node hint = placeholder.ToNode();
            hint.InteractionStateFrom(this);
            value.Add(hint);
            Binding<bool>.Start(this, () => Date is not null, (_, set) =>
            {
                _label.IsVisible = set;
                hint.IsVisible = !set;
            });
        }

        RowLayout row = UI.Row(
                value,
                UI.Stack(icon).Padding(start: 12, end: 10))
            .AlignItems(Align.Baseline) // The icon centred on the date's letters.
            .MinHeight(CalendarDatePickerStyles.MinHeight);

        _validation = new PickerValidation(this, AddChild, SetErrorBorder);
        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinWidth(CalendarDatePickerStyles.MinWidth)
            .Clickable(Click)
            .Role(SemanticRole.ComboBox);
        ContentPadding = default;
        this.OnControlKeyDown(OnKeyDown);

        PopupNode popup = null!;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Gap = FlyoutStyles.TargetGap,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = row, // The frame: a validation message is below the flyout's anchor.
            Adjustments = PopupAdjustments.All,
            Dismissed = () => _open.Value = false,
            Opened = OnPopupOpened,
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => BuildPopup(popup), options);
        Popup = popup;
        AttachFragment(popup);
        SemanticBehaviour = this;
    }

    /// <summary>The currently selected date, or <see langword="null"/> for none; tracked.</summary>
    public DateOnly? Date => _date();

    /// <summary>The earliest selectable date, or <see langword="null"/> for none; tracked.</summary>
    public DateOnly? MinDate => _minDate.Value();

    /// <summary>The latest selectable date, or <see langword="null"/> for none; tracked.</summary>
    public DateOnly? MaxDate => _maxDate.Value();

    /// <summary>Bounds the calendar's selectable dates by two functions (<see cref="CalendarViewNode.DateRange"/>).</summary>
    /// <param name="minimum">Reads the earliest selectable date; tracked.</param>
    /// <param name="maximum">Reads the latest selectable date; tracked.</param>
    public CalendarDatePickerNode DateRange(Func<DateOnly?> minimum, Func<DateOnly?> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        _minDate.Value = minimum;
        _maxDate.Value = maximum;
        return this;
    }

    /// <summary>Says which dates the calendar lets the user choose (<see cref="CalendarViewNode.SelectableDates"/>).</summary>
    /// <param name="isSelectable">Whether a date may be chosen; what it reads is tracked.</param>
    public CalendarDatePickerNode SelectableDates(Func<DateOnly, bool> isSelectable)
    {
        ArgumentNullException.ThrowIfNull(isSelectable);
        _selectable = isSelectable;
        return this;
    }

    /// <summary>Shows more in the calendar's day cells (<see cref="CalendarViewNode.DayContent"/>).</summary>
    /// <param name="content">What a date's cell shows, or <see langword="null"/> for nothing; what it reads is tracked.</param>
    public CalendarDatePickerNode DayContent(Func<DateOnly, ContentSlot?> content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _dayContent = content;
        return this;
    }

    /// <summary>Starts the calendar's week on <paramref name="day"/>; Sunday by default, as WinUI's.</summary>
    public CalendarDatePickerNode StartsWeekOn(DayOfWeek day)
    {
        _firstDay = day;
        _weekFollowsRegion = false;
        return this;
    }

    /// <summary>Starts the calendar's week on the day the window's region does.</summary>
    public CalendarDatePickerNode StartsWeekAsRegion()
    {
        _weekFollowsRegion = true;
        return this;
    }

    private UiDateFormats Dates => (IsMounted ? UiLocale.At(this) : UiLocale.Current).Dates;

    /// <summary>The explicit date format or the region's short date pattern.</summary>
    public string DateFormat => CustomFormat ?? Dates.Format.ShortDatePattern;

    private string? CustomFormat => _format.Value is { } read ? read() is { Length: > 0 } format ? format : null : _dateFormat;

    /// <summary>Reads the date pattern from a function, replacing the one the picker was made with.</summary>
    /// <param name="dateFormat">Reads the pattern, or <see langword="null"/> for the region's short date; tracked.</param>
    public CalendarDatePickerNode Format(Func<string?> dateFormat)
    {
        ArgumentNullException.ThrowIfNull(dateFormat);
        _format.Value = dateFormat;
        return this;
    }

    /// <summary>The placeholder shown when no date is selected: the application's, or <see cref="ControlStrings.PickADate"/>; tracked.</summary>
    public string PlaceholderText => _placeholder?.Name ?? (IsMounted ? ControlStrings.At(this) : ControlStrings.Current).PickADate;

    /// <summary>The calendar drop-down popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the calendar popup is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    internal string? DateText => Date is not { } d ? null :
        CustomFormat is { } format ? d.ToString(format, Dates.Format) : Dates.ShortDate(d);

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    // A click on the validation message below the picker is not a click on the picker.
    private void Click()
    {
        if (_validation.Opens())
            Open();
    }

    /// <summary>Opens the calendar popup.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the calendar popup.</summary>
    public void Close() => _open.Value = false;

    /// <summary>The picker's validation, shown below it; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _validation.Status;
        set => _validation.Status = value;
    }

    /// <inheritdoc/>
    protected override Rect FrameBounds => _validation.FrameOf(Bounds.Width, Bounds.Height);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints) => _validation.Arrange(children, constraints);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Close();
        _calendar = null;
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Invalid(_validation.IsError);
        semantics.Value(DateText).Placeholder(PlaceholderText).Expanded(open).HasPopup(PopupKind.Grid)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    /// <inheritdoc/>
    protected override bool PerformSemanticAction(in SemanticActionRequest request)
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

    private Node BuildPopup(PopupNode popup)
    {
        var calendar = new CalendarViewNode(
            _date,
            d =>
            {
                _setDate(d);
                Close();
            },
            null,
            null,
            inFlyout: true);
        calendar.DateRange(() => MinDate, () => MaxDate);
        if (_selectable is { } selectable)
            calendar.SelectableDates(selectable);
        if (_dayContent is { } dayContent)
            calendar.DayContent(dayContent);
        if (_weekFollowsRegion)
            calendar.StartsWeekAsRegion();
        else
            calendar.StartsWeekOn(_firstDay);
        _calendar = calendar;
        return UI.Stack(calendar)
            .Style(FlyoutStyles.Presenter)
            .EnterFrom(popup);
    }

    private void OnPopupOpened(WindowHost popup)
    {
        if (_calendar is null || !_calendar.FocusActiveCell())
            popup.MoveFocus();
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Target != this)
            return;
        if (PickerHelpers.IsOpenToggleChord(e))
        {
            if (_open.Peek())
                Close();
            else
                Open();
            e.Handled = true;
        }
    }
}

/// <summary>
/// A segmented Month | Day | Year date button that opens a three-column scrollable flyout with Accept and Dismiss
/// actions: WinUI's <c>DatePicker</c>. Made by <see cref="FluentUI.DatePicker(Func{DateOnly}, Action{DateOnly}, int, int)"/>
/// or <see cref="FluentUI.DatePicker(DateOnly, int, int)"/>.
/// </summary>
public sealed partial class DatePickerNode : Layout
{
    private readonly Func<DateOnly?> _date;
    private readonly Action<DateOnly> _setDate;
    private readonly Signal<bool> _open = new(false);
    private readonly PickerValidation _validation;
    private readonly Signal<int> _tempYear = new(2000);
    private readonly Signal<int> _tempMonth = new(1);
    private readonly Signal<int> _tempDay = new(1);
    private PickerColumnNode? _monthColumn;
    private PickerColumnNode? _dayColumn;
    private PickerColumnNode? _yearColumn;
    private readonly Signal<byte> _shown = new(7);
    private readonly Signal<string?> _monthFormat = new(null);
    private readonly Signal<string?> _dayFormat = new(null);
    private readonly Signal<string?> _yearFormat = new(null);
    private int _minYear;
    private int _maxYear;

    internal DatePickerNode(Func<DateOnly?> date, Action<DateOnly> setDate, int minYear, int maxYear)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(setDate);
        ArgumentOutOfRangeException.ThrowIfLessThan(minYear, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxYear, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxYear, minYear);

        _date = date;
        _setDate = setDate;
        _minYear = minYear;
        _maxYear = maxYear;

        TextNode monthText = UI.Text(() => SelectedDate is { } v ? MonthLabel(v.Month) : UiLocale.Current.Dates.MonthName).MaxLines(1);
        TextNode dayText = UI.Text(() => SelectedDate is { } v ? DayLabel(v) : UiLocale.Current.Dates.DayName)
            .FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        TextNode yearText = UI.Text(() => SelectedDate is { } v ? YearLabel(v.Year) : UiLocale.Current.Dates.YearName)
            .FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        foreach (TextNode text in (ReadOnlySpan<TextNode>)[monthText, dayText, yearText])
        {
            text.Style(() => SelectedDate is null ? ComboBoxStyles.PlaceholderStyle : ComboBoxStyles.LabelStyle);
            text.InteractionStateFrom(this);
        }

        RowLayout row = PickerHelpers.DateRow(
            UI.Row(monthText).AlignItems(Align.Center).Padding(start: 12, end: 8).Grow(2).MinWidth(100),
            UI.Row(dayText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44),
            UI.Row(yearText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(56),
            () => _shown.Value);

        _validation = new PickerValidation(this, AddChild, SetErrorBorder);
        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinWidth(DatePickerStyles.MinWidth)
            .MinHeight(DatePickerStyles.MinHeight)
            .Clickable(Click)
            .Role(SemanticRole.ComboBox);
        ContentPadding = default;
        this.OnControlKeyDown(OnKeyDown);

        PopupNode popup = null!;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Gap = FlyoutStyles.TargetGap,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = row, // The frame: a validation message is below the flyout's anchor.
            MatchesAnchorWidth = true,
            Adjustments = PopupAdjustments.All,
            Dismissed = () => _open.Value = false,
            Opened = OnPopupOpened,
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => BuildPopup(popup), options);
        Popup = popup;
        AttachFragment(popup);
        SemanticBehaviour = this;
    }

    /// <summary>The selected date, or today while none is selected; tracked.</summary>
    public DateOnly Date => _date() ?? DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// The selected date, or <see langword="null"/> while none is, when the segments say "month", "day" and "year", as
    /// WinUI's <c>DatePicker.SelectedDate</c>; tracked.
    /// </summary>
    public DateOnly? SelectedDate => _date();

    /// <summary>The earliest selectable year; read when the flyout opens.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The year is outside <c>1..9999</c>.</exception>
    public int MinYear
    {
        get => _minYear;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 9999);
            _minYear = value;
        }
    }

    /// <summary>The latest selectable year; read when the flyout opens.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The year is outside <c>1..9999</c>.</exception>
    public int MaxYear
    {
        get => _maxYear;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 9999);
            _maxYear = value;
        }
    }

    /// <summary>Whether the month is shown.</summary>
    public bool IsMonthVisible => (_shown.Value & 1) != 0;

    /// <summary>Whether the day is shown.</summary>
    public bool IsDayVisible => (_shown.Value & 2) != 0;

    /// <summary>Whether the year is shown.</summary>
    public bool IsYearVisible => (_shown.Value & 4) != 0;

    /// <summary>
    /// Chooses the parts of the date to ask for, as WinUI's <c>MonthVisible</c>, <c>DayVisible</c> and
    /// <c>YearVisible</c>: a card's expiry has no day, a birthday's reminder no year. A part left out keeps the value
    /// the date had.
    /// </summary>
    public DatePickerNode VisibleColumns(bool month = true, bool day = true, bool year = true)
    {
        _shown.Value = (byte)((month ? 1 : 0) | (day ? 2 : 0) | (year ? 4 : 0));
        return this;
    }

    /// <summary>
    /// Writes the parts with .NET custom date formats, such as <c>MM</c>, <c>dd ddd</c> and <c>yy</c>, with the region's
    /// names and digits; <see langword="null"/> keeps the month's name, the day's number and the year's.
    /// </summary>
    public DatePickerNode ColumnFormats(string? month = null, string? day = null, string? year = null)
    {
        _monthFormat.Value = month;
        _dayFormat.Value = day;
        _yearFormat.Value = year;
        return this;
    }

    private string MonthLabel(int month) => _monthFormat.Value is { } format
        ? PickerHelpers.Format(new DateOnly(2000, month, 1), format)
        : UiLocale.Current.Dates.Format.GetMonthName(month);

    private string DayLabel(DateOnly date) =>
        _dayFormat.Value is { } format ? PickerHelpers.Format(date, format) : PickerHelpers.Number(date.Day);

    private string YearLabel(int year) => _yearFormat.Value is { } format
        ? PickerHelpers.Format(new DateOnly(year, 1, 1), format)
        : PickerHelpers.Number(year);

    /// <summary>The date picker flyout popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the date picker flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    // A click on the validation message below the picker is not a click on the picker.
    private void Click()
    {
        if (_validation.Opens())
            Open();
    }

    /// <summary>Opens the date picker flyout.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the date picker flyout without committing uncommitted edits.</summary>
    public void Close() => _open.Value = false;

    /// <summary>The picker's validation, shown below it; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _validation.Status;
        set => _validation.Status = value;
    }

    /// <inheritdoc/>
    protected override Rect FrameBounds => _validation.FrameOf(Bounds.Width, Bounds.Height);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints) => _validation.Arrange(children, constraints);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Close();
        _monthColumn = null;
        _dayColumn = null;
        _yearColumn = null;
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Invalid(_validation.IsError);
        semantics.Value(SelectedDate is { } date ? UiLocale.Current.Dates.LongDate(date) : null).Expanded(open).HasPopup(PopupKind.Dialog)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    /// <inheritdoc/>
    protected override bool PerformSemanticAction(in SemanticActionRequest request)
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

    private Node BuildPopup(PopupNode popup)
    {
        DateOnly current = Reactive.Untracked(() => Date);
        int minYear = _minYear;
        int maxYear = Math.Max(_maxYear, minYear);
        // A year that is not asked for is kept, inside the range or not.
        int initYear = Reactive.Untracked(() => IsYearVisible) ? Math.Clamp(current.Year, minYear, maxYear) : current.Year;
        int initMonth = current.Month;
        int initMaxDay = DateTime.DaysInMonth(initYear, initMonth);
        int initDay = Math.Clamp(current.Day, 1, initMaxDay);
        _tempYear.Value = initYear;
        _tempMonth.Value = initMonth;
        _tempDay.Value = initDay;

        var monthCol = new PickerColumnNode(static () => 12, i => UI.Slot(() => MonthLabel(i + 1)),
            () => _tempMonth.Value - 1, i => SelectMonth(i + 1), null);
        var dayCol = new PickerColumnNode(() => DateTime.DaysInMonth(_tempYear.Value, _tempMonth.Value),
            i => UI.Slot(() => DayLabel(new DateOnly(_tempYear.Value, _tempMonth.Value,
                Math.Min(i + 1, DateTime.DaysInMonth(_tempYear.Value, _tempMonth.Value))))),
            () => _tempDay.Value - 1, i => _tempDay.Value = i + 1, null);
        var yearCol = new PickerColumnNode(() => maxYear - minYear + 1, i => UI.Slot(() => YearLabel(minYear + i)),
            () => _tempYear.Value - minYear, i => SelectYear(minYear + i), null);

        PickerHelpers.CloseWith(Close, monthCol, dayCol, yearCol);
        _monthColumn = monthCol;
        _dayColumn = dayCol;
        _yearColumn = yearCol;

        RowLayout columnsRow = PickerHelpers.DateRow(
            monthCol.Grow(2), dayCol.Grow(1), yearCol.Grow(1), () => _shown.Value, flyout: true);

        ColumnLayout root = UI.Column(
                columnsRow,
                FluentUI.Separator().AccessibilityHidden(),
                PickerHelpers.ActionBar(CommitAndClose, Close))
            .AlignItems(Align.Stretch)
            .MinWidth(DatePickerStyles.MinWidth);

        return UI.Stack(root)
            .Style(FlyoutStyles.Presenter)
            .EnterFrom(popup);
    }

    private void SelectMonth(int month)
    {
        _tempMonth.Value = month;
        SyncDayRange();
    }

    private void SelectYear(int year)
    {
        _tempYear.Value = year;
        SyncDayRange();
    }

    private void SyncDayRange()
    {
        int maxDay = DateTime.DaysInMonth(_tempYear.Peek(), _tempMonth.Peek());
        if (_tempDay.Peek() > maxDay)
            _tempDay.Value = maxDay;
    }

    private void CommitAndClose()
    {
        int year = _tempYear.Peek();
        int month = _tempMonth.Peek();
        int day = Math.Clamp(_tempDay.Peek(), 1, DateTime.DaysInMonth(year, month));
        _setDate(new DateOnly(year, month, day));
        Close();
    }

    private void OnPopupOpened(WindowHost popup)
    {
        _monthColumn?.ScrollToSelected();
        _dayColumn?.ScrollToSelected();
        _yearColumn?.ScrollToSelected();
        if (!PickerHelpers.FocusFirst(_monthColumn?.Parent))
            popup.MoveFocus();
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Target != this)
            return;
        if (PickerHelpers.IsOpenToggleChord(e))
        {
            if (_open.Peek())
                Close();
            else
                Open();
            e.Handled = true;
        }
    }
}

/// <summary>
/// A segmented Hour | Minute (| AM/PM) time button with a clock glyph that opens a scrollable column flyout with
/// Accept and Dismiss actions: WinUI's <c>TimePicker</c>. Made by
/// <see cref="FluentUI.TimePicker(Func{TimeOnly}, Action{TimeOnly}, bool, int)"/> or
/// <see cref="FluentUI.TimePicker(TimeOnly, bool, int)"/>.
/// </summary>
public sealed partial class TimePickerNode : Layout
{
    private readonly Func<TimeOnly?> _time;
    private readonly Action<TimeOnly> _setTime;
    private readonly Signal<bool> _open = new(false);
    private readonly PickerValidation _validation;
    private readonly Signal<sbyte> _clock;
    private int _minuteIncrement;
    private readonly Signal<int> _tempHour = new(0);
    private readonly Signal<int> _tempMinuteIndex = new(0);
    private int[] _minutes = [];
    private PickerColumnNode? _hourColumn;
    private PickerColumnNode? _minuteColumn;
    private PickerColumnNode? _periodColumn;

    internal TimePickerNode(Func<TimeOnly?> time, Action<TimeOnly> setTime, bool? use24HourClock, int minuteIncrement)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(setTime);

        _time = time;
        _setTime = setTime;
        _clock = new(use24HourClock is { } full ? (sbyte)(full ? 1 : 0) : (sbyte)-1);
        _minuteIncrement = Math.Clamp(minuteIncrement, 1, 59);

        TextNode hourText = UI.Text(() => SelectedTime is { } v ? FormatHour(v.Hour) : UiLocale.Current.Dates.HourName)
            .FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        TextNode minuteText = UI.Text(() => SelectedTime is { } v ? PickerHelpers.Number(v.Minute, "00") : UiLocale.Current.Dates.MinuteName)
            .FontFeatures(FontFeatures.TabularFigures).MaxLines(1);
        Node clockIcon = UI.Icon(Glyphs.Clock)
            .Width(TimePickerStyles.IconSize)
            .Height(TimePickerStyles.IconSize)
            .Style(CalendarDatePickerStyles.IconStyle);
        clockIcon.InteractionStateFrom(this);

        TextNode periodText = UI.Text(() => SelectedTime is { } v ? Period(v.Hour >= 12) : UiLocale.Current.Dates.DayPeriodName).MaxLines(1);
        foreach (TextNode text in (ReadOnlySpan<TextNode>)[hourText, minuteText, periodText])
        {
            text.Style(() => SelectedTime is null ? ComboBoxStyles.PlaceholderStyle : ComboBoxStyles.LabelStyle);
            text.InteractionStateFrom(this);
        }

        RowLayout row = TimeRow(
            UI.Row(hourText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44),
            UI.Row(minuteText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44),
            UI.Row(periodText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44),
            UI.Stack(clockIcon).Padding(start: 4, end: 10));

        _validation = new PickerValidation(this, AddChild, SetErrorBorder);
        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinHeight(TimePickerStyles.MinHeight)
            .Clickable(Click)
            .Role(SemanticRole.ComboBox);
        ContentPadding = default;
        this.OnControlKeyDown(OnKeyDown);

        PopupNode popup = null!;
        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Gap = FlyoutStyles.TargetGap,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = row, // The frame: a validation message is below the flyout's anchor.
            MatchesAnchorWidth = true,
            Adjustments = PopupAdjustments.All,
            Dismissed = () => _open.Value = false,
            Opened = OnPopupOpened,
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        popup = UI.ShowPopup(() => _open.Value, () => BuildPopup(popup), options);
        Popup = popup;
        AttachFragment(popup);
        SemanticBehaviour = this;
    }

    /// <summary>The selected time, or midnight while none is selected; tracked.</summary>
    public TimeOnly Time => _time() ?? default;

    /// <summary>
    /// The selected time, or <see langword="null"/> while none is, when the segments say "hour" and "minute", as WinUI's
    /// <c>TimePicker.SelectedTime</c>; the flyout then starts at the time it is. Tracked.
    /// </summary>
    public TimeOnly? SelectedTime => _time();

    /// <summary>
    /// Whether the picker uses 24-hour format (<c>00..23</c>) instead of 12-hour format with AM/PM; tracked. Unless
    /// set, it follows the user's clock.
    /// </summary>
    public bool Use24HourClock
    {
        get => _clock.Value is var clock && clock >= 0 ? clock == 1 : (IsMounted ? UiLocale.At(this) : UiLocale.Current).Use24HourClock;
        set => _clock.Value = (sbyte)(value ? 1 : 0);
    }

    /// <summary>The step between selectable minute entries, clamped to <c>1..59</c>; read when the flyout opens.</summary>
    public int MinuteIncrement
    {
        get => _minuteIncrement;
        set => _minuteIncrement = Math.Clamp(value, 1, 59);
    }

    /// <summary>The time picker flyout popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the time picker flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    // A click on the validation message below the picker is not a click on the picker.
    private void Click()
    {
        if (_validation.Opens())
            Open();
    }

    /// <summary>Opens the time picker flyout.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the time picker flyout without committing uncommitted edits.</summary>
    public void Close() => _open.Value = false;

    /// <summary>The picker's validation, shown below it; <see cref="Validation.None"/> for none.</summary>
    public Validation ValidationStatus
    {
        get => _validation.Status;
        set => _validation.Status = value;
    }

    /// <inheritdoc/>
    protected override Rect FrameBounds => _validation.FrameOf(Bounds.Width, Bounds.Height);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints) => _validation.Arrange(children, constraints);

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Close();
        _hourColumn = null;
        _minuteColumn = null;
        _periodColumn = null;
        base.OnUnmount();
    }

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Invalid(_validation.IsError);
        UiDateFormats dates = UiLocale.Current.Dates;
        semantics.Value(SelectedTime is { } time ? dates.LocalizeDigits(time.ToString(dates.TimePattern(Use24HourClock), dates.Format)) : null)
            .Expanded(open)
            .HasPopup(PopupKind.Dialog)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open && Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
    }

    /// <inheritdoc/>
    protected override bool PerformSemanticAction(in SemanticActionRequest request)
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

    private string FormatHour(int hour24)
    {
        if (Use24HourClock)
            return PickerHelpers.Number(hour24, "00");
        int hour12 = hour24 % 12;
        return PickerHelpers.Number(hour12 == 0 ? 12 : hour12);
    }

    private static string Period(bool afternoon)
    {
        DateTimeFormatInfo format = UiLocale.Current.Dates.Format;
        return afternoon ? format.PMDesignator : format.AMDesignator;
    }

    // Keep the draft as an hour of the day. Changing clock, period order or language only changes the
    // rows that represent it, including the selected row at noon or midnight.
    private int HourIndex() => Use24HourClock ? _tempHour.Value : (_tempHour.Value + 11) % 12;

    private void SelectHour(int index) =>
        _tempHour.Value = Use24HourClock ? index : (_tempHour.Peek() / 12 * 12) + ((index + 1) % 12);

    private RowLayout TimeRow(Node hour, Node minute, Node period, Node? icon,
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
        Binding<int>.Start(row, () => _clock.Value, (_, _) => Reactive.Untracked(() =>
        {
            Order(UiLocale.Current);
            return true;
        }));
        return row;

        void Order(UiLocale locale)
        {
            bool full = Reactive.Untracked(() => _clock.Value) is var clock && clock >= 0 ? clock == 1 : locale.Use24HourClock;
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

    private Node BuildPopup(PopupNode popup)
    {
        TimeOnly current = Reactive.Untracked(_time) ?? TimeOnly.FromDateTime(DateTime.Now);
        var minutes = new int[(59 / _minuteIncrement) + 1];
        for (int i = 0; i < minutes.Length; i++)
            minutes[i] = i * _minuteIncrement;
        _minutes = minutes;
        _tempHour.Value = current.Hour;
        _tempMinuteIndex.Value = NearestMinuteIndex(current.Minute);

        var hourCol = new PickerColumnNode(() => Use24HourClock ? 24 : 12,
            i => UI.Slot(() => FormatHour(Use24HourClock ? i : i + 1)), HourIndex, SelectHour, null);
        var minuteCol = new PickerColumnNode(() => minutes.Length,
            i => UI.Slot(() => PickerHelpers.Number(minutes[i], "00")),
            () => _tempMinuteIndex.Value, i => _tempMinuteIndex.Value = i, null);
        var periodCol = new PickerColumnNode(static () => 2, i => UI.Slot(() => Period(i == 1)),
            () => _tempHour.Value / 12, i => _tempHour.Value = (_tempHour.Peek() % 12) + (i * 12), null);
        PickerHelpers.CloseWith(Close, hourCol, minuteCol, periodCol);
        _hourColumn = hourCol;
        _minuteColumn = minuteCol;
        _periodColumn = periodCol;

        RowLayout columnsRow = TimeRow(hourCol.Grow(1), minuteCol.Grow(1), periodCol.Grow(1),
            null, hourCol, periodCol);
        ColumnLayout root = UI.Column(
                columnsRow,
                FluentUI.Separator().AccessibilityHidden(),
                PickerHelpers.ActionBar(CommitAndClose, Close))
            .AlignItems(Align.Stretch);

        return UI.Stack(root)
            .Style(FlyoutStyles.Presenter)
            .EnterFrom(popup);
    }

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

    private void CommitAndClose()
    {
        int hour24 = _tempHour.Peek();
        int minute = _minutes[Math.Clamp(_tempMinuteIndex.Peek(), 0, _minutes.Length - 1)];
        _setTime(new TimeOnly(hour24, minute));
        Close();
    }

    private void OnPopupOpened(WindowHost popup)
    {
        _hourColumn?.ScrollToSelected();
        _minuteColumn?.ScrollToSelected();
        _periodColumn?.ScrollToSelected();
        if (_hourColumn is null || !_hourColumn.FocusSelected())
            popup.MoveFocus();
    }

    private void OnKeyDown(KeyEventArgs e)
    {
        if (e.Target != this)
            return;
        if (PickerHelpers.IsOpenToggleChord(e))
        {
            if (_open.Peek())
                Close();
            else
                Open();
            e.Handled = true;
        }
    }
}

/// <summary>Shared helpers for <see cref="DatePickerNode"/> and <see cref="TimePickerNode"/>.</summary>
internal static class PickerHelpers
{
    // Change the order of existing nodes so an open picker keeps its focus, scroll positions and draft.
    // The dividers stand between the parts that are shown.
    public static RowLayout DateRow(Node month, Node day, Node year, Func<int> shown, bool flyout = false)
    {
        var row = new RowLayout();
        if (flyout)
            row.AlignItems(Align.Stretch).Height(DatePickerStyles.FlyoutColumnHeight);
        else
            row.AlignItems(Align.Center).MinHeight(DatePickerStyles.MinHeight);
        Node first = flyout ? FlyoutVerticalDivider() : ButtonDivider();
        Node second = flyout ? FlyoutVerticalDivider() : ButtonDivider();
        Binding<UiLocale>.Start(row, static () => UiLocale.Current, (_, locale) => Order(locale));
        Binding<int>.Start(row, shown, (_, _) => Reactive.Untracked(() =>
        {
            Order(UiLocale.Current);
            return true;
        }));
        return row;

        void Order(UiLocale locale)
        {
            string pattern = locale.Dates.Format.ShortDatePattern;
            int m = pattern.IndexOf('M');
            int d = pattern.IndexOf('d');
            int y = pattern.IndexOf('y');
            Node a = m < d ? month : day;
            Node b = m < d ? day : month;
            (Node x, Node y2, Node z) = y < Math.Min(m, d) ? (year, a, b)
                : y > Math.Max(m, d) ? (a, b, year)
                : (a, year, b);
            int parts = Reactive.Untracked(shown);
            bool Shows(Node node) => (parts & (node == month ? 1 : node == day ? 2 : 4)) != 0;
            x.IsVisible = Shows(x);
            y2.IsVisible = Shows(y2);
            z.IsVisible = Shows(z);
            first.IsVisible = x.IsVisible && (y2.IsVisible || z.IsVisible);
            second.IsVisible = y2.IsVisible && z.IsVisible;
            row.ReplaceChildren([x, first, y2, second, z]);
        }
    }

    public static void CloseWith(Action close, params PickerColumnNode[] columns)
    {
        foreach (PickerColumnNode column in columns)
            column.Close = close;
    }

    // Focuses the first column shown in a row of them.
    public static bool FocusFirst(Node? row)
    {
        if (row is null)
            return false;
        foreach (Node child in row.Children)
        {
            if (child is PickerColumnNode { IsVisible: true } column)
                return column.FocusSelected();
        }

        return false;
    }

    // A custom format of one letter would be read as a standard one.
    public static string Format(DateOnly date, string format)
    {
        UiDateFormats dates = UiLocale.Current.Dates;
        return dates.LocalizeDigits(date.ToString(format.Length == 1 ? "%" + format : format, dates.Format));
    }

    public static string Number(int value, string? format = null) =>
        UiLocale.Current.Dates.LocalizeDigits(value.ToString(format, CultureInfo.InvariantCulture));

    public static bool IsOpenToggleChord(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        return (key == NamedKey.F4 && mods == KeyModifiers.None)
            || (key is NamedKey.ArrowDown or NamedKey.ArrowUp && mods == KeyModifiers.Alt);
    }

    public static StackLayout ButtonDivider() =>
        UI.Stack()
            .Width(1)
            .MinHeight(30)
            .AlignSelf(Align.Stretch)
            .Style(DatePickerStyles.SegmentDivider)
            .AccessibilityHidden();

    public static StackLayout FlyoutVerticalDivider() =>
        UI.Stack()
            .Width(1)
            .AlignSelf(Align.Stretch)
            .Style(DatePickerStyles.FlyoutDivider)
            .AccessibilityHidden();

    public static RowLayout ActionBar(Action accept, Action dismiss)
    {
        StackLayout acceptButton = UI.Stack(UI.Icon(Glyphs.Checkmark).Width(DatePickerStyles.ActionGlyphSize).Height(DatePickerStyles.ActionGlyphSize))
            .AlignItems(Align.Center)
            .Height(DatePickerStyles.ActionBarHeight - 8)
            .Grow()
            .Style(DatePickerStyles.ActionButton)
            .Clickable(accept)
            .Semantics(static s => s.Name(ControlStrings.Current.Accept));

        StackLayout dismissButton = UI.Stack(UI.Icon(Glyphs.Close).Width(DatePickerStyles.ActionGlyphSize).Height(DatePickerStyles.ActionGlyphSize))
            .AlignItems(Align.Center)
            .Height(DatePickerStyles.ActionBarHeight - 8)
            .Grow()
            .Style(DatePickerStyles.ActionButton)
            .Clickable(dismiss)
            .Semantics(static s => s.Name(ControlStrings.Current.Close));

        StackLayout divider = UI.Stack()
            .Width(1)
            .Height(DatePickerStyles.ActionBarHeight - 12)
            .AlignSelf(Align.Center)
            .Style(DatePickerStyles.FlyoutDivider)
            .AccessibilityHidden();

        return UI.Row(acceptButton, divider, dismissButton)
            .AlignItems(Align.Center)
            .Gap(4)
            .Padding(4)
            .Height(DatePickerStyles.ActionBarHeight);
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A calendar view with Month, Year and Decade views, bound two ways to <paramref name="selectedDate"/> and
    /// <paramref name="select"/>: WinUI's <c>CalendarView</c>.
    /// </summary>
    /// <param name="selectedDate">Reads the selected date, or <see langword="null"/> for none; tracked.</param>
    /// <param name="select">Writes the date the user selected.</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <exception cref="ArgumentNullException"><paramref name="selectedDate"/> or <paramref name="select"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarViewNode CalendarView(Func<DateOnly?> selectedDate, Action<DateOnly?> select, DateOnly? minDate = null, DateOnly? maxDate = null) =>
        new(selectedDate, select, minDate, maxDate);

    /// <summary>
    /// A calendar view of several selected dates, as WinUI's <c>CalendarView</c> with a <c>Multiple</c> selection mode:
    /// the application holds them, and a day chosen calls <paramref name="toggle"/>. For a range, the test answers for
    /// every date in it: <c>CalendarView(d =&gt; d &gt;= From.Value &amp;&amp; d &lt;= To.Value, Extend)</c>.
    /// </summary>
    /// <param name="isSelected">Whether a date is selected; what it reads is tracked.</param>
    /// <param name="toggle">Takes the date the user chose, to select it or not.</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <exception cref="ArgumentNullException"><paramref name="isSelected"/> or <paramref name="toggle"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarViewNode CalendarView(Func<DateOnly, bool> isSelected, Action<DateOnly> toggle, DateOnly? minDate = null, DateOnly? maxDate = null)
    {
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(toggle);
        return new CalendarViewNode(static () => null, static _ => { }, minDate, maxDate, isSelected: isSelected, toggle: toggle);
    }

    /// <summary>An uncontrolled calendar view that keeps its own selected date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial selected date, clamped to [<paramref name="minDate"/>, <paramref name="maxDate"/>] when non-null.</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarViewNode CalendarView(DateOnly? initialDate = null, DateOnly? minDate = null, DateOnly? maxDate = null)
    {
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));
        DateOnly? clamped = ClampNullableDate(initialDate, minDate, maxDate);
        var selected = new Signal<DateOnly?>(clamped);
        return CalendarView(() => selected.Value, d => selected.Value = d, minDate, maxDate);
    }

    /// <summary>
    /// A date picker button that displays the selected date or placeholder and opens a <see cref="CalendarViewNode"/>
    /// inside a light-dismissed popup: WinUI's <c>CalendarDatePicker</c>.
    /// </summary>
    /// <param name="date">Reads the selected date, or <see langword="null"/> for none; tracked.</param>
    /// <param name="setDate">Writes the newly selected date.</param>
    /// <param name="placeholder">What the button shows while no date is selected: a text or other content (<see cref="ControlStrings.PickADate"/> by default).</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <param name="dateFormat">A custom date pattern. The default is the region's short date.</param>
    /// <exception cref="ArgumentNullException"><paramref name="date"/> or <paramref name="setDate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarDatePickerNode CalendarDatePicker(
        Func<DateOnly?> date,
        Action<DateOnly?> setDate,
        ContentSlot? placeholder = null,
        DateOnly? minDate = null,
        DateOnly? maxDate = null,
        string? dateFormat = null) =>
        new(date, setDate, placeholder, minDate, maxDate, dateFormat);

    /// <summary>An uncontrolled calendar date picker that keeps its own selected date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial selected date, clamped to [<paramref name="minDate"/>, <paramref name="maxDate"/>] when non-null.</param>
    /// <param name="placeholder">What the button shows while no date is selected: a text or other content (<see cref="ControlStrings.PickADate"/> by default).</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <param name="dateFormat">A custom date pattern. The default is the region's short date.</param>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarDatePickerNode CalendarDatePicker(
        DateOnly? initialDate = null,
        ContentSlot? placeholder = null,
        DateOnly? minDate = null,
        DateOnly? maxDate = null,
        string? dateFormat = null)
    {
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));
        DateOnly? clamped = ClampNullableDate(initialDate, minDate, maxDate);
        var selected = new Signal<DateOnly?>(clamped);
        return CalendarDatePicker(() => selected.Value, d => selected.Value = d, placeholder, minDate, maxDate, dateFormat);
    }

    /// <summary>
    /// A segmented Month | Day | Year date picker button opening a scrollable three-column flyout: WinUI's
    /// <c>DatePicker</c>.
    /// </summary>
    /// <param name="date">Reads the selected date; tracked.</param>
    /// <param name="setDate">Writes the accepted date.</param>
    /// <param name="minYear">The earliest selectable year (default 1900).</param>
    /// <param name="maxYear">The latest selectable year (default 2100).</param>
    /// <exception cref="ArgumentNullException"><paramref name="date"/> or <paramref name="setDate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minYear"/> or <paramref name="maxYear"/> is out of <c>1..9999</c>, or <paramref name="maxYear"/> is less than <paramref name="minYear"/>.</exception>
    [OverloadResolutionPriority(1)] // A lambda that returns a value fits the nullable overload too.
    public static DatePickerNode DatePicker(Func<DateOnly> date, Action<DateOnly> setDate, int minYear = 1900, int maxYear = 2100)
    {
        ArgumentNullException.ThrowIfNull(date);
        return new DatePickerNode(() => date(), setDate, minYear, maxYear);
    }

    /// <summary>
    /// A date picker whose date may be unset: the segments then say "month", "day" and "year", and the flyout starts at
    /// today. Accepting writes a date.
    /// </summary>
    /// <param name="date">Reads the selected date, or <see langword="null"/> for none; tracked.</param>
    /// <param name="setDate">Writes the accepted date.</param>
    /// <param name="minYear">The earliest selectable year (default 1900).</param>
    /// <param name="maxYear">The latest selectable year (default 2100).</param>
    public static DatePickerNode DatePicker(Func<DateOnly?> date, Action<DateOnly?> setDate, int minYear = 1900, int maxYear = 2100)
    {
        ArgumentNullException.ThrowIfNull(setDate);
        return new DatePickerNode(date, value => setDate(value), minYear, maxYear);
    }

    /// <summary>An uncontrolled segmented date picker keeping its own date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial date, clamped to [<paramref name="minYear"/>, <paramref name="maxYear"/>].</param>
    /// <param name="minYear">The earliest selectable year (default 1900).</param>
    /// <param name="maxYear">The latest selectable year (default 2100).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minYear"/> or <paramref name="maxYear"/> is out of <c>1..9999</c>, or <paramref name="maxYear"/> is less than <paramref name="minYear"/>.</exception>
    public static DatePickerNode DatePicker(DateOnly initialDate, int minYear = 1900, int maxYear = 2100)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minYear, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxYear, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxYear, minYear);
        DateOnly min = new(minYear, 1, 1);
        DateOnly max = new(maxYear, 12, 31);
        DateOnly clamped = initialDate < min ? min : initialDate > max ? max : initialDate;
        var selected = new Signal<DateOnly>(clamped);
        return DatePicker(() => selected.Value, d => selected.Value = d, minYear, maxYear);
    }

    /// <summary>
    /// A segmented Hour | Minute (| AM/PM) time picker button opening a scrollable column flyout: WinUI's
    /// <c>TimePicker</c>.
    /// </summary>
    /// <param name="time">Reads the selected time; tracked.</param>
    /// <param name="setTime">Writes the accepted time.</param>
    /// <param name="use24HourClock">True for 24 hours, false for 12. Omit to follow the user's clock.</param>
    /// <param name="minuteIncrement">The step between selectable minute options, clamped to <c>1..59</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> or <paramref name="setTime"/> is <see langword="null"/>.</exception>
    [OverloadResolutionPriority(1)] // A lambda that returns a value fits the nullable overload too.
    public static TimePickerNode TimePicker(Func<TimeOnly> time, Action<TimeOnly> setTime, bool? use24HourClock = null, int minuteIncrement = 1)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new TimePickerNode(() => time(), setTime, use24HourClock, minuteIncrement);
    }

    /// <summary>
    /// A time picker whose time may be unset: the segments then say "hour" and "minute", and the flyout starts at the
    /// time it is. Accepting writes a time.
    /// </summary>
    /// <param name="time">Reads the selected time, or <see langword="null"/> for none; tracked.</param>
    /// <param name="setTime">Writes the accepted time.</param>
    /// <param name="use24HourClock">True for 24 hours, false for 12. Omit to follow the user's clock.</param>
    /// <param name="minuteIncrement">The step between selectable minute options, clamped to <c>1..59</c>.</param>
    public static TimePickerNode TimePicker(Func<TimeOnly?> time, Action<TimeOnly?> setTime, bool? use24HourClock = null, int minuteIncrement = 1)
    {
        ArgumentNullException.ThrowIfNull(setTime);
        return new TimePickerNode(time, value => setTime(value), use24HourClock, minuteIncrement);
    }

    /// <summary>An uncontrolled segmented time picker keeping its own time, starting at <paramref name="initialTime"/>.</summary>
    /// <param name="initialTime">The initial time.</param>
    /// <param name="use24HourClock">True for 24 hours, false for 12. Omit to follow the user's clock.</param>
    /// <param name="minuteIncrement">The step between selectable minute options, clamped to <c>1..59</c>.</param>
    public static TimePickerNode TimePicker(TimeOnly initialTime, bool? use24HourClock = null, int minuteIncrement = 1)
    {
        var selected = new Signal<TimeOnly>(initialTime);
        return TimePicker(() => selected.Value, t => selected.Value = t, use24HourClock, minuteIncrement);
    }

    /// <summary>A controlled time picker with an explicit choice of clock.</summary>
    [OverloadResolutionPriority(1)]
    public static TimePickerNode TimePicker(Func<TimeOnly> time, Action<TimeOnly> setTime, bool use24HourClock, int minuteIncrement = 1) =>
        TimePicker(time, setTime, (bool?)use24HourClock, minuteIncrement);

    /// <summary>An uncontrolled time picker with an explicit choice of clock.</summary>
    public static TimePickerNode TimePicker(TimeOnly initialTime, bool use24HourClock, int minuteIncrement = 1) =>
        TimePicker(initialTime, (bool?)use24HourClock, minuteIncrement);

    private static DateOnly? ClampNullableDate(DateOnly? date, DateOnly? minDate, DateOnly? maxDate)
    {
        if (date is not { } d)
            return null;
        if (minDate is { } min && d < min)
            d = min;
        if (maxDate is { } max && d > max)
            d = max;
        return d;
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows a validation message below the picker, after an icon of its state, and with an error turns the picker's
    /// border red, as a text box's <c>.Validation(...)</c> does; <see cref="Validation.None"/> removes it. The message
    /// describes the picker to assistive technologies, and an error marks it invalid.
    /// </summary>
    /// <example><c>CalendarDatePicker(() =&gt; Due, d =&gt; Due = d).Validation(() =&gt; Due is null ? Validation.Error("Choose a date") : Validation.None)</c></example>
    [Modifier]
    public static CalendarDatePickerNode Validation(this CalendarDatePickerNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }

    /// <summary>
    /// Shows a validation message below the picker, after an icon of its state, and with an error turns the picker's
    /// border red, as a text box's <c>.Validation(...)</c> does; <see cref="Validation.None"/> removes it. The message
    /// describes the picker to assistive technologies, and an error marks it invalid.
    /// </summary>
    /// <example><c>DatePicker(() =&gt; Born, d =&gt; Born = d).Validation(() =&gt; Due is null ? Validation.Error("Choose a date") : Validation.None)</c></example>
    [Modifier]
    public static DatePickerNode Validation(this DatePickerNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }

    /// <summary>
    /// Shows a validation message below the picker, after an icon of its state, and with an error turns the picker's
    /// border red, as a text box's <c>.Validation(...)</c> does; <see cref="Validation.None"/> removes it. The message
    /// describes the picker to assistive technologies, and an error marks it invalid.
    /// </summary>
    /// <example><c>TimePicker(() =&gt; Start, t =&gt; Start = t).Validation(() =&gt; Due is null ? Validation.Error("Choose a date") : Validation.None)</c></example>
    [Modifier]
    public static TimePickerNode Validation(this TimePickerNode node, Validation validation)
    {
        node.ValidationStatus = validation;
        return node;
    }
}
