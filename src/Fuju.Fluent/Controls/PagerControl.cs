using System.Globalization;
using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>How a <see cref="PagerControlNode"/> lets the user pick a page number.</summary>
public enum PagerControlDisplayMode : byte
{
    /// <summary>Uses a combo box up to <see cref="PagerControlStyles.AutoComboBoxThreshold"/> pages and a number box beyond that.</summary>
    Auto,

    /// <summary>Shows numbered page buttons between the previous and next navigation buttons.</summary>
    ButtonPanel,

    /// <summary>Shows a drop-down combo box listing all page numbers.</summary>
    ComboBox,

    /// <summary>Shows a numeric spin box for typing or stepping to a page number.</summary>
    NumberBox,
}

/// <summary>When one of a <see cref="PagerControlNode"/>'s first, previous, next, or last buttons is shown.</summary>
public enum PagerControlButtonVisibility : byte
{
    /// <summary>Always shown, disabled when at the edge.</summary>
    Visible,

    /// <summary>Hidden when at the edge where navigation in that direction is unavailable.</summary>
    HiddenOnEdge,

    /// <summary>Never shown and takes no layout space.</summary>
    Hidden,
}

/// <summary>
/// The Fluent 2 looks, glyphs, and geometry of <see cref="PagerControlNode"/>, from WinUI's
/// <c>PagerControl_themeresources.xaml</c>.
/// </summary>
public static class PagerControlStyles
{
    private static Style? s_navButton, s_pageButton, s_selectedPageButton, s_label;
    private static VectorPath? s_firstGlyph, s_lastGlyph;

    /// <summary>The maximum page count that <see cref="PagerControlDisplayMode.Auto"/> displays as a combo box before switching to a number box.</summary>
    public const int AutoComboBoxThreshold = 10;

    /// <summary>The maximum number of numeric page buttons shown at once in <see cref="PagerControlDisplayMode.ButtonPanel"/>.</summary>
    public const int MaxVisibleButtons = 7;

    /// <summary>The minimum square side length of navigation and numeric page buttons, in logical pixels.</summary>
    public const float ButtonSize = 32;

    /// <summary>The glyph size inside navigation buttons, in logical pixels.</summary>
    public const float GlyphSize = 12;

    /// <summary>The horizontal gap between controls in the pager strip, in logical pixels.</summary>
    public const float ItemSpacing = 4;

    /// <summary>The minimum width of the page combo box, in logical pixels.</summary>
    public const float ComboBoxMinWidth = 68;

    /// <summary>The minimum width of the page number box, in logical pixels.</summary>
    public const float NumberBoxMinWidth = 84;

    /// <summary>Filled 12 px chevron-to-bar glyph for the First button, mirrored automatically in right-to-left layout.</summary>
    public static VectorPath FirstGlyph => s_firstGlyph ??= VectorPath
        .Parse("M 2 2.5 C 2 2.22 2.22 2 2.5 2 C 2.78 2 3 2.22 3 2.5 L 3 9.5 C 3 9.78 2.78 10 2.5 10 C 2.22 10 2 9.78 2 9.5 Z M 9.35 2.15 C 9.55 2.34 9.55 2.66 9.35 2.85 L 6.21 6 L 9.35 9.15 C 9.55 9.34 9.55 9.66 9.35 9.85 C 9.16 10.05 8.84 10.05 8.65 9.85 L 5.15 6.35 C 4.95 6.16 4.95 5.84 5.15 5.65 L 8.65 2.15 C 8.84 1.95 9.16 1.95 9.35 2.15 Z")
        .WithViewBox(new Rect(0, 0, GlyphSize, GlyphSize))
        .WithMirroredWhenRightToLeft();

    /// <summary>Filled 12 px chevron-to-bar glyph for the Last button, mirrored automatically in right-to-left layout.</summary>
    public static VectorPath LastGlyph => s_lastGlyph ??= VectorPath
        .Parse("M 9 2.5 C 9 2.22 9.22 2 9.5 2 C 9.78 2 10 2.22 10 2.5 L 10 9.5 C 10 9.78 9.78 10 9.5 10 C 9.22 10 9 9.78 9 9.5 Z M 2.65 2.15 C 2.84 1.95 3.16 1.95 3.35 2.15 L 6.85 5.65 C 7.05 5.84 7.05 6.16 6.85 6.35 L 3.35 9.85 C 3.16 10.05 2.84 10.05 2.65 9.85 C 2.45 9.66 2.45 9.34 2.65 9.15 L 5.79 6 L 2.65 2.85 C 2.45 2.66 2.45 2.34 2.65 2.15 Z")
        .WithViewBox(new Rect(0, 0, GlyphSize, GlyphSize))
        .WithMirroredWhenRightToLeft();

    /// <summary>Subtle button backgrounds across states.</summary>
    public static readonly StateTokens NavigationButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Navigation and page button foregrounds across states.</summary>
    public static readonly StateTokens NavigationButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Accent fill on the selected page button in <see cref="PagerControlDisplayMode.ButtonPanel"/>.</summary>
    public static readonly ColorToken SelectedPageBackground =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Foreground on the selected page button in <see cref="PagerControlDisplayMode.ButtonPanel"/>.</summary>
    public static readonly ColorToken SelectedPageForeground =
        ColorToken.DefineAlias(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText);

    /// <summary>Muted foreground on prefix, suffix, and ellipsis labels.</summary>
    public static readonly ColorToken LabelForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>Icon navigation button style.</summary>
    public static Style NavigationButton => s_navButton ??= Freeze(new Style()
        .Background(NavigationButtonBackground.Rest)
        .Foreground(NavigationButtonForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(NavigationButtonBackground.Hover).Foreground(NavigationButtonForeground.Hover))
        .Pressed(s => s.Background(NavigationButtonBackground.Pressed).Foreground(NavigationButtonForeground.Pressed))
        .Disabled(s => s.Background(NavigationButtonBackground.Disabled).Foreground(NavigationButtonForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Unselected numeric button style inside <see cref="PagerControlDisplayMode.ButtonPanel"/>.</summary>
    public static Style PageButton => s_pageButton ??= Freeze(new Style()
        .Background(NavigationButtonBackground.Rest)
        .Foreground(NavigationButtonForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(8, 4))
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(s => s.Background(NavigationButtonBackground.Hover).Foreground(NavigationButtonForeground.Hover))
        .Pressed(s => s.Background(NavigationButtonBackground.Pressed).Foreground(NavigationButtonForeground.Pressed))
        .Disabled(s => s.Background(NavigationButtonBackground.Disabled).Foreground(NavigationButtonForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Selected numeric button style inside <see cref="PagerControlDisplayMode.ButtonPanel"/>.</summary>
    public static Style SelectedPageButton => s_selectedPageButton ??= Freeze(new Style()
        .Background(SelectedPageBackground)
        .Foreground(SelectedPageForeground)
        .FontWeight(600)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(new Insets(8, 4))
        .Cursor(CursorShape.Arrow)
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Style for prefix, suffix, and ellipsis text.</summary>
    public static Style Label => s_label ??= Freeze(new Style()
        .Foreground(LabelForeground));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A Fluent 2 pager control made by <see cref="FluentUI.PagerControl(Func{int}, Func{int}, Action{int}, PagerControlDisplayMode, PagerControlButtonVisibility, PagerControlButtonVisibility, PagerControlButtonVisibility, PagerControlButtonVisibility, ContentSlot?, ContentSlot?)"/>:
/// first/previous/next/last navigation buttons paired with a combo box, number box, or numbered button panel (WinUI's <c>PagerControl</c>).
/// </summary>
/// <remarks>
/// Accessibility: role <see cref="SemanticRole.Navigation"/>, a landmark: where a window has several, name each
/// (<c>.AccessibleName("Results pages")</c>). Each navigation button uses its localized name from
/// <see cref="ControlStrings"/>. The numbered buttons of <see cref="PagerControlDisplayMode.ButtonPanel"/> are a radio
/// group, the current page's checked: one <c>Tab</c> stop, on the current page. Left and right move focus among them
/// without turning the page, which <c>Space</c> or <c>Enter</c> on one does, as in WinUI. <c>Page Up</c> and
/// <c>Page Down</c> go to the previous or next page, <c>Home</c> and <c>End</c> to the first or last.
/// </remarks>
public sealed partial class PagerControlNode : Layout
{
    private readonly Func<int> _numberOfPages;
    private readonly Func<int> _selectedPageIndex;
    private readonly Action<int> _selectPage;

    private readonly StackLayout _firstButton;
    private readonly StackLayout _previousButton;
    private readonly StackLayout _nextButton;
    private readonly StackLayout _lastButton;
    private readonly PagerSlot _prefixLabel;
    private readonly PagerSlot _suffixLabel;
    private readonly ComboBoxNode<string, string> _comboBox;
    private readonly PagerSlot _numberBoxSlot;
    private readonly PagerButtonPanel _buttonPanel;
    private readonly RowLayout _row;
    private readonly Signal<bool> _focusInPages = new(false);
    private Node? _currentPageButton;
    private const int UnknownCountComboBoxStep = 100;

    private byte _displayMode;
    private byte _firstVisibility;
    private byte _previousVisibility;
    private byte _nextVisibility;
    private byte _lastVisibility;
    private ContentSlot? _prefixText;
    private ContentSlot? _suffixText;

    private bool _alwaysShowFirstLast = true;
    private int _builtNumberBoxPages = int.MinValue;
    private int _builtPanelPages = int.MinValue;
    private int _builtPanelSelected = -2;
    private bool _builtPanelFirstLast;

    internal PagerControlNode(
        Func<int> numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        PagerControlDisplayMode displayMode,
        PagerControlButtonVisibility firstButtonVisibility,
        PagerControlButtonVisibility previousButtonVisibility,
        PagerControlButtonVisibility nextButtonVisibility,
        PagerControlButtonVisibility lastButtonVisibility,
        ContentSlot? prefixText,
        ContentSlot? suffixText)
    {
        ValidateDisplayMode(displayMode);
        ValidateButtonVisibility(firstButtonVisibility, nameof(firstButtonVisibility));
        ValidateButtonVisibility(previousButtonVisibility, nameof(previousButtonVisibility));
        ValidateButtonVisibility(nextButtonVisibility, nameof(nextButtonVisibility));
        ValidateButtonVisibility(lastButtonVisibility, nameof(lastButtonVisibility));

        _numberOfPages = numberOfPages;
        _selectedPageIndex = selectedPageIndex;
        _selectPage = selectPage;
        _displayMode = (byte)displayMode;
        _firstVisibility = (byte)firstButtonVisibility;
        _previousVisibility = (byte)previousButtonVisibility;
        _nextVisibility = (byte)nextButtonVisibility;
        _lastVisibility = (byte)lastButtonVisibility;
        _prefixText = prefixText;
        _suffixText = suffixText;

        _firstButton = CreateNavButton(
            PagerControlStyles.FirstGlyph,
            static () => ControlStrings.Current.First,
            () => GoToPage(0),
            () => SelectedPageIndex > 0);

        _previousButton = CreateNavButton(
            Glyphs.ChevronStart,
            static () => ControlStrings.Current.Previous,
            () => GoToPage(SelectedPageIndex - 1),
            () => SelectedPageIndex > 0);

        _nextButton = CreateNavButton(
            Glyphs.ChevronEnd,
            static () => ControlStrings.Current.Next,
            () => GoToPage(SelectedPageIndex + 1),
            () => CanGoForward);

        _lastButton = CreateNavButton(
            PagerControlStyles.LastGlyph,
            static () => ControlStrings.Current.Last,
            () => GoToPage(NumberOfPages - 1),
            () => NumberOfPages >= 0 && CanGoForward);

        _prefixLabel = new PagerSlot();
        _prefixLabel.Style(PagerControlStyles.Label)
            .Visible(() => EffectiveDisplayMode is PagerControlDisplayMode.ComboBox or PagerControlDisplayMode.NumberBox
                && !IsBlank(PrefixTextContent));

        _comboBox = FluentUI.ComboBox(
                selected: () => SelectedPageIndex >= 0 ? (SelectedPageIndex + 1).ToString(CultureInfo.InvariantCulture) : null,
                select: item =>
                {
                    if (int.TryParse(item, CultureInfo.InvariantCulture, out int page) && page >= 1)
                        GoToPage(page - 1);
                },
                items: GetComboBoxItems,
                key: static item => item,
                text: static item => item)
            .FontFeatures(FontFeatures.TabularFigures)
            .MinWidth(PagerControlStyles.ComboBoxMinWidth)
            .Enabled(() => NumberOfPages != 0)
            .Semantics(static s => s.Name(ControlStrings.Current.Page)) // Source: PagerControl.cpp, the combo box's name, PagerControlPageText.
            .Visible(() => EffectiveDisplayMode == PagerControlDisplayMode.ComboBox);

        _numberBoxSlot = new PagerSlot();
        _numberBoxSlot.Visible(() => EffectiveDisplayMode == PagerControlDisplayMode.NumberBox);

        _suffixLabel = new PagerSlot();
        // The default, "of N", says nothing while the number of pages is unknown.
        _suffixLabel.Style(PagerControlStyles.Label)
            .Visible(() => EffectiveDisplayMode is PagerControlDisplayMode.ComboBox or PagerControlDisplayMode.NumberBox
                && (SuffixTextContent is { } suffix ? !IsBlank(suffix) : NumberOfPages >= 0));

        _buttonPanel = new PagerButtonPanel();
        _buttonPanel.Visible(() => EffectiveDisplayMode == PagerControlDisplayMode.ButtonPanel).Role(SemanticRole.RadioGroup);

        _row = UI.Row(
                _firstButton,
                _previousButton,
                _prefixLabel,
                _comboBox,
                _numberBoxSlot,
                _suffixLabel,
                _buttonPanel,
                _nextButton,
                _lastButton)
            .Gap(PagerControlStyles.ItemSpacing)
            .AlignItems(Align.Center);

        AddChild(_row);
        this.Role(SemanticRole.Navigation);
        this.OnControlKeyDown(OnKey);

        Effect.Start(SyncPrefix);
        Effect.Start(SyncSuffix);
        Effect.Start(SyncButtons);
        Effect.Start(SyncNumberBox);
        Effect.Start(SyncButtonPanel);
    }

    /// <summary>
    /// Total number of pages, or <c>-1</c> while it is unknown (WinUI's infinite pages); other negative numbers are
    /// zero; tracked.
    /// </summary>
    public int NumberOfPages => _numberOfPages() is var count && count == -1 ? -1 : Math.Max(0, count);

    /// <summary>
    /// Zero-based index of the current page, clamped to <c>[0, NumberOfPages - 1]</c> (at least zero while the number
    /// of pages is unknown), or <c>-1</c> when empty; tracked.
    /// </summary>
    public int SelectedPageIndex
    {
        get
        {
            int count = NumberOfPages;
            return count switch
            {
                0 => -1,
                < 0 => Math.Max(0, _selectedPageIndex()),
                _ => Math.Clamp(_selectedPageIndex(), 0, count - 1),
            };
        }
    }

    private bool CanGoForward
    {
        get
        {
            int selected = SelectedPageIndex;
            int count = NumberOfPages;
            return selected >= 0 && (count < 0 || selected < count - 1);
        }
    }

    /// <summary>The selector mode actually active after resolving <see cref="PagerControlDisplayMode.Auto"/>; tracked.</summary>
    public PagerControlDisplayMode EffectiveDisplayMode => DisplayMode == PagerControlDisplayMode.Auto
        ? (NumberOfPages is >= 0 and <= PagerControlStyles.AutoComboBoxThreshold
            ? PagerControlDisplayMode.ComboBox
            : PagerControlDisplayMode.NumberBox)
        : DisplayMode;

    /// <summary>How the page selector is presented; tracked.</summary>
    public PagerControlDisplayMode DisplayMode
    {
        get => (PagerControlDisplayMode)Get(ref _displayMode);
        set
        {
            ValidateDisplayMode(value);
            if (Set(ref _displayMode, (byte)value))
                InvalidateLayout();
        }
    }

    /// <summary>Visibility rule for the First button; tracked.</summary>
    public PagerControlButtonVisibility FirstButtonVisibility
    {
        get => (PagerControlButtonVisibility)Get(ref _firstVisibility);
        set
        {
            ValidateButtonVisibility(value, nameof(value));
            Set(ref _firstVisibility, (byte)value);
        }
    }

    /// <summary>Visibility rule for the Previous button; tracked.</summary>
    public PagerControlButtonVisibility PreviousButtonVisibility
    {
        get => (PagerControlButtonVisibility)Get(ref _previousVisibility);
        set
        {
            ValidateButtonVisibility(value, nameof(value));
            Set(ref _previousVisibility, (byte)value);
        }
    }

    /// <summary>Visibility rule for the Next button; tracked.</summary>
    public PagerControlButtonVisibility NextButtonVisibility
    {
        get => (PagerControlButtonVisibility)Get(ref _nextVisibility);
        set
        {
            ValidateButtonVisibility(value, nameof(value));
            Set(ref _nextVisibility, (byte)value);
        }
    }

    /// <summary>Visibility rule for the Last button; tracked.</summary>
    public PagerControlButtonVisibility LastButtonVisibility
    {
        get => (PagerControlButtonVisibility)Get(ref _lastVisibility);
        set
        {
            ValidateButtonVisibility(value, nameof(value));
            Set(ref _lastVisibility, (byte)value);
        }
    }

    /// <summary>
    /// Whether the button panel keeps buttons for the first and last pages when it shows only the pages around the
    /// current one (the default); tracked. While the number of pages is unknown, the first page's button stays.
    /// </summary>
    public bool ButtonPanelAlwaysShowFirstLastPageIndex
    {
        get => Get(ref _alwaysShowFirstLast);
        set => Set(ref _alwaysShowFirstLast, value);
    }

    /// <summary>
    /// The text of the custom label shown before the selector, or the name given with other content; setting it shows
    /// that text. <see langword="null"/> uses the localized "Page" string, <c>""</c> hides it; tracked.
    /// </summary>
    public string? PrefixText
    {
        get => PrefixTextContent?.Name;
        set => PrefixTextContent = value;
    }

    /// <summary>What is shown before the selector in place of the localized "Page" string, if anything; tracked.</summary>
    public ContentSlot? PrefixTextContent
    {
        get => Get(ref _prefixText);
        set => Set(ref _prefixText, value);
    }

    /// <summary>
    /// The text of the custom label shown after the selector, or the name given with other content; setting it shows
    /// that text. <see langword="null"/> uses the localized "of N" string (nothing while the number of pages is
    /// unknown), <c>""</c> hides it; tracked.
    /// </summary>
    public string? SuffixText
    {
        get => SuffixTextContent?.Name;
        set => SuffixTextContent = value;
    }

    /// <summary>What is shown after the selector in place of the localized "of N" string, if anything; tracked.</summary>
    public ContentSlot? SuffixTextContent
    {
        get => Get(ref _suffixText);
        set => Set(ref _suffixText, value);
    }

    /// <summary>The First page button, for tests and styling.</summary>
    public Node FirstButton => _firstButton;

    /// <summary>The Previous page button, for tests and styling.</summary>
    public Node PreviousButton => _previousButton;

    /// <summary>The Next page button, for tests and styling.</summary>
    public Node NextButton => _nextButton;

    /// <summary>The Last page button, for tests and styling.</summary>
    public Node LastButton => _lastButton;

    /// <summary>The combo box page selector, for tests and styling.</summary>
    public ComboBoxNode<string, string> ComboBoxSelector => _comboBox;

    /// <summary>The container holding the number box selector when active, for tests.</summary>
    public Node NumberBoxSlot => _numberBoxSlot;

    /// <summary>The horizontal row of numeric buttons when <see cref="PagerControlDisplayMode.ButtonPanel"/> is active, for tests.</summary>
    public Layout ButtonPanel => _buttonPanel;

    private static bool IsBlank(ContentSlot? content) => content is { IsText: true, Name: "" };

    private void SyncPrefix() =>
        SetLabel(_prefixLabel, PrefixTextContent, static () => ControlStrings.Current.Page);

    private void SyncSuffix() => SetLabel(
        _suffixLabel,
        SuffixTextContent,
        () => NumberOfPages is var count && count >= 0 ? ControlStrings.Current.PageCount(count) : "");

    private static void SetLabel(PagerSlot label, ContentSlot? content, Func<string> fallback) =>
        _ = Reactive.Untracked(() =>
        {
            label.SetContent(content?.ToNode(static t => t.MaxLines(1)) ?? UI.Text(fallback).MaxLines(1));
            return 0;
        });

    private static void ValidateDisplayMode(PagerControlDisplayMode mode)
    {
        if ((uint)mode > (uint)PagerControlDisplayMode.NumberBox)
            throw new ArgumentOutOfRangeException(nameof(mode), "Unknown PagerControlDisplayMode value.");
    }

    private static void ValidateButtonVisibility(PagerControlButtonVisibility visibility, string paramName)
    {
        if ((uint)visibility > (uint)PagerControlButtonVisibility.Hidden)
            throw new ArgumentOutOfRangeException(paramName, "Unknown PagerControlButtonVisibility value.");
    }

    private static StackLayout CreateNavButton(VectorPath glyph, Func<string> name, Action onClick, Func<bool> canNavigate) =>
        UI.Stack(UI.Icon(glyph).Width(PagerControlStyles.GlyphSize).Height(PagerControlStyles.GlyphSize))
            .AlignItems(Align.Center)
            .Width(PagerControlStyles.ButtonSize)
            .Height(PagerControlStyles.ButtonSize)
            .Style(PagerControlStyles.NavigationButton)
            .Enabled(canNavigate)
            .Clickable(onClick)
            .ClicksOnEnter()
            .Role(SemanticRole.Button)
            .Semantics(s => s.Name(name()));

    private IEnumerable<string> GetComboBoxItems()
    {
        int count = NumberOfPages;
        // Without a total, a list of a hundred pages, and of the next hundreds as the current page reaches them.
        // Source: PagerControl.cpp, c_infiniteModeComboBoxItemsIncrement.
        if (count < 0)
            count = ((SelectedPageIndex / UnknownCountComboBoxStep) + 1) * UnknownCountComboBoxStep;
        for (int i = 1; i <= count; i++)
            yield return i.ToString(CultureInfo.InvariantCulture);
    }

    private void GoToPage(int index)
    {
        int count = NumberOfPages;
        if (count == 0)
            return;
        int clamped = count < 0 ? Math.Max(0, index) : Math.Clamp(index, 0, count - 1);
        if (clamped != SelectedPageIndex)
            _selectPage(clamped);
    }

    private void SyncButtons()
    {
        bool canBack = SelectedPageIndex > 0;
        bool canForward = CanGoForward;

        _firstButton.IsVisible = ShouldShowButton(FirstButtonVisibility, canBack);
        _previousButton.IsVisible = ShouldShowButton(PreviousButtonVisibility, canBack);
        _nextButton.IsVisible = ShouldShowButton(NextButtonVisibility, canForward);
        // There is no last page to go to without a total.
        _lastButton.IsVisible = NumberOfPages >= 0 && ShouldShowButton(LastButtonVisibility, canForward);
    }

    private static bool ShouldShowButton(PagerControlButtonVisibility visibility, bool canNavigate) => visibility switch
    {
        PagerControlButtonVisibility.Visible => true,
        PagerControlButtonVisibility.HiddenOnEdge => canNavigate,
        PagerControlButtonVisibility.Hidden => false,
        _ => false,
    };

    private void SyncNumberBox()
    {
        int count = NumberOfPages;
        if (EffectiveDisplayMode != PagerControlDisplayMode.NumberBox)
            return;
        if (_builtNumberBoxPages == count && _numberBoxSlot.Children.Length > 0)
            return;

        _builtNumberBoxPages = count;
        _ = Reactive.Untracked(() =>
        {
            ReplaceNumberBox(count);
            return 0;
        });
    }

    // A number box's limits are fixed, so another page count is another box. What the user was doing in the old one,
    // focus and a number typed and not committed, moves to the new one.
    private void ReplaceNumberBox(int count)
    {
        NumberBoxNode? old = _numberBoxSlot.Children.Length > 0 ? (NumberBoxNode)_numberBoxSlot.Children[0] : null;
        bool focused = old is not null && WindowHost?.FocusedNode == old.Field;
        string? typed = null;
        if (focused)
        {
            string text = old!.Field.Text;
            if (text != old.Value.ToString(old.NumberFormat, CultureInfo.InvariantCulture))
                typed = text;
            // An empty field commits nothing as it loses focus.
            old.Field.Text = "";
        }

        NumberBoxNode box = FluentUI.NumberBox(
                value: () => NumberOfPages != 0 ? SelectedPageIndex + 1 : 0,
                onChanged: v =>
                {
                    if (!double.IsNaN(v))
                        GoToPage((int)Math.Min(int.MaxValue, Math.Round(v)) - 1);
                },
                minimum: count != 0 ? 1 : 0,
                maximum: count < 0 ? double.PositiveInfinity : Math.Max(1, count),
                smallChange: 1,
                largeChange: 5,
                numberFormat: "F0",
                spinButtonPlacement: NumberBoxSpinButtonPlacement.Inline)
            .MinWidth(PagerControlStyles.NumberBoxMinWidth)
            .Enabled(() => NumberOfPages != 0);
        box.Semantics(static s => s.Name(ControlStrings.Current.Page));
        _numberBoxSlot.SetContent(box);

        if (focused && box.Field.Focus() && typed is not null)
            box.Field.Text = typed;
    }

    private void SyncButtonPanel()
    {
        if (EffectiveDisplayMode != PagerControlDisplayMode.ButtonPanel)
            return;

        int count = NumberOfPages;
        int selected = SelectedPageIndex;
        bool firstLast = ButtonPanelAlwaysShowFirstLastPageIndex;
        if (_builtPanelPages == count && _builtPanelSelected == selected && _builtPanelFirstLast == firstLast)
            return;

        _builtPanelFirstLast = firstLast;

        _builtPanelPages = count;
        _builtPanelSelected = selected;
        // The page buttons are made again for the new page; focus on one of them goes to the current page's.
        bool focusFollows = IsFocusInPages();

        if (count == 0)
        {
            _buttonPanel.ClearAll();
            return;
        }

        if (count > 0 && count <= PagerControlStyles.MaxVisibleButtons)
        {
            var items = new Node[count];
            for (int page = 1; page <= count; page++)
                items[page - 1] = CreatePageButton(page, selected);
            _buttonPanel.ReplaceAll(items);
            FocusCurrentPage(focusFollows);
            return;
        }

        var panelItems = new List<Node>(PagerControlStyles.MaxVisibleButtons);
        if (count < 0)
            AddPagesWithoutTotal(panelItems, selected);
        else
            AddPagesAround(panelItems, count, selected, firstLast);

        _buttonPanel.ReplaceAll(panelItems);
        FocusCurrentPage(focusFollows);
    }

    // Source: PagerControl.cpp, UpdateNumberPanelCollectionStartWithEllipsis, CenterWithEllipsis and EndWithEllipsis.
    private void AddPagesAround(List<Node> items, int count, int selected, bool firstLast)
    {
        int current = Math.Clamp(selected + 1, 1, count);
        if (current <= 4)
        {
            for (int page = 1; page <= 5; page++)
                items.Add(CreatePageButton(page, selected));
            if (firstLast)
            {
                items.Add(CreateEllipsis());
                items.Add(CreatePageButton(count, selected));
            }

            return;
        }

        bool atEnd = current >= count - 3;
        if (firstLast)
        {
            items.Add(CreatePageButton(1, selected));
            items.Add(CreateEllipsis());
        }

        for (int page = atEnd ? count - 4 : current - 1; page <= (atEnd ? count : current + 1); page++)
            items.Add(CreatePageButton(page, selected));
        if (firstLast && !atEnd)
        {
            items.Add(CreateEllipsis());
            items.Add(CreatePageButton(count, selected));
        }
    }

    // Source: PagerControl.cpp, UpdateNumberOfPanelCollectionInfiniteItems.
    private void AddPagesWithoutTotal(List<Node> items, int selected)
    {
        if (selected < 3)
        {
            for (int page = 1; page <= 5; page++)
                items.Add(CreatePageButton(page, selected));
            return;
        }

        items.Add(CreatePageButton(1, selected));
        items.Add(CreateEllipsis());
        for (int page = selected; page <= selected + 2; page++)
            items.Add(CreatePageButton(page, selected));
    }

    private bool IsFocusInPages() =>
        WindowHost?.FocusedNode is { } focused && focused != _buttonPanel && _buttonPanel.IsAncestorOrSelf(focused);

    private void FocusCurrentPage(bool focusFollows)
    {
        if (focusFollows && _currentPageButton is { IsMounted: true } button)
            button.Focus();
    }

    /// <summary>Focuses the next page button in a direction, past an ellipsis; at the end, focus stays.</summary>
    private void FocusPageBeside(Node button, int step)
    {
        ReadOnlySpan<Node> pages = _buttonPanel.Children;
        for (int i = pages.IndexOf(button) + step; (uint)i < (uint)pages.Length; i += step)
        {
            if (pages[i].Focus())
                return;
        }
    }

    // Holds one node, replaced when what it shows is.
    private sealed class PagerSlot : Layout
    {
        public void SetContent(Node child)
        {
            while (Children.Length > 0)
                RemoveChildAt(Children.Length - 1);
            AddChild(child);
            InvalidateLayout();
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            if (children.Count == 0)
                return constraints.Constrain(default);
            LayoutChild child = children[0];
            Size size = child.Measure(constraints);
            child.Place(0, 0);
            return constraints.Constrain(size);
        }
    }

    private sealed class PagerButtonPanel : Layout
    {
        public void ClearAll()
        {
            while (Children.Length > 0)
                RemoveChildAt(Children.Length - 1);
            InvalidateLayout();
        }

        public void ReplaceAll(IReadOnlyList<Node> items)
        {
            while (Children.Length > 0)
                RemoveChildAt(Children.Length - 1);
            for (int i = 0; i < items.Count; i++)
                AddChild(items[i]);
            InvalidateLayout();
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            int count = children.Count;
            if (count == 0)
                return constraints.Constrain(default);
            float x = 0;
            float height = 0;
            var childConstraints = new Constraints(0, constraints.MaxWidth, constraints.MinHeight, constraints.MaxHeight);
            for (int i = 0; i < count; i++)
            {
                Size size = children[i].Measure(childConstraints);
                children[i].Place(x, 0);
                x += size.Width + (i + 1 < count ? PagerControlStyles.ItemSpacing : 0);
                height = MathF.Max(height, size.Height);
            }

            return constraints.Constrain(new Size(x, height));
        }
    }

    private StackLayout CreatePageButton(int oneBasedPage, int selectedIndex)
    {
        int pageIndex = oneBasedPage - 1;
        bool isSelected = pageIndex == selectedIndex;
        string label = oneBasedPage.ToString(CultureInfo.InvariantCulture);
        StackLayout button = UI.Stack(UI.Text(label).FontFeatures(FontFeatures.TabularFigures).MaxLines(1))
            .AlignItems(Align.Center)
            .MinWidth(PagerControlStyles.ButtonSize)
            .Height(PagerControlStyles.ButtonSize)
            .Style(isSelected ? PagerControlStyles.SelectedPageButton : PagerControlStyles.PageButton)
            // One page of the set is the current one: a radio button, checked for the current page, at its place among
            // all the pages. (A selected state on a button makes AccessKit take it for a selectable item, and UI
            // Automation's adapter then drops its Invoke pattern.)
            .Selectable(() => SelectedPageIndex == pageIndex, () => GoToPage(pageIndex), enterSelects: true)
            // One Tab stop, on the current page, as a radio group has; left and right move focus between the pages (OnKey).
            .TabStop(() => !_focusInPages.Value && SelectedPageIndex == pageIndex)
            .OnFocusChanged(focused => _focusInPages.Value = focused || IsFocusInPages())
            .Semantics(s => s.PositionInSet(oneBasedPage, NumberOfPages))
            .AccessibleName(label);
        if (isSelected)
            _currentPageButton = button;
        return button;
    }

    private static StackLayout CreateEllipsis() =>
        UI.Stack(UI.Text("…").Style(PagerControlStyles.Label).MaxLines(1))
            .AlignItems(Align.Center)
            .MinWidth(PagerControlStyles.ButtonSize / 2f)
            .Height(PagerControlStyles.ButtonSize)
            .AccessibilityHidden();

    private void OnKey(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (mods != 0)
            return;

        // In the page buttons, left and right move focus alone: turning a page may load it, so only a press of one does.
        // Source: WinUI, PagerControl::OnRootGridKeyDown (Left and Right call FocusManager.TryMoveFocus).
        if (e.Target is Node target && target != _buttonPanel && _buttonPanel.IsAncestorOrSelf(target))
        {
            bool rtl = IsRightToLeft;
            int step = e.Key.Named switch
            {
                NamedKey.ArrowRight => rtl ? -1 : 1,
                NamedKey.ArrowLeft => rtl ? 1 : -1,
                _ => 0,
            };
            if (step != 0)
            {
                FocusPageBeside(target, step);
                e.Handled = true;
                return;
            }
        }

        switch (e.Key.Named)
        {
            case NamedKey.PageUp:
                if (SelectedPageIndex > 0)
                {
                    GoToPage(SelectedPageIndex - 1);
                    e.Handled = true;
                }
                break;
            case NamedKey.PageDown:
                if (CanGoForward)
                {
                    GoToPage(SelectedPageIndex + 1);
                    e.Handled = true;
                }
                break;
            case NamedKey.Home:
                if (e.Target is not TextEditorNode && NumberOfPages != 0)
                {
                    GoToPage(0);
                    e.Handled = true;
                }
                break;
            case NamedKey.End:
                if (e.Target is not TextEditorNode && NumberOfPages > 0)
                {
                    GoToPage(NumberOfPages - 1);
                    e.Handled = true;
                }
                break;
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A pager control bound to a reactive page count and selection (WinUI's <c>PagerControl</c>): first/previous/next/last
    /// buttons around a combo box, number box, or numbered button panel.
    /// </summary>
    /// <param name="numberOfPages">Reads the total number of pages, <c>-1</c> while it is unknown; tracked.</param>
    /// <param name="selectedPageIndex">Reads the zero-based current page index; tracked.</param>
    /// <param name="selectPage">Called with the new zero-based page index when the user navigates.</param>
    /// <param name="displayMode">How the page number selector is presented.</param>
    /// <param name="firstButtonVisibility">Visibility rule for the First button.</param>
    /// <param name="previousButtonVisibility">Visibility rule for the Previous button.</param>
    /// <param name="nextButtonVisibility">Visibility rule for the Next button.</param>
    /// <param name="lastButtonVisibility">Visibility rule for the Last button.</param>
    /// <param name="prefixText">Label shown before the selector; <see langword="null"/> uses localized "Page", <c>""</c> hides it.</param>
    /// <param name="suffixText">Label shown after the selector; <see langword="null"/> uses localized "of N", <c>""</c> hides it.</param>
    public static PagerControlNode PagerControl(
        Func<int> numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto,
        PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible,
        ContentSlot? prefixText = null,
        ContentSlot? suffixText = null)
    {
        ArgumentNullException.ThrowIfNull(numberOfPages);
        ArgumentNullException.ThrowIfNull(selectedPageIndex);
        ArgumentNullException.ThrowIfNull(selectPage);
        return new PagerControlNode(
            numberOfPages, selectedPageIndex, selectPage, displayMode,
            firstButtonVisibility, previousButtonVisibility, nextButtonVisibility, lastButtonVisibility,
            prefixText, suffixText);
    }

    /// <summary>A pager control with a fixed page count bound to <paramref name="selectedPageIndex"/> and <paramref name="selectPage"/>.</summary>
    /// <param name="numberOfPages">The total number of pages, <c>-1</c> if unknown.</param>
    /// <param name="selectedPageIndex">Reads the zero-based current page index; tracked.</param>
    /// <param name="selectPage">Called with the new zero-based page index when the user navigates.</param>
    /// <param name="displayMode">How the page number selector is presented.</param>
    /// <param name="firstButtonVisibility">Visibility rule for the First button.</param>
    /// <param name="previousButtonVisibility">Visibility rule for the Previous button.</param>
    /// <param name="nextButtonVisibility">Visibility rule for the Next button.</param>
    /// <param name="lastButtonVisibility">Visibility rule for the Last button.</param>
    /// <param name="prefixText">Label shown before the selector; <see langword="null"/> uses localized "Page", <c>""</c> hides it.</param>
    /// <param name="suffixText">Label shown after the selector; <see langword="null"/> uses localized "of N", <c>""</c> hides it.</param>
    public static PagerControlNode PagerControl(
        int numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto,
        PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible,
        ContentSlot? prefixText = null,
        ContentSlot? suffixText = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfPages, -1);
        ArgumentNullException.ThrowIfNull(selectedPageIndex);
        ArgumentNullException.ThrowIfNull(selectPage);
        return new PagerControlNode(
            () => numberOfPages, selectedPageIndex, selectPage, displayMode,
            firstButtonVisibility, previousButtonVisibility, nextButtonVisibility, lastButtonVisibility,
            prefixText, suffixText);
    }

    /// <summary>An uncontrolled pager control that keeps its own zero-based current page index starting at zero.</summary>
    /// <param name="numberOfPages">The total number of pages, <c>-1</c> if unknown.</param>
    /// <param name="displayMode">How the page number selector is presented.</param>
    /// <param name="firstButtonVisibility">Visibility rule for the First button.</param>
    /// <param name="previousButtonVisibility">Visibility rule for the Previous button.</param>
    /// <param name="nextButtonVisibility">Visibility rule for the Next button.</param>
    /// <param name="lastButtonVisibility">Visibility rule for the Last button.</param>
    /// <param name="prefixText">Label shown before the selector; <see langword="null"/> uses localized "Page", <c>""</c> hides it.</param>
    /// <param name="suffixText">Label shown after the selector; <see langword="null"/> uses localized "of N", <c>""</c> hides it.</param>
    public static PagerControlNode PagerControl(
        int numberOfPages,
        PagerControlDisplayMode displayMode = PagerControlDisplayMode.Auto,
        PagerControlButtonVisibility firstButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility previousButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility nextButtonVisibility = PagerControlButtonVisibility.Visible,
        PagerControlButtonVisibility lastButtonVisibility = PagerControlButtonVisibility.Visible,
        ContentSlot? prefixText = null,
        ContentSlot? suffixText = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfPages, -1);
        var page = new Signal<int>(0);
        return new PagerControlNode(
            () => numberOfPages, () => page.Value, i => page.Value = i, displayMode,
            firstButtonVisibility, previousButtonVisibility, nextButtonVisibility, lastButtonVisibility,
            prefixText, suffixText);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Sets how the pager control's page selector is displayed.</summary>
    [Modifier]
    public static PagerControlNode DisplayMode(this PagerControlNode node, PagerControlDisplayMode mode)
    {
        node.DisplayMode = mode;
        return node;
    }

    /// <summary>Sets the visibility rule for the First button.</summary>
    [Modifier]
    public static PagerControlNode FirstButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)
    {
        node.FirstButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets the visibility rule for the Previous button.</summary>
    [Modifier]
    public static PagerControlNode PreviousButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)
    {
        node.PreviousButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets the visibility rule for the Next button.</summary>
    [Modifier]
    public static PagerControlNode NextButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)
    {
        node.NextButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets the visibility rule for the Last button.</summary>
    [Modifier]
    public static PagerControlNode LastButtonVisibility(this PagerControlNode node, PagerControlButtonVisibility visibility)
    {
        node.LastButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets whether the button panel keeps buttons for the first and last pages.</summary>
    [Modifier]
    public static PagerControlNode ButtonPanelAlwaysShowFirstLastPageIndex(this PagerControlNode node, bool show)
    {
        node.ButtonPanelAlwaysShowFirstLastPageIndex = show;
        return node;
    }

    /// <summary>Sets custom label text shown before the pager selector (<c>""</c> hides it).</summary>
    [Modifier]
    public static PagerControlNode PrefixText(this PagerControlNode node, string? text)
    {
        node.PrefixText = text;
        return node;
    }

    /// <summary>Shows other content before the pager selector, such as <c>Slot(() =&gt; ...)</c>.</summary>
    public static PagerControlNode PrefixText(this PagerControlNode node, ContentSlot? content)
    {
        node.PrefixTextContent = content;
        return node;
    }

    /// <summary>Sets custom label text shown after the pager selector (<c>""</c> hides it).</summary>
    [Modifier]
    public static PagerControlNode SuffixText(this PagerControlNode node, string? text)
    {
        node.SuffixText = text;
        return node;
    }

    /// <summary>Shows other content after the pager selector, such as <c>Slot(() =&gt; ...)</c>.</summary>
    public static PagerControlNode SuffixText(this PagerControlNode node, ContentSlot? content)
    {
        node.SuffixTextContent = content;
        return node;
    }
}
