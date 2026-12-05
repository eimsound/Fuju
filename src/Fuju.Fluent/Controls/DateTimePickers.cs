using Fuju.Controls;
using System.Globalization;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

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
/// highlights: WinUI's <c>CalendarView</c>. Made by <see cref="FluentUI.CalendarView(Func{Nullable{DateOnly}}, Action{Nullable{DateOnly}}, Nullable{DateOnly}, Nullable{DateOnly}, CultureInfo?)"/>
/// or <see cref="FluentUI.CalendarView(Nullable{DateOnly}, Nullable{DateOnly}, Nullable{DateOnly}, CultureInfo?)"/>.
/// </summary>
public sealed partial class CalendarViewNode : Layout
{
    private readonly Func<DateOnly?> _selectedDate;
    private readonly Action<DateOnly?> _select;
    private readonly Signal<DateOnly> _displayDate;
    private readonly Signal<byte> _displayMode = new((byte)CalendarDisplayMode.Month);
    private readonly Signal<bool> _focusInsideMonth = new(false);
    private readonly Signal<bool> _focusInsideYear = new(false);
    private readonly Signal<bool> _focusInsideDecade = new(false);
    private readonly RowLayout _headerButton;
    private readonly TextNode _headerText;
    private readonly StackLayout _prevButton;
    private readonly StackLayout _nextButton;
    private readonly ColumnLayout _monthView;
    private readonly ColumnLayout _yearView;
    private readonly ColumnLayout _decadeView;
    private readonly StackLayout[] _dayCells = new StackLayout[42];
    private readonly TextNode[] _dayTexts = new TextNode[42];
    private readonly StackLayout[] _monthCells = new StackLayout[12];
    private readonly TextNode[] _monthTexts = new TextNode[12];
    private readonly StackLayout[] _yearCells = new StackLayout[12];
    private readonly TextNode[] _yearTexts = new TextNode[12];
    private readonly DateTimeFormatInfo _format;
    private readonly int _firstDayOfWeek;
    private DateOnly? _lastBoundSelection;
    private bool _hasLastBoundSelection;

    internal CalendarViewNode(Func<DateOnly?> selectedDate, Action<DateOnly?> select, DateOnly? minDate, DateOnly? maxDate, CultureInfo? culture, bool inFlyout = false)
    {
        ArgumentNullException.ThrowIfNull(selectedDate);
        ArgumentNullException.ThrowIfNull(select);
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));

        _selectedDate = selectedDate;
        _select = select;
        MinDate = minDate;
        MaxDate = maxDate;
        Culture = culture ?? CultureInfo.CurrentCulture;
        _format = PickerCulture.Format(Culture);
        _firstDayOfWeek = (int)_format.FirstDayOfWeek;

        DateOnly initial = ClampMonthDate(Reactive.Untracked(selectedDate) ?? DateOnly.FromDateTime(DateTime.Today));
        _displayDate = new Signal<DateOnly>(new DateOnly(initial.Year, initial.Month, 1));

        _headerText = UI.Text(string.Empty).FontSize(14).FontWeight(600).MaxLines(1);
        _headerButton = UI.Row(_headerText)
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
        SyncDisplay();
        Binding<DateOnly?>.Start(this, selectedDate, static (n, v) => ((CalendarViewNode)n).OnBoundSelectionChanged(v));
    }

    /// <summary>The currently selected date, or <see langword="null"/> when none is selected; tracked.</summary>
    public DateOnly? SelectedDate => _selectedDate();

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

    /// <summary>The earliest selectable date, or <see langword="null"/> for no lower bound.</summary>
    public DateOnly? MinDate { get; }

    /// <summary>The latest selectable date, or <see langword="null"/> for no upper bound.</summary>
    public DateOnly? MaxDate { get; }

    /// <summary>
    /// The culture the calendar shows dates in: its first day of the week, day and month names and the patterns of
    /// the header (year and month) and of each day's accessible name (long date), in the Gregorian calendar. The
    /// invariant culture shows English names, a week from Sunday, "March 2025" and "March 15, 2025".
    /// </summary>
    public CultureInfo Culture { get; }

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
        GridLayout header = CalendarRow(grid, 7, CalendarViewStyles.DayOfWeekHeight, 0);
        for (int c = 0; c < 7; c++)
        {
            int column = c;
            DayOfWeek day = (DayOfWeek)((_firstDayOfWeek + c) % 7);
            header.Add(UI.Text(_format.GetShortestDayName(day))
                .FontSize(12)
                .FontWeight(600)
                .Color(CalendarViewStyles.DayOfWeekForeground)
                .AlignSelf(Align.Center)
                .Role(SemanticRole.ColumnHeader)
                .AccessibleName(_format.GetDayName(day))
                .Semantics(s => s.Cell(0, column)));
        }

        GridLayout week = header;

        for (int i = 0; i < 42; i++)
        {
            int index = i;
            if (index % 7 == 0)
                week = CalendarRow(grid, 7, CalendarViewStyles.DayCellSize, (index / 7) + 1);
            TextNode text = UI.Text(string.Empty).FontSize(14).MaxLines(1);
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
                    if (SelectedDate is { } sel && sel == d)
                        return CalendarViewStyles.SelectedCell;
                    if (d == DateOnly.FromDateTime(DateTime.Today))
                        return CalendarViewStyles.TodayCell;
                    return d.Year == display.Year && d.Month == display.Month
                        ? CalendarViewStyles.DayCell
                        : CalendarViewStyles.OutOfMonthCell;
                })
                .Selectable(
                    () => TryGetDayCellDate(index, DisplayDate, out DateOnly d) && SelectedDate is { } sel && sel == d,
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
                        s.Name(FormatAccessibleDate(d));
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
            TextNode text = UI.Text(_format.GetAbbreviatedMonthName(month)).FontSize(14).MaxLines(1);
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
                .Semantics(s => s.Name(FormatMonth(new DateOnly(DisplayDate.Year, month, 1))).Cell(index / 4, index % 4));
            cell.Clickable(() => SelectMonth(month));
            _monthTexts[i] = text;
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
            TextNode text = UI.Text(string.Empty).FontSize(14).MaxLines(1);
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
                .Semantics(s => s.Cell(index / 4, index % 4));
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

        _headerText.Content = mode switch
        {
            (byte)CalendarDisplayMode.Month => FormatMonth(display),
            (byte)CalendarDisplayMode.Year => display.Year.ToString(CultureInfo.InvariantCulture),
            _ => FormatDecadeHeader(display.Year),
        };

        _prevButton.IsEnabled = CanGoPrevious(display, mode);
        _nextButton.IsEnabled = CanGoNext(display, mode);

        for (int i = 0; i < 42; i++)
        {
            if (TryGetDayCellDate(i, display, out DateOnly d))
            {
                _dayTexts[i].Content = d.Day.ToString(CultureInfo.InvariantCulture);
                _dayCells[i].IsEnabled = IsDateInRange(d);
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
                _yearTexts[i].Content = year.ToString(CultureInfo.InvariantCulture);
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
        if (!IsDateInRange(date))
            return;
        DateOnly current = _displayDate.Peek();
        if (date.Year != current.Year || date.Month != current.Month)
            SetDisplayDate(new DateOnly(date.Year, date.Month, 1));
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
        return new DateOnly(year, Math.Clamp(preferredMonth, minMonth, maxMonth), 1);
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
        if (SelectedDate is { } sel)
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

    // The grid's first column is the culture's first day of the week.
    private bool TryGetDayCellDate(int index, DateOnly display, out DateOnly date)
    {
        var first = new DateOnly(display.Year, display.Month, 1);
        int offset = ((int)first.DayOfWeek - _firstDayOfWeek + 7) % 7;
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
        int offset = ((int)first.DayOfWeek - _firstDayOfWeek + 7) % 7;
        int index = target.DayNumber - (first.DayNumber - offset);
        return (uint)index < 42u ? index : -1;
    }

    private static string FormatDecadeHeader(int year)
    {
        int start = (year / 10) * 10;
        int first = Math.Max(1, start);
        int last = Math.Min(9999, start + 9);
        return $"{first.ToString(CultureInfo.InvariantCulture)} - {last.ToString(CultureInfo.InvariantCulture)}";
    }

    private string FormatMonth(DateOnly month) => month.ToString(_format.YearMonthPattern, _format);

    private string FormatAccessibleDate(DateOnly d) => d.ToString(_format.LongDatePattern, _format);
}

/// <summary>
/// A button that shows a formatted date (or placeholder) and opens a <see cref="CalendarViewNode"/> inside a
/// light-dismissed popup: WinUI's <c>CalendarDatePicker</c>. Made by
/// <see cref="FluentUI.CalendarDatePicker(Func{Nullable{DateOnly}}, Action{Nullable{DateOnly}}, string?, Nullable{DateOnly}, Nullable{DateOnly}, string?, CultureInfo?)"/> or
/// <see cref="FluentUI.CalendarDatePicker(Nullable{DateOnly}, string?, Nullable{DateOnly}, Nullable{DateOnly}, string?, CultureInfo?)"/>.
/// </summary>
public sealed partial class CalendarDatePickerNode : Layout
{
    private readonly Func<DateOnly?> _date;
    private readonly Action<DateOnly?> _setDate;
    private readonly Signal<bool> _open = new(false);
    private readonly TextNode _label;
    private readonly string? _placeholder;
    private readonly DateTimeFormatInfo _dateTextFormat;
    private CalendarViewNode? _calendar;

    internal CalendarDatePickerNode(
        Func<DateOnly?> date,
        Action<DateOnly?> setDate,
        string? placeholder,
        DateOnly? minDate,
        DateOnly? maxDate,
        string? dateFormat,
        CultureInfo? culture)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(setDate);
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));

        _date = date;
        _setDate = setDate;
        _placeholder = placeholder;
        MinDate = minDate;
        MaxDate = maxDate;
        Culture = culture ?? CultureInfo.CurrentCulture;
        // An application's format means in the invariant culture what .NET makes of it there.
        _dateTextFormat = PickerCulture.IsInvariant(Culture) ? Culture.DateTimeFormat : PickerCulture.Format(Culture);
        DateFormat = !string.IsNullOrEmpty(dateFormat) ? dateFormat
            : PickerCulture.IsInvariant(Culture) ? "yyyy-MM-dd"
            : _dateTextFormat.ShortDatePattern;

        _label = UI.Text(() => DateText ?? PlaceholderText).MaxLines(1);
        _label.Style(() => Date is not null ? ComboBoxStyles.LabelStyle : ComboBoxStyles.PlaceholderStyle);
        _label.InteractionStateFrom(this);

        Node icon = UI.Icon(Glyphs.Calendar)
            .Width(CalendarDatePickerStyles.IconSize)
            .Height(CalendarDatePickerStyles.IconSize)
            .Style(CalendarDatePickerStyles.IconStyle);
        icon.InteractionStateFrom(this);

        RowLayout row = UI.Row(
                UI.Stack(_label).Grow().Padding(start: 12, top: 5, bottom: 7),
                UI.Stack(icon).Padding(start: 12, end: 10))
            .AlignItems(Align.Baseline) // The icon centred on the date's letters.
            .MinHeight(CalendarDatePickerStyles.MinHeight);

        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinWidth(CalendarDatePickerStyles.MinWidth)
            .Clickable(Open)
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
            Anchor = this,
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

    /// <summary>The earliest selectable date, or <see langword="null"/> for none.</summary>
    public DateOnly? MinDate { get; }

    /// <summary>The latest selectable date, or <see langword="null"/> for none.</summary>
    public DateOnly? MaxDate { get; }

    /// <summary>The format string the selected date is shown with, in <see cref="Culture"/>.</summary>
    public string DateFormat { get; }

    /// <summary>The culture the picker and its calendar show dates in.</summary>
    public CultureInfo Culture { get; }

    /// <summary>The placeholder shown when no date is selected: the application's, or <see cref="ControlStrings.PickADate"/>; tracked.</summary>
    public string PlaceholderText => _placeholder ?? ControlStrings.Current.PickADate;

    /// <summary>The calendar drop-down popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the calendar popup is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    internal string? DateText => Date is { } d ? d.ToString(DateFormat, _dateTextFormat) : null;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    /// <summary>Opens the calendar popup.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the calendar popup.</summary>
    public void Close() => _open.Value = false;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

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
            MinDate,
            MaxDate,
            Culture,
            inFlyout: true);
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
/// actions: WinUI's <c>DatePicker</c>. Made by <see cref="FluentUI.DatePicker(Func{DateOnly}, Action{DateOnly}, int, int, CultureInfo?)"/>
/// or <see cref="FluentUI.DatePicker(DateOnly, int, int, CultureInfo?)"/>.
/// </summary>
public sealed partial class DatePickerNode : Layout
{
    private readonly Func<DateOnly> _date;
    private readonly Action<DateOnly> _setDate;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<int> _tempYear = new(2000);
    private readonly Signal<int> _tempMonth = new(1);
    private readonly Signal<int> _tempDay = new(1);
    private readonly DateTimeFormatInfo _format;
    private readonly byte[] _order;
    private PickerColumn? _monthColumn;
    private PickerColumn? _dayColumn;
    private PickerColumn? _yearColumn;

    internal DatePickerNode(Func<DateOnly> date, Action<DateOnly> setDate, int minYear, int maxYear, CultureInfo? culture)
    {
        ArgumentNullException.ThrowIfNull(date);
        ArgumentNullException.ThrowIfNull(setDate);
        ArgumentOutOfRangeException.ThrowIfLessThan(minYear, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxYear, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxYear, minYear);

        _date = date;
        _setDate = setDate;
        MinYear = minYear;
        MaxYear = maxYear;
        Culture = culture ?? CultureInfo.CurrentCulture;
        _format = PickerCulture.Format(Culture);
        _order = PickerCulture.DateOrder(_format.ShortDatePattern);

        var row = new RowLayout();
        for (int i = 0; i < 3; i++)
        {
            if (i > 0)
                row.Add(PickerHelpers.ButtonDivider());
            row.Add(_order[i] switch
            {
                PickerCulture.Month => UI.Row(UI.Text(() => _format.GetMonthName(Date.Month)).MaxLines(1))
                    .AlignItems(Align.Center).Padding(start: 12, end: 8).Grow(2).MinWidth(100),
                PickerCulture.Day => UI.Row(UI.Text(() => Date.Day.ToString(CultureInfo.InvariantCulture)).MaxLines(1))
                    .AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44),
                _ => UI.Row(UI.Text(() => Date.Year.ToString(CultureInfo.InvariantCulture)).MaxLines(1))
                    .AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(56),
            });
        }

        row.AlignItems(Align.Center).MinHeight(DatePickerStyles.MinHeight);

        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinWidth(DatePickerStyles.MinWidth)
            .MinHeight(DatePickerStyles.MinHeight)
            .Clickable(Open)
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
            Anchor = this,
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

    /// <summary>The current date value; tracked.</summary>
    public DateOnly Date => _date();

    /// <summary>The earliest selectable year.</summary>
    public int MinYear { get; }

    /// <summary>The latest selectable year.</summary>
    public int MaxYear { get; }

    /// <summary>The culture the picker shows dates in: its month names and the order of month, day and year.</summary>
    public CultureInfo Culture { get; }

    /// <summary>The date picker flyout popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the date picker flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    /// <summary>Opens the date picker flyout.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the date picker flyout without committing uncommitted edits.</summary>
    public void Close() => _open.Value = false;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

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
        semantics.Value(Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Expanded(open).HasPopup(PopupKind.Dialog)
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
        DateOnly current = Reactive.Untracked(_date);
        int initYear = Math.Clamp(current.Year, MinYear, MaxYear);
        int initMonth = current.Month;
        int initMaxDay = DateTime.DaysInMonth(initYear, initMonth);
        int initDay = Math.Clamp(current.Day, 1, initMaxDay);
        _tempYear.Value = initYear;
        _tempMonth.Value = initMonth;
        _tempDay.Value = initDay;

        var monthCol = new PickerColumn(() => _tempMonth.Value - 1, idx => SelectMonth(idx + 1));
        for (int m = 0; m < 12; m++)
            monthCol.AddItem(_format.GetMonthName(m + 1));

        var dayCol = new PickerColumn(() => _tempDay.Value - 1, idx => _tempDay.Value = idx + 1);
        for (int d = 1; d <= 31; d++)
            dayCol.AddItem(d.ToString(CultureInfo.InvariantCulture));
        dayCol.SetVisibleCount(initMaxDay);

        var yearCol = new PickerColumn(() => _tempYear.Value - MinYear, idx => SelectYear(MinYear + idx));
        for (int y = MinYear; y <= MaxYear; y++)
            yearCol.AddItem(y.ToString(CultureInfo.InvariantCulture));

        var allColumns = new PickerColumn[3];
        var columnsRow = new RowLayout();
        for (int i = 0; i < 3; i++)
        {
            PickerColumn column = _order[i] switch
            {
                PickerCulture.Month => monthCol,
                PickerCulture.Day => dayCol,
                _ => yearCol,
            };
            allColumns[i] = column;
            if (i > 0)
                columnsRow.Add(PickerHelpers.FlyoutVerticalDivider());
            columnsRow.Add(column.Scroll.Grow(column == monthCol ? 2 : 1));
        }

        for (int i = 0; i < 3; i++)
            allColumns[i].AttachNavigation(allColumns, i, Close);

        _monthColumn = monthCol;
        _dayColumn = dayCol;
        _yearColumn = yearCol;

        columnsRow.AlignItems(Align.Stretch).Height(DatePickerStyles.FlyoutColumnHeight);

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
        _dayColumn?.SetVisibleCount(maxDay);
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
        PickerColumn? first = _order[0] switch
        {
            PickerCulture.Month => _monthColumn,
            PickerCulture.Day => _dayColumn,
            _ => _yearColumn,
        };
        if (first is null || !first.FocusSelected())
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
/// <see cref="FluentUI.TimePicker(Func{TimeOnly}, Action{TimeOnly}, Nullable{bool}, int, CultureInfo?)"/> or
/// <see cref="FluentUI.TimePicker(TimeOnly, Nullable{bool}, int, CultureInfo?)"/>.
/// </summary>
public sealed partial class TimePickerNode : Layout
{
    private readonly Func<TimeOnly> _time;
    private readonly Action<TimeOnly> _setTime;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<int> _tempHourIndex = new(0);
    private readonly Signal<int> _tempMinuteIndex = new(0);
    private readonly Signal<int> _tempPeriodIndex = new(0);
    private readonly int[] _minutes;
    private readonly DateTimeFormatInfo _format;
    private readonly string _timePattern;
    private readonly bool _periodFirst;
    private PickerColumn? _hourColumn;
    private PickerColumn? _minuteColumn;
    private PickerColumn? _periodColumn;

    internal TimePickerNode(Func<TimeOnly> time, Action<TimeOnly> setTime, bool? use24HourClock, int minuteIncrement, CultureInfo? culture)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(setTime);

        _time = time;
        _setTime = setTime;
        Culture = culture ?? CultureInfo.CurrentCulture;
        _format = PickerCulture.Format(Culture);
        bool culture24Hour = PickerCulture.Is24HourClock(_format.ShortTimePattern);
        Use24HourClock = use24HourClock ?? culture24Hour;
        _timePattern = Use24HourClock == culture24Hour ? _format.ShortTimePattern : Use24HourClock ? "HH:mm" : "h:mm tt";
        _periodFirst = !Use24HourClock && PickerCulture.IsPeriodFirst(_timePattern);
        MinuteIncrement = Math.Clamp(minuteIncrement, 1, 59);

        int count = (59 / MinuteIncrement) + 1;
        _minutes = new int[count];
        for (int i = 0; i < count; i++)
            _minutes[i] = i * MinuteIncrement;

        TextNode hourText = UI.Text(() => FormatHour(Time.Hour)).MaxLines(1);
        TextNode minuteText = UI.Text(() => Time.Minute.ToString("00", CultureInfo.InvariantCulture)).MaxLines(1);
        Node clockIcon = UI.Icon(Glyphs.Clock)
            .Width(TimePickerStyles.IconSize)
            .Height(TimePickerStyles.IconSize)
            .Style(CalendarDatePickerStyles.IconStyle);
        clockIcon.InteractionStateFrom(this);

        var row = new RowLayout();
        RowLayout? period = Use24HourClock ? null
            : UI.Row(UI.Text(() => Time.Hour >= 12 ? _format.PMDesignator : _format.AMDesignator).MaxLines(1))
                .AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44);
        if (period is not null && _periodFirst)
        {
            row.Add(period);
            row.Add(PickerHelpers.ButtonDivider());
        }

        row.Add(UI.Row(hourText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44));
        row.Add(PickerHelpers.ButtonDivider());
        row.Add(UI.Row(minuteText).AlignItems(Align.Center).Justify(Justify.Center).Padding(8, 0).Grow(1).MinWidth(44));
        if (period is not null && !_periodFirst)
        {
            row.Add(PickerHelpers.ButtonDivider());
            row.Add(period);
        }

        row.Add(UI.Stack(clockIcon).Padding(start: 4, end: 10));
        row.AlignItems(Align.Baseline).MinHeight(TimePickerStyles.MinHeight); // The clock centred on the time's letters.

        AddChild(row);
        this.Style(ButtonStyles.Standard)
            .MinWidth(Use24HourClock ? TimePickerStyles.MinWidth24Hour : TimePickerStyles.MinWidth12Hour)
            .MinHeight(TimePickerStyles.MinHeight)
            .Clickable(Open)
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
            Anchor = this,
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

    /// <summary>The current time value; tracked.</summary>
    public TimeOnly Time => _time();

    /// <summary>
    /// Whether the picker uses 24-hour format (<c>00..23</c>) instead of 12-hour format with the culture's AM and PM
    /// designators: as the application chose, or else as the culture's short time pattern has it.
    /// </summary>
    public bool Use24HourClock { get; }

    /// <summary>
    /// The culture the picker shows times in: its clock, its AM and PM designators and its short time pattern. The
    /// invariant culture shows a 12-hour clock with "AM" and "PM".
    /// </summary>
    public CultureInfo Culture { get; }

    /// <summary>The step between selectable minute entries, clamped to <c>1..59</c>.</summary>
    public int MinuteIncrement { get; }

    /// <summary>The time picker flyout popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the time picker flyout is open; tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.ComboBox;

    /// <summary>Opens the time picker flyout.</summary>
    public void Open()
    {
        if (IsEffectivelyEnabled)
            _open.Value = true;
    }

    /// <summary>Closes the time picker flyout without committing uncommitted edits.</summary>
    public void Close() => _open.Value = false;

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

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
        semantics.Value(Time.ToString(_timePattern, _format))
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
            return hour24.ToString("00", CultureInfo.InvariantCulture);
        int hour12 = hour24 % 12;
        return (hour12 == 0 ? 12 : hour12).ToString(CultureInfo.InvariantCulture);
    }

    private Node BuildPopup(PopupNode popup)
    {
        TimeOnly current = Reactive.Untracked(_time);
        if (Use24HourClock)
        {
            _tempHourIndex.Value = current.Hour;
        }
        else
        {
            int h12 = current.Hour % 12;
            if (h12 == 0)
                h12 = 12;
            _tempHourIndex.Value = h12 - 1;
            _tempPeriodIndex.Value = current.Hour >= 12 ? 1 : 0;
        }

        _tempMinuteIndex.Value = NearestMinuteIndex(current.Minute);

        var hourCol = new PickerColumn(() => _tempHourIndex.Value, idx => _tempHourIndex.Value = idx);
        if (Use24HourClock)
        {
            for (int h = 0; h < 24; h++)
                hourCol.AddItem(h.ToString("00", CultureInfo.InvariantCulture));
        }
        else
        {
            for (int h = 1; h <= 12; h++)
                hourCol.AddItem(h.ToString(CultureInfo.InvariantCulture));
        }

        var minuteCol = new PickerColumn(() => _tempMinuteIndex.Value, idx => _tempMinuteIndex.Value = idx);
        for (int i = 0; i < _minutes.Length; i++)
            minuteCol.AddItem(_minutes[i].ToString("00", CultureInfo.InvariantCulture));

        RowLayout columnsRow;
        if (Use24HourClock)
        {
            PickerColumn[] allColumns = [hourCol, minuteCol];
            hourCol.AttachNavigation(allColumns, 0, Close);
            minuteCol.AttachNavigation(allColumns, 1, Close);
            _periodColumn = null;
            columnsRow = UI.Row(
                    hourCol.Scroll.Grow(1),
                    PickerHelpers.FlyoutVerticalDivider(),
                    minuteCol.Scroll.Grow(1))
                .AlignItems(Align.Stretch)
                .Height(DatePickerStyles.FlyoutColumnHeight);
        }
        else
        {
            var periodCol = new PickerColumn(() => _tempPeriodIndex.Value, idx => _tempPeriodIndex.Value = idx);
            periodCol.AddItem(_format.AMDesignator);
            periodCol.AddItem(_format.PMDesignator);
            PickerColumn[] allColumns = _periodFirst ? [periodCol, hourCol, minuteCol] : [hourCol, minuteCol, periodCol];
            for (int i = 0; i < allColumns.Length; i++)
                allColumns[i].AttachNavigation(allColumns, i, Close);
            _periodColumn = periodCol;
            columnsRow = UI.Row(
                    allColumns[0].Scroll.Grow(1),
                    PickerHelpers.FlyoutVerticalDivider(),
                    allColumns[1].Scroll.Grow(1),
                    PickerHelpers.FlyoutVerticalDivider(),
                    allColumns[2].Scroll.Grow(1))
                .AlignItems(Align.Stretch)
                .Height(DatePickerStyles.FlyoutColumnHeight);
        }

        _hourColumn = hourCol;
        _minuteColumn = minuteCol;

        ColumnLayout root = UI.Column(
                columnsRow,
                FluentUI.Separator().AccessibilityHidden(),
                PickerHelpers.ActionBar(CommitAndClose, Close))
            .AlignItems(Align.Stretch)
            .MinWidth(Use24HourClock ? TimePickerStyles.MinWidth24Hour : TimePickerStyles.MinWidth12Hour);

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
        int hour24;
        if (Use24HourClock)
        {
            hour24 = _tempHourIndex.Peek();
        }
        else
        {
            int hour12 = _tempHourIndex.Peek() + 1;
            bool isPm = _tempPeriodIndex.Peek() == 1;
            hour24 = (hour12 % 12) + (isPm ? 12 : 0);
        }

        int minute = _minutes[Math.Clamp(_tempMinuteIndex.Peek(), 0, _minutes.Length - 1)];
        _setTime(new TimeOnly(hour24, minute));
        Close();
    }

    private void OnPopupOpened(WindowHost popup)
    {
        _hourColumn?.ScrollToSelected();
        _minuteColumn?.ScrollToSelected();
        _periodColumn?.ScrollToSelected();
        PickerColumn? first = _periodFirst ? _periodColumn : _hourColumn;
        if (first is null || !first.FocusSelected())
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
/// The date and time formats of the date and time controls: a culture's, in the Gregorian calendar the controls lay
/// out, from <see cref="DateTimeFormatInfo"/> (first day of the week, day and month names, date and time patterns,
/// AM and PM designators).
/// </summary>
internal static class PickerCulture
{
    public const byte Month = 0;
    public const byte Day = 1;
    public const byte Year = 2;

    private static DateTimeFormatInfo? s_invariant;

    /// <summary>Whether a culture is the invariant one, which the default configuration (<c>InvariantGlobalization</c>) leaves every application.</summary>
    public static bool IsInvariant(CultureInfo culture) => ReferenceEquals(culture, CultureInfo.InvariantCulture);

    /// <summary>
    /// The formats a control shows in a culture. The invariant culture's names and Sunday-first week are kept; its
    /// patterns (<c>"yyyy MMMM"</c>, <c>"dddd, dd MMMM yyyy"</c>, a 24-hour clock) are not English use, so it shows
    /// <c>"MMMM yyyy"</c>, <c>"MMMM d, yyyy"</c> and <c>"h:mm tt"</c> instead. A culture whose calendar is not the
    /// Gregorian one shows its names and patterns for its Gregorian calendar.
    /// </summary>
    public static DateTimeFormatInfo Format(CultureInfo culture)
    {
        if (IsInvariant(culture))
            return s_invariant ??= InvariantForms();
        DateTimeFormatInfo format = culture.DateTimeFormat;
        if (format.Calendar is GregorianCalendar)
            return format;
        foreach (Calendar calendar in culture.OptionalCalendars)
        {
            if (calendar is GregorianCalendar)
            {
                var gregorian = (DateTimeFormatInfo)format.Clone();
                gregorian.Calendar = calendar;
                return gregorian;
            }
        }

        return Format(CultureInfo.InvariantCulture);
    }

    /// <summary>Whether a time pattern uses the 24-hour clock (<c>H</c>) rather than the 12-hour one (<c>h</c>).</summary>
    public static bool Is24HourClock(string pattern)
    {
        int h = IndexOf(pattern, 'h');
        int upper = IndexOf(pattern, 'H');
        return h < 0 || (upper >= 0 && upper < h);
    }

    /// <summary>Whether a time pattern puts the AM/PM designator (<c>t</c>) before the hour.</summary>
    public static bool IsPeriodFirst(string pattern)
    {
        int t = IndexOf(pattern, 't');
        int h = IndexOf(pattern, 'h');
        return t >= 0 && h >= 0 && t < h;
    }

    /// <summary>The order of <see cref="Month"/>, <see cref="Day"/> and <see cref="Year"/> in a date pattern; month, day, year when it lacks one.</summary>
    public static byte[] DateOrder(string pattern)
    {
        int month = IndexOf(pattern, 'M');
        int day = IndexOf(pattern, 'd');
        int year = IndexOf(pattern, 'y');
        if (month < 0 || day < 0 || year < 0)
            return [Month, Day, Year];
        byte[] order = [Month, Day, Year];
        int[] at = [month, day, year];
        for (int i = 1; i < 3; i++)
        {
            for (int j = i; j > 0 && at[order[j]] < at[order[j - 1]]; j--)
                (order[j], order[j - 1]) = (order[j - 1], order[j]);
        }

        return order;
    }

    // The first place a pattern letter stands as a specifier, outside quoted literals and escapes.
    private static int IndexOf(string pattern, char letter)
    {
        for (int i = 0; i < pattern.Length; i++)
        {
            char ch = pattern[i];
            if (ch is '\'' or '"')
            {
                int close = pattern.IndexOf(ch, i + 1);
                if (close < 0)
                    return -1;
                i = close;
            }
            else if (ch == '\\')
            {
                i++;
            }
            else if (ch == letter)
            {
                return i;
            }
        }

        return -1;
    }

    private static DateTimeFormatInfo InvariantForms()
    {
        var format = (DateTimeFormatInfo)CultureInfo.InvariantCulture.DateTimeFormat.Clone();
        format.YearMonthPattern = "MMMM yyyy";
        format.LongDatePattern = "MMMM d, yyyy";
        format.ShortTimePattern = "h:mm tt";
        return DateTimeFormatInfo.ReadOnly(format);
    }
}

/// <summary>Shared helpers for <see cref="DatePickerNode"/> and <see cref="TimePickerNode"/>.</summary>
internal static class PickerHelpers
{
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

/// <summary>A single scrollable column of selectable items inside a date or time picker flyout.</summary>
internal sealed class PickerColumn
{
    private readonly Func<int> _selectedIndex;
    private readonly Action<int> _onSelect;
    private readonly List<StackLayout> _wrappers = [];
    private readonly List<StackLayout> _items = [];
    private readonly Signal<bool> _focusInside = new(false);

    public PickerColumn(Func<int> selectedIndex, Action<int> onSelect)
    {
        _selectedIndex = selectedIndex;
        _onSelect = onSelect;
        Column = new ColumnLayout();
        Column.AlignItems(Align.Stretch).Padding(0, 2, 0, 2).Role(SemanticRole.ListBox);
        Scroll = UI.ScrollView(Column);
        Scroll.Focusable(false);
    }

    public ColumnLayout Column { get; }

    public ScrollViewNode Scroll { get; }

    public void AddItem(string text)
    {
        int index = _items.Count;
        StackLayout item = UI.Stack(UI.Text(text).MaxLines(1))
            .AlignItems(Align.Center)
            .Height(DatePickerStyles.FlyoutItemHeight)
            .Style(() => _selectedIndex() == index ? DatePickerStyles.SelectedFlyoutItem : DatePickerStyles.FlyoutItem)
            .Selectable(() => _selectedIndex() == index, () => _onSelect(index), enterSelects: true)
            .Role(SemanticRole.ListBoxOption)
            .TabStop(() => !_focusInside.Value && EntryIndex() == index)
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInside());
        item.Clickable(() => _onSelect(index));

        StackLayout wrapper = UI.Stack(item).Padding(4, 2, 4, 2).AlignItems(Align.Stretch);
        _items.Add(item);
        _wrappers.Add(wrapper);
        Column.Add(wrapper);
    }

    public void SetVisibleCount(int maxCount)
    {
        for (int i = 0; i < _wrappers.Count; i++)
            _wrappers[i].IsVisible = i < maxCount;
    }

    public void ScrollToSelected()
    {
        int index = EntryIndex();
        if ((uint)index < (uint)_items.Count)
            Scroll.ScrollIntoView(_items[index], ScrollAlignment.Center);
    }

    public bool FocusSelected()
    {
        int index = EntryIndex();
        if ((uint)index >= (uint)_items.Count)
            return false;
        StackLayout item = _items[index];
        bool focused = item.Focus();
        Scroll.ScrollIntoView(item, ScrollAlignment.Center);
        return focused;
    }

    public void AttachNavigation(PickerColumn[] columns, int columnIndex, Action close)
    {
        Column.OnControlKeyDown(e =>
        {
            KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
            if (PickerHelpers.IsOpenToggleChord(e))
            {
                close();
                e.Handled = true;
                return;
            }

            if (mods != KeyModifiers.None || _items.Count == 0)
                return;

            int focused = e.Target is StackLayout target ? _items.IndexOf(target) : -1;
            if (focused < 0)
                return;

            bool rtl = Column.ResolvedDirection == LayoutDirection.RightToLeft;
            switch (e.Key.Named)
            {
                case NamedKey.ArrowUp:
                    MoveAndSelect(focused - 1, -1);
                    e.Handled = true;
                    break;
                case NamedKey.ArrowDown:
                    MoveAndSelect(focused + 1, 1);
                    e.Handled = true;
                    break;
                case NamedKey.PageUp:
                    MoveAndSelect(Math.Max(0, focused - 5), -1);
                    e.Handled = true;
                    break;
                case NamedKey.PageDown:
                    MoveAndSelect(Math.Min(_items.Count - 1, focused + 5), 1);
                    e.Handled = true;
                    break;
                case NamedKey.Home:
                    MoveAndSelect(0, 1);
                    e.Handled = true;
                    break;
                case NamedKey.End:
                    MoveAndSelect(_items.Count - 1, -1);
                    e.Handled = true;
                    break;
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    int dir = (e.Key.Named == NamedKey.ArrowRight ? 1 : -1) * (rtl ? -1 : 1);
                    int nextColumn = columnIndex + dir;
                    if ((uint)nextColumn < (uint)columns.Length)
                        columns[nextColumn].FocusSelected();
                    e.Handled = true;
                    break;
            }
        });
    }

    private void MoveAndSelect(int start, int step)
    {
        if (start < 0)
        {
            start = 0;
            step = 1;
        }
        else if (start >= _items.Count)
        {
            start = _items.Count - 1;
            step = -1;
        }

        for (int i = start; (uint)i < (uint)_items.Count; i += step)
        {
            StackLayout item = _items[i];
            if (item.IsEffectivelyVisible && item.IsEffectivelyEnabled && item.Focus())
            {
                _onSelect(i);
                Scroll.ScrollIntoView(item, ScrollAlignment.Nearest);
                return;
            }
        }
    }

    private int EntryIndex()
    {
        int selected = _selectedIndex();
        if ((uint)selected < (uint)_items.Count && _items[selected].IsEffectivelyVisible && _items[selected].IsEffectivelyEnabled)
            return selected;
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].IsEffectivelyVisible && _items[i].IsEffectivelyEnabled)
                return i;
        }

        return -1;
    }

    private bool IsFocusInside() =>
        Column.WindowHost?.FocusedNode is StackLayout focused && _items.Contains(focused);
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
    /// <param name="culture">
    /// The culture dates are shown in (first day of the week, day and month names, date patterns);
    /// <see langword="null"/> (the default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="selectedDate"/> or <paramref name="select"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarViewNode CalendarView(Func<DateOnly?> selectedDate, Action<DateOnly?> select, DateOnly? minDate = null, DateOnly? maxDate = null, CultureInfo? culture = null) =>
        new(selectedDate, select, minDate, maxDate, culture);

    /// <summary>An uncontrolled calendar view that keeps its own selected date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial selected date, clamped to [<paramref name="minDate"/>, <paramref name="maxDate"/>] when non-null.</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <param name="culture">
    /// The culture dates are shown in (first day of the week, day and month names, date patterns);
    /// <see langword="null"/> (the default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarViewNode CalendarView(DateOnly? initialDate = null, DateOnly? minDate = null, DateOnly? maxDate = null, CultureInfo? culture = null)
    {
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));
        DateOnly? clamped = ClampNullableDate(initialDate, minDate, maxDate);
        var selected = new Signal<DateOnly?>(clamped);
        return CalendarView(() => selected.Value, d => selected.Value = d, minDate, maxDate, culture);
    }

    /// <summary>
    /// A date picker button that displays the selected date or placeholder and opens a <see cref="CalendarViewNode"/>
    /// inside a light-dismissed popup: WinUI's <c>CalendarDatePicker</c>.
    /// </summary>
    /// <param name="date">Reads the selected date, or <see langword="null"/> for none; tracked.</param>
    /// <param name="setDate">Writes the newly selected date.</param>
    /// <param name="placeholder">Text shown while no date is selected (<see cref="ControlStrings.PickADate"/> by default).</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <param name="dateFormat">
    /// The .NET date format string the selected date is shown with, in <paramref name="culture"/>;
    /// <see langword="null"/> for the culture's short date pattern, or <c>"yyyy-MM-dd"</c> in the invariant culture.
    /// </param>
    /// <param name="culture">
    /// The culture dates are shown in (first day of the week, day and month names, date patterns);
    /// <see langword="null"/> (the default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="date"/> or <paramref name="setDate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarDatePickerNode CalendarDatePicker(
        Func<DateOnly?> date,
        Action<DateOnly?> setDate,
        string? placeholder = null,
        DateOnly? minDate = null,
        DateOnly? maxDate = null,
        string? dateFormat = null,
        CultureInfo? culture = null) =>
        new(date, setDate, placeholder, minDate, maxDate, dateFormat, culture);

    /// <summary>An uncontrolled calendar date picker that keeps its own selected date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial selected date, clamped to [<paramref name="minDate"/>, <paramref name="maxDate"/>] when non-null.</param>
    /// <param name="placeholder">Text shown while no date is selected (<see cref="ControlStrings.PickADate"/> by default).</param>
    /// <param name="minDate">The earliest selectable date, or <see langword="null"/> for no lower bound.</param>
    /// <param name="maxDate">The latest selectable date, or <see langword="null"/> for no upper bound.</param>
    /// <param name="dateFormat">
    /// The .NET date format string the selected date is shown with, in <paramref name="culture"/>;
    /// <see langword="null"/> for the culture's short date pattern, or <c>"yyyy-MM-dd"</c> in the invariant culture.
    /// </param>
    /// <param name="culture">
    /// The culture dates are shown in (first day of the week, day and month names, date patterns);
    /// <see langword="null"/> (the default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="minDate"/> is later than <paramref name="maxDate"/>.</exception>
    public static CalendarDatePickerNode CalendarDatePicker(
        DateOnly? initialDate = null,
        string? placeholder = null,
        DateOnly? minDate = null,
        DateOnly? maxDate = null,
        string? dateFormat = null,
        CultureInfo? culture = null)
    {
        if (minDate is { } min && maxDate is { } max && min > max)
            throw new ArgumentException("The maximum date must not be before the minimum date.", nameof(maxDate));
        DateOnly? clamped = ClampNullableDate(initialDate, minDate, maxDate);
        var selected = new Signal<DateOnly?>(clamped);
        return CalendarDatePicker(() => selected.Value, d => selected.Value = d, placeholder, minDate, maxDate, dateFormat, culture);
    }

    /// <summary>
    /// A segmented Month | Day | Year date picker button opening a scrollable three-column flyout: WinUI's
    /// <c>DatePicker</c>.
    /// </summary>
    /// <param name="date">Reads the selected date; tracked.</param>
    /// <param name="setDate">Writes the accepted date.</param>
    /// <param name="minYear">The earliest selectable year (default 1900).</param>
    /// <param name="maxYear">The latest selectable year (default 2100).</param>
    /// <param name="culture">
    /// The culture dates are shown in (month names, the order of month, day and year); <see langword="null"/> (the
    /// default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="date"/> or <paramref name="setDate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minYear"/> or <paramref name="maxYear"/> is out of <c>1..9999</c>, or <paramref name="maxYear"/> is less than <paramref name="minYear"/>.</exception>
    public static DatePickerNode DatePicker(Func<DateOnly> date, Action<DateOnly> setDate, int minYear = 1900, int maxYear = 2100, CultureInfo? culture = null) =>
        new(date, setDate, minYear, maxYear, culture);

    /// <summary>An uncontrolled segmented date picker keeping its own date, starting at <paramref name="initialDate"/>.</summary>
    /// <param name="initialDate">The initial date, clamped to [<paramref name="minYear"/>, <paramref name="maxYear"/>].</param>
    /// <param name="minYear">The earliest selectable year (default 1900).</param>
    /// <param name="maxYear">The latest selectable year (default 2100).</param>
    /// <param name="culture">
    /// The culture dates are shown in (month names, the order of month, day and year); <see langword="null"/> (the
    /// default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minYear"/> or <paramref name="maxYear"/> is out of <c>1..9999</c>, or <paramref name="maxYear"/> is less than <paramref name="minYear"/>.</exception>
    public static DatePickerNode DatePicker(DateOnly initialDate, int minYear = 1900, int maxYear = 2100, CultureInfo? culture = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minYear, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxYear, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxYear, minYear);
        DateOnly min = new(minYear, 1, 1);
        DateOnly max = new(maxYear, 12, 31);
        DateOnly clamped = initialDate < min ? min : initialDate > max ? max : initialDate;
        var selected = new Signal<DateOnly>(clamped);
        return DatePicker(() => selected.Value, d => selected.Value = d, minYear, maxYear, culture);
    }

    /// <summary>
    /// A segmented Hour | Minute (| AM/PM) time picker button opening a scrollable column flyout: WinUI's
    /// <c>TimePicker</c>.
    /// </summary>
    /// <param name="time">Reads the selected time; tracked.</param>
    /// <param name="setTime">Writes the accepted time.</param>
    /// <param name="use24HourClock">
    /// Whether to show 24-hour format (<c>00..23</c>) without an AM/PM segment; <see langword="null"/> (the default)
    /// for the clock of the culture's short time pattern.
    /// </param>
    /// <param name="minuteIncrement">The step between selectable minute options, clamped to <c>1..59</c>.</param>
    /// <param name="culture">
    /// The culture times are shown in (clock, AM and PM designators, time pattern); <see langword="null"/> (the
    /// default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="time"/> or <paramref name="setTime"/> is <see langword="null"/>.</exception>
    public static TimePickerNode TimePicker(Func<TimeOnly> time, Action<TimeOnly> setTime, bool? use24HourClock = null, int minuteIncrement = 1, CultureInfo? culture = null) =>
        new(time, setTime, use24HourClock, minuteIncrement, culture);

    /// <summary>An uncontrolled segmented time picker keeping its own time, starting at <paramref name="initialTime"/>.</summary>
    /// <param name="initialTime">The initial time.</param>
    /// <param name="use24HourClock">
    /// Whether to show 24-hour format (<c>00..23</c>) without an AM/PM segment; <see langword="null"/> (the default)
    /// for the clock of the culture's short time pattern.
    /// </param>
    /// <param name="minuteIncrement">The step between selectable minute options, clamped to <c>1..59</c>.</param>
    /// <param name="culture">
    /// The culture times are shown in (clock, AM and PM designators, time pattern); <see langword="null"/> (the
    /// default) for <see cref="CultureInfo.CurrentCulture"/> when the control is made.
    /// </param>
    public static TimePickerNode TimePicker(TimeOnly initialTime, bool? use24HourClock = null, int minuteIncrement = 1, CultureInfo? culture = null)
    {
        var selected = new Signal<TimeOnly>(initialTime);
        return TimePicker(() => selected.Value, t => selected.Value = t, use24HourClock, minuteIncrement, culture);
    }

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
