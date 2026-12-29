using Fuju.Controls;
using System.Globalization;
using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>When the previous and next navigation buttons of a <see cref="PipsPagerNode"/> are shown.</summary>
public enum PipsPagerButtonVisibility : byte
{
    /// <summary>Always shown while navigation in that direction is possible.</summary>
    Visible,

    /// <summary>
    /// Shown while the pointer is over the pager, from a finger's touch on it until focus leaves it, and while it has
    /// keyboard focus (and navigation in that direction is possible).
    /// </summary>
    VisibleOnPointerOver,

    /// <summary>Never shown and takes no layout space.</summary>
    Collapsed,
}

/// <summary>What a <see cref="PipsPagerNode"/>'s buttons do at the first and last pages.</summary>
public enum PipsPagerWrapMode : byte
{
    /// <summary>The buttons stop at the ends.</summary>
    None,

    /// <summary>Previous on the first page goes to the last and Next on the last to the first, when the total is known.</summary>
    Wrap,
}

/// <summary>
/// The looks, colours, and metrics of <see cref="FluentUI.PipsPager(Func{int}, Func{int}, Action{int}, int, Orientation, PipsPagerButtonVisibility, PipsPagerButtonVisibility)"/>,
/// following Fluent 2 / WinUI's <c>PipsPager_themeresources.xaml</c>.
/// </summary>
public static class PipsPagerStyles
{
    private static Style? s_pipContainer;
    private static Style? s_normalPip;
    private static Style? s_selectedPip;
    private static Style? s_navigationButton;

    /// <summary>The default maximum number of simultaneously visible pips.</summary>
    public const int DefaultMaxVisiblePips = 5;

    /// <summary>The interactive layout cell side length for each pip dot, in logical pixels.</summary>
    public const float PipSlotSize = 12;

    /// <summary>The resting diameter of a non-selected, non-overflow pip dot, in logical pixels.</summary>
    public const float NormalPipSize = 4;

    /// <summary>The expanded diameter of a hovered pip dot, in logical pixels.</summary>
    public const float HoveredPipSize = 6;

    /// <summary>The diameter of the selected pip dot, in logical pixels.</summary>
    public const float SelectedPipSize = 6;

    /// <summary>The reduced diameter of a boundary overflow pip dot when pages extend beyond the window, in logical pixels.</summary>
    public const float EdgePipSize = 3;

    /// <summary>The square side length of the previous and next navigation buttons, in logical pixels.</summary>
    public const float NavigationButtonSize = 20;

    /// <summary>The caret glyph size inside the previous and next navigation buttons, in logical pixels.</summary>
    public const float NavigationGlyphSize = 10;

    /// <summary>The spacing between a navigation button slot and the pip strip, in logical pixels.</summary>
    public const float NavigationButtonSpacing = 4;

    /// <summary>
    /// Normal pip dot colours across rest, hover, pressed, and disabled states:
    /// <c>ControlStrongFillColorDefault</c> (ButtonText / Highlight in high contrast) and
    /// <c>ControlStrongFillColorDisabled</c> when disabled.
    /// </summary>
    public static readonly StateTokens NormalPipFill = new(
        ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected pip dot fill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectedPipFill =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Selected pip dot fill when disabled: <c>AccentFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken SelectedPipDisabledFill =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>Navigation button background across states: subtle transparent, secondary on hover, tertiary pressed.</summary>
    public static readonly StateTokens NavigationButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Navigation button caret foreground across states: secondary at rest, primary hovered, tertiary pressed.</summary>
    public static readonly StateTokens NavigationButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorTertiary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The hit-target container style for each pip button, including its circular corner radius and focus visual.</summary>
    public static Style PipContainer => s_pipContainer ??= Freeze(new Style()
        .CornerRadius(PipSlotSize / 2)
        .Cursor(CursorShape.Arrow)
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The visual pill style for an unselected pip indicator dot.</summary>
    public static Style NormalPip => s_normalPip ??= Freeze(new Style()
        .Background(NormalPipFill.Rest)
        .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
        .Hover(static s => s.Background(NormalPipFill.Hover))
        .Pressed(static s => s.Background(NormalPipFill.Pressed))
        .Disabled(static s => s.Background(NormalPipFill.Disabled)));

    /// <summary>The visual pill style for the currently selected pip indicator dot.</summary>
    public static Style SelectedPip => s_selectedPip ??= Freeze(new Style()
        .Background(SelectedPipFill)
        .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
        .Disabled(static s => s.Background(SelectedPipDisabledFill)));

    /// <summary>The subtle 20 x 20 navigation button style for <see cref="PipsPagerNode.PreviousButton"/> and <see cref="PipsPagerNode.NextButton"/>.</summary>
    public static Style NavigationButton => s_navigationButton ??= Freeze(new Style()
        .Background(NavigationButtonBackground.Rest)
        .Foreground(NavigationButtonForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(NavigationButtonBackground.Hover).Foreground(NavigationButtonForeground.Hover))
        .Pressed(static s => s.Background(NavigationButtonBackground.Pressed).Foreground(NavigationButtonForeground.Pressed))
        .Disabled(static s => s.Background(NavigationButtonBackground.Disabled).Foreground(NavigationButtonForeground.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A compact page-indicator strip displaying a sliding window of selectable pips with shrinking edge overflow pips
/// and optional previous/next navigation buttons: WinUI's <c>PipsPager</c>. Made by
/// <see cref="FluentUI.PipsPager(Func{int}, Func{int}, Action{int}, int, Orientation, PipsPagerButtonVisibility, PipsPagerButtonVisibility)"/>
/// and its overloads.
/// </summary>
/// <remarks>
/// Accessibility: role radio group with orientation; each visible pip acts as a radio button reporting its
/// 1-based page position in the total page count, and navigation buttons expose localized previous/next button names.
/// </remarks>
public sealed partial class PipsPagerNode : Layout
{
    private readonly Func<int> _numberOfPages;
    private readonly Func<int> _selectedPageIndex;
    private readonly Action<int> _selectPage;
    private int _maxVisiblePips;
    private byte _orientation;
    private byte _previousVisibility;
    private byte _nextVisibility;
    private byte _wrapMode;
    private Style _normalPipStyle = PipsPagerStyles.NormalPip;
    private Style _selectedPipStyle = PipsPagerStyles.SelectedPip;
    private Size _normalPipSize = new(PipsPagerStyles.NormalPipSize, PipsPagerStyles.NormalPipSize);
    private Size _selectedPipSize = new(PipsPagerStyles.SelectedPipSize, PipsPagerStyles.SelectedPipSize);
    private readonly Scope? _ownerScope;

    private readonly StackLayout _prev;
    private readonly StackLayout _next;
    private readonly List<PipButton> _pipSlots = [];
    private readonly List<Node> _childrenBuffer = [];
    private readonly PagerHoverProbe _hoverProbe;
    private readonly Signal<bool> _pointerOver = new(false);
    private readonly Signal<bool> _focusInside = new(false);
    private readonly Signal<bool> _touched = new(false);
    private readonly Signal<bool> _keyboardInside = new(false);

    private readonly StackLayout _ghost;
    private readonly Animated<float> _slide = Animated.Create(0f);
    private float _slideDistance;

    private int _cachedCount = int.MinValue;
    private int _cachedSelected = -1;
    private int _windowStart;
    private int _visibleCount;
    private bool _pipFocusMovePending;
    private bool _pressed;

    internal PipsPagerNode(
        Func<int> numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        int maxVisiblePips,
        Orientation orientation,
        PipsPagerButtonVisibility previousButtonVisibility,
        PipsPagerButtonVisibility nextButtonVisibility)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxVisiblePips, 1);

        _numberOfPages = numberOfPages;
        _selectedPageIndex = selectedPageIndex;
        _selectPage = selectPage;
        _maxVisiblePips = maxVisiblePips;
        _orientation = (byte)orientation;
        _previousVisibility = (byte)previousButtonVisibility;
        _nextVisibility = (byte)nextButtonVisibility;
        _ownerScope = Scope.Current;

        _prev = CreateNavigationButton(
            () => Orientation == Orientation.Horizontal ? Glyphs.CaretStart : Glyphs.CaretUp,
            static () => ControlStrings.Current.Previous,
            MovePrevious);
        _next = CreateNavigationButton(
            () => Orientation == Orientation.Horizontal ? Glyphs.CaretEnd : Glyphs.CaretDown,
            static () => ControlStrings.Current.Next,
            MoveNext);

        // The pip the window slides away from, fading where it was.
        _ghost = new StackLayout();
        _ghost.Style(() => NormalPipStyle).AccessibilityHidden();
        _ghost.IsVisible = false;

        _hoverProbe = new PagerHoverProbe(this);
        _hoverProbe.InteractionStateFrom(this);

        this.Role(SemanticRole.RadioGroup)
            .Focusable(true)
            .TabStop(() => NumberOfPages == 0)
            .OnFocusChanged(_ => OnFocusMoved())
            .OnPointerPressed(OnPressed)
            .OnPointerCanceled(_ => _touched.Value = false);
        this.OnControlKeyDown(OnKey);

        RebuildChildOrder();
        Effect.Start(SyncState);
        Binding<float>.Start(this, () => _slide.Value, static (n, v) => ((PipsPagerNode)n).ApplySlide(v));
    }

    /// <summary>
    /// The total number of pages, or <c>-1</c> while it is unknown (WinUI's default); other negative numbers are zero.
    /// Reading it is tracked.
    /// </summary>
    public int NumberOfPages => _numberOfPages() is var count && count == -1 ? -1 : Math.Max(0, count);

    /// <summary>
    /// The active zero-based page index clamped to <c>[0, NumberOfPages - 1]</c> (at least zero while the number of
    /// pages is unknown), or <c>-1</c> when empty; reading it is tracked.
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

    /// <summary>The maximum number of pips shown at once in the sliding window; tracked.</summary>
    public int MaxVisiblePips
    {
        get => Get(ref _maxVisiblePips);
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (Set(ref _maxVisiblePips, value))
                InvalidateLayout();
        }
    }

    /// <summary>The axis along which the navigation buttons and pips are laid out; tracked.</summary>
    public Orientation Orientation
    {
        get => (Orientation)Get(ref _orientation);
        set
        {
            if (Set(ref _orientation, (byte)value))
            {
                InvalidateLayout();
                InvalidateSemantics();
            }
        }
    }

    /// <summary>How the visibility of <see cref="PreviousButton"/> is controlled; tracked.</summary>
    public PipsPagerButtonVisibility PreviousButtonVisibility
    {
        get => (PipsPagerButtonVisibility)Get(ref _previousVisibility);
        set
        {
            if (Set(ref _previousVisibility, (byte)value))
                InvalidateLayout();
        }
    }

    /// <summary>How the visibility of <see cref="NextButton"/> is controlled; tracked.</summary>
    public PipsPagerButtonVisibility NextButtonVisibility
    {
        get => (PipsPagerButtonVisibility)Get(ref _nextVisibility);
        set
        {
            if (Set(ref _nextVisibility, (byte)value))
                InvalidateLayout();
        }
    }

    /// <summary>What the buttons do at the first and last pages; tracked.</summary>
    public PipsPagerWrapMode WrapMode
    {
        get => (PipsPagerWrapMode)Get(ref _wrapMode);
        set => Set(ref _wrapMode, (byte)value);
    }

    /// <summary>The style of a pip that is not selected, <see cref="PipsPagerStyles.NormalPip"/> by default; tracked.</summary>
    public Style NormalPipStyle
    {
        get => Get(ref _normalPipStyle);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Set(ref _normalPipStyle, value);
        }
    }

    /// <summary>The style of the selected pip, <see cref="PipsPagerStyles.SelectedPip"/> by default; tracked.</summary>
    public Style SelectedPipStyle
    {
        get => Get(ref _selectedPipStyle);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Set(ref _selectedPipStyle, value);
        }
    }

    /// <summary>
    /// The size of a pip that is not selected, in logical pixels; its ends are round. A hovered pip is half as large
    /// again and one at an overflowing edge a quarter smaller. Tracked.
    /// </summary>
    public Size NormalPipSize
    {
        get => Get(ref _normalPipSize);
        set => Set(ref _normalPipSize, value);
    }

    /// <summary>The size of the selected pip, in logical pixels; its ends are round. Tracked.</summary>
    public Size SelectedPipSize
    {
        get => Get(ref _selectedPipSize);
        set => Set(ref _selectedPipSize, value);
    }

    /// <summary>The navigation button that steps to the previous page.</summary>
    public Node PreviousButton => _prev;

    /// <summary>The navigation button that steps to the next page.</summary>
    public Node NextButton => _next;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.RadioGroup;

    private int CountUntracked => Reactive.Untracked(() => NumberOfPages);

    private int SelectedUntracked => Reactive.Untracked(() => SelectedPageIndex);

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Orientation(Orientation);

    private StackLayout CreateNavigationButton(Func<VectorPath> glyph, Func<string> accessibleName, Action onClick)
    {
        return UI.Stack(
                UI.Icon(glyph)
                    .Width(PipsPagerStyles.NavigationGlyphSize)
                    .Height(PipsPagerStyles.NavigationGlyphSize))
            .AlignItems(Align.Center)
            .Width(PipsPagerStyles.NavigationButtonSize)
            .Height(PipsPagerStyles.NavigationButtonSize)
            .Style(PipsPagerStyles.NavigationButton)
            .Clickable(onClick)
            .Focusable(false)
            .Role(SemanticRole.Button)
            .AccessibleName(accessibleName);
    }

    private void MovePrevious()
    {
        int current = SelectedUntracked;
        if (current > 0)
            SelectPage(current - 1);
        else if (current == 0 && WrapsUntracked)
            SelectPage(CountUntracked - 1);
    }

    private void MoveNext()
    {
        int count = CountUntracked;
        int current = SelectedUntracked;
        if (current >= 0 && (count < 0 || current + 1 < count))
            SelectPage(current + 1);
        else if (current >= 0 && WrapsUntracked)
            SelectPage(0);
    }

    private bool WrapsUntracked => Reactive.Untracked(() => WrapMode == PipsPagerWrapMode.Wrap && NumberOfPages > 1);

    private void SelectPage(int pageIndex)
    {
        int count = CountUntracked;
        if (count == 0)
            return;
        _selectPage(count < 0 ? Math.Max(0, pageIndex) : Math.Clamp(pageIndex, 0, count - 1));
    }

    private void SyncState()
    {
        int count = NumberOfPages;
        int selected = SelectedPageIndex;
        int maxVisible = MaxVisiblePips;
        // Without a total there is always another page, so the window is full and overflows after.
        int visibleCount = count < 0 ? maxVisible : Math.Min(count, maxVisible);
        int windowStart = count >= 0 && count <= maxVisible
            ? 0
            : Math.Clamp(Math.Max(0, selected) - (visibleCount / 2), 0, count < 0 ? int.MaxValue : count - visibleCount);

        bool countChanged = count != _cachedCount;
        bool selectionChanged = selected != _cachedSelected;
        bool windowChanged = windowStart != _windowStart || visibleCount != _visibleCount;
        int slid = !countChanged && visibleCount == _visibleCount ? windowStart - _windowStart : 0;

        _cachedCount = count;
        _cachedSelected = selected;
        _windowStart = windowStart;
        _visibleCount = visibleCount;

        if (_pipSlots.Count != visibleCount)
        {
            while (_pipSlots.Count > visibleCount)
            {
                PipButton old = _pipSlots[^1];
                _pipSlots.RemoveAt(_pipSlots.Count - 1);
                old.DisposeScope();
                Detach(old);
            }

            while (_pipSlots.Count < visibleCount)
                _pipSlots.Add(new PipButton(this, _pipSlots.Count));

            RebuildChildOrder();
        }

        bool pointerOver = _pointerOver.Value || _touched.Value || _keyboardInside.Value;
        bool wraps = WrapMode == PipsPagerWrapMode.Wrap && count > 1;
        bool canPrev = wraps || (count != 0 && selected > 0);
        bool canNext = wraps || count < 0 || selected < count - 1;
        PipsPagerButtonVisibility previous = PreviousButtonVisibility;
        PipsPagerButtonVisibility next = NextButtonVisibility;

        _prev.IsEnabled = canPrev;
        _prev.IsVisible = canPrev && (previous == PipsPagerButtonVisibility.Visible ||
            (previous == PipsPagerButtonVisibility.VisibleOnPointerOver && pointerOver));

        _next.IsEnabled = canNext;
        _next.IsVisible = canNext && (next == PipsPagerButtonVisibility.Visible ||
            (next == PipsPagerButtonVisibility.VisibleOnPointerOver && pointerOver));

        bool hasOverflowBefore = windowStart > 0;
        bool hasOverflowAfter = count < 0 || windowStart + visibleCount < count;
        Size normalSize = NormalPipSize;
        Size selectedSize = SelectedPipSize;
        for (int i = 0; i < _pipSlots.Count; i++)
        {
            int pageIndex = windowStart + i;
            bool isSelected = pageIndex == selected;
            bool isShrunk = (i == 0 && hasOverflowBefore) || (i == visibleCount - 1 && hasOverflowAfter);
            _pipSlots[i].Sync(pageIndex, isSelected, isShrunk && !isSelected, isSelected ? selectedSize : normalSize);
        }

        if (slid != 0)
        {
            // Untracked: what starting the animation reads is not the pager's state.
            _ = Reactive.Untracked(() =>
            {
                Slide(slid);
                return 0;
            });
        }

        if (_pipFocusMovePending && (uint)(selected - windowStart) < (uint)_pipSlots.Count)
        {
            _pipFocusMovePending = false;
            PipButton selectedPip = _pipSlots[selected - windowStart];
            if (selectedPip.IsMounted)
                selectedPip.Focus();
        }

        if (countChanged || selectionChanged || windowChanged)
        {
            InvalidateLayout();
            InvalidateSemantics();
        }
    }

    // The window moved along the pages: the pips glide from where they were. Source: WinUI,
    // PipsPager::ScrollToCenterOfViewport animates the strip (BringIntoViewOptions.AnimationDesired).
    private void Slide(int pages)
    {
        if (!IsMounted || WindowHost is not { IsShowing: true } host || host.Clock.ReducesMotion)
            return;

        // One step: a jump of many pages slides as a single one does, with no run of pips it does not have.
        float step = Reactive.Untracked(() => Math.Max(PipsPagerStyles.PipSlotSize, MainOf(NormalPipSize) + PipMargin));
        _slideDistance = Math.Sign(pages) * step;
        _slide.SnapTo(1f);
        ApplySlide(1f);
        _ = _slide.AnimateTo(0f, host.Theme.Get(FluentMotion.ControlNormal));
    }

    private const float PipMargin = PipsPagerStyles.PipSlotSize - PipsPagerStyles.SelectedPipSize;

    private float MainOf(Size size) => Orientation == Orientation.Horizontal ? size.Width : size.Height;

    // remaining: how much of the slide is left, from 1 to 0.
    private void ApplySlide(float remaining)
    {
        bool sliding = remaining > 0f && _pipSlots.Count > 0;
        bool horizontal = Reactive.Untracked(() => Orientation == Orientation.Horizontal);
        float offset = sliding ? _slideDistance * remaining : 0f;
        if (horizontal && IsRightToLeft)
            offset = -offset;
        Point translation = horizontal ? new Point(offset, 0f) : new Point(0f, offset);

        // Moving forwards, the last pip enters; moving back, the first.
        int entering = _slideDistance > 0 ? _pipSlots.Count - 1 : 0;
        for (int i = 0; i < _pipSlots.Count; i++)
        {
            _pipSlots[i].Translate(translation);
            _pipSlots[i].Opacity(sliding && i == entering ? 1f - remaining : 1f);
        }

        _ghost.IsVisible = sliding;
        _ghost.Translate(translation);
        _ghost.Opacity(sliding ? remaining : 0f);
    }

    private void RebuildChildOrder()
    {
        _childrenBuffer.Clear();
        _childrenBuffer.Add(_prev);
        _childrenBuffer.Add(_ghost);
        for (int i = 0; i < _pipSlots.Count; i++)
            _childrenBuffer.Add(_pipSlots[i]);
        _childrenBuffer.Add(_next);
        _childrenBuffer.Add(_hoverProbe);
        ReplaceChildren(CollectionsMarshal.AsSpan(_childrenBuffer));
        _childrenBuffer.Clear();
    }

    // The buttons that show "on pointer over" show for a finger and for the keyboard too, as WinUI's do. Source: WinUI's
    // PipsPager.cpp: the buttons are visible while "m_isPointerOver || m_isFocused"; OnPointerEntered sets the first for
    // any kind of pointer, so a finger's press does, and OnPointerExited keeps it for a pointer that is still within the
    // pager's bounds, which is where a finger that lifts is: the buttons stay for the next tap. OnPointerCanceled clears
    // it. The second is focus that a pointer did not bring (OnGotFocus tests "btn.FocusState() != FocusState::Pointer"),
    // which here is focus shown as the keyboard's.
    //
    // Ours: a finger tells the window nothing after it lifts, so what ends its turn is the focus its tap gave the pager
    // moving out of it, a press that ends without having given it focus (the finger went on to pan what is around the
    // pager), or a mouse or pen coming over the pager and leaving.
    private void OnHoverStateChanged()
    {
        var interaction = GetInteraction();
        bool pressed = interaction is { IsPressed: true };
        if (_pressed && !pressed && !(WindowHost?.FocusedNode is { } focused && IsAncestorOrSelf(focused)))
            _touched.Value = false;
        _pressed = pressed;
        bool hovered = interaction is { IsHovered: true };
        if (!hovered && _pointerOver.Peek())
            _touched.Value = false;
        _pointerOver.Value = hovered;
    }

    private void OnPressed(PointerEventArgs e)
    {
        if (e.PointerType == PointerType.Touch)
            _touched.Value = true;
    }

    private void OnFocusMoved()
    {
        Node? focused = WindowHost?.FocusedNode;
        bool inside = focused is not null && IsAncestorOrSelf(focused);
        if (!inside)
            _touched.Value = false;
        _keyboardInside.Value = inside && focused!.IsFocusVisible;
    }

    private void OnPipFocusChanged()
    {
        bool inside = false;
        if (WindowHost?.FocusedNode is { } focused)
        {
            for (int i = 0; i < _pipSlots.Count; i++)
            {
                if (_pipSlots[i].IsAncestorOrSelf(focused))
                {
                    inside = true;
                    break;
                }
            }
        }

        _focusInside.Value = inside;
        OnFocusMoved();
    }

    private void OnKey(KeyEventArgs e)
    {
        if (!IsAncestorOrSelf(e.Target))
            return;

        KeyModifiers modifiers = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (modifiers != KeyModifiers.None)
            return;

        int count = CountUntracked;
        if (count == 0)
            return;

        int current = SelectedUntracked;
        int last = count < 0 ? int.MaxValue : count - 1;
        int target = int.MinValue;
        if (Orientation == Orientation.Horizontal)
        {
            bool rtl = IsRightToLeft;
            switch (e.Key.Named)
            {
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    int delta = (e.Key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1;
                    target = Math.Clamp(current + delta, 0, last);
                    break;
                case NamedKey.Home:
                    target = 0;
                    break;
                case NamedKey.End:
                    target = count < 0 ? int.MinValue : last;
                    break;
            }
        }
        else
        {
            switch (e.Key.Named)
            {
                case NamedKey.ArrowUp:
                    target = Math.Clamp(current - 1, 0, last);
                    break;
                case NamedKey.ArrowDown:
                    target = Math.Clamp(current + 1, 0, last);
                    break;
                case NamedKey.Home:
                    target = 0;
                    break;
                case NamedKey.End:
                    target = count < 0 ? int.MinValue : last;
                    break;
            }
        }

        if (target == int.MinValue)
            return;

        e.Handled = true;
        if (target != current)
        {
            if (e.Target is PipButton)
                _pipFocusMovePending = true;
            SelectPage(target);
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int visiblePips = _pipSlots.Count;
        if (visiblePips == 0)
            return constraints.Constrain(default);

        bool horizontal = Orientation == Orientation.Horizontal;
        float prevReserve = PreviousButtonVisibility != PipsPagerButtonVisibility.Collapsed ? PipsPagerStyles.NavigationButtonSize : 0;
        float nextReserve = NextButtonVisibility != PipsPagerButtonVisibility.Collapsed ? PipsPagerStyles.NavigationButtonSize : 0;
        float prevGap = prevReserve > 0 ? PipsPagerStyles.NavigationButtonSpacing : 0;
        float nextGap = nextReserve > 0 ? PipsPagerStyles.NavigationButtonSpacing : 0;

        float pipsSpan = 0;
        float pipsCross = 0;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i].Node is PipButton)
            {
                Size slot = children[i].Measure(new Constraints(0, float.PositiveInfinity, 0, float.PositiveInfinity));
                ((PipButton)children[i].Node).Slot = slot;
                pipsSpan += horizontal ? slot.Width : slot.Height;
                pipsCross = MathF.Max(pipsCross, horizontal ? slot.Height : slot.Width);
            }
        }

        float totalMain = prevReserve + prevGap + pipsSpan + nextGap + nextReserve;
        float totalCross = (prevReserve > 0 || nextReserve > 0)
            ? MathF.Max(PipsPagerStyles.NavigationButtonSize, pipsCross)
            : pipsCross;

        Size own = constraints.Constrain(horizontal ? new Size(totalMain, totalCross) : new Size(totalCross, totalMain));
        float originMain = MathF.Max(0, ((horizontal ? own.Width : own.Height) - totalMain) / 2);
        float originCross = MathF.Max(0, ((horizontal ? own.Height : own.Width) - totalCross) / 2);
        var button = new Size(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.NavigationButtonSize);
        float buttonCross = originCross + ((totalCross - PipsPagerStyles.NavigationButtonSize) / 2);
        float pipsStart = originMain + prevReserve + prevGap;
        float pipMain = pipsStart;

        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _prev)
            {
                child.Measure(Constraints.Tight(button));
                Place(child, originMain, buttonCross);
            }
            else if (child.Node == _next)
            {
                child.Measure(Constraints.Tight(button));
                Place(child, originMain + totalMain - PipsPagerStyles.NavigationButtonSize, buttonCross);
            }
            else if (child.Node is PipButton pip)
            {
                Size slot = pip.Slot;
                float main = horizontal ? slot.Width : slot.Height;
                float cross = horizontal ? slot.Height : slot.Width;
                Place(child, pipMain, originCross + ((totalCross - cross) / 2));
                pipMain += main;
            }
            else if (child.Node == _ghost)
            {
                // Just outside the window on the side it slid away from.
                const float size = PipsPagerStyles.EdgePipSize;
                _ghost.CornerRadius(size / 2);
                child.Measure(Constraints.Tight(new Size(size, size)));
                float beyond = (PipsPagerStyles.PipSlotSize - size) / 2;
                float main = _slideDistance > 0
                    ? pipsStart - PipsPagerStyles.PipSlotSize + beyond
                    : pipsStart + pipsSpan + beyond;
                Place(child, main, originCross + ((totalCross - size) / 2));
            }
        }

        return own;

        void Place(LayoutChild child, float main, float cross)
        {
            if (horizontal)
                child.Place(main, cross);
            else
                child.Place(cross, main);
        }
    }

    private sealed class PagerHoverProbe : Node
    {
        private readonly PipsPagerNode _owner;

        public PagerHoverProbe(PipsPagerNode owner)
        {
            _owner = owner;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnStateSourceChanged() => _owner.OnHoverStateChanged();
    }

    private sealed partial class PipButton : Layout
    {
        private readonly PipsPagerNode _owner;
        private readonly StackLayout _dot;
        private readonly PipStateProbe _stateProbe;
        private readonly Scope _scope;
        private readonly Signal<bool> _selected = new(false);
        private readonly Signal<int> _pageIndex = new(-1);

        private bool _isShrunk;
        private Size _size;
        private Size _lastDotSize = new(-1, -1);

        public PipButton(PipsPagerNode owner, int slotIndex)
        {
            _owner = owner;
            SlotIndex = slotIndex;
            _scope = new Scope(owner._ownerScope ?? owner.WindowHost?.RootScope, this);

            _dot = new StackLayout();
            _dot.InteractionStateFrom(this);
            _dot.AccessibilityHidden();

            _stateProbe = new PipStateProbe(this);
            _stateProbe.InteractionStateFrom(this);

            AddChild(_dot);
            AddChild(_stateProbe);

            _scope.Run(() =>
            {
                _dot.Style(() => _selected.Value ? _owner.SelectedPipStyle : _owner.NormalPipStyle);
                this.Style(PipsPagerStyles.PipContainer)
                    .Selectable(() => _selected.Value, () => _owner.SelectPage(_pageIndex.Value), enterSelects: true)
                    .Role(SemanticRole.RadioButton)
                    .TabStop(() => !_owner._focusInside.Value && _selected.Value)
                    .OnFocusChanged(_ => _owner.OnPipFocusChanged())
                    .Semantics(s =>
                    {
                        int page = _pageIndex.Value;
                        int count = _owner.NumberOfPages;
                        if (page >= 0 && count != 0)
                        {
                            s.Name((page + 1).ToString(CultureInfo.InvariantCulture))
                                .PositionInSet(page + 1, count);
                        }
                    });
            });
        }

        public int SlotIndex { get; }

        // What the pager's layout measured, for placing it.
        public Size Slot { get; set; }

        public void Sync(int pageIndex, bool selected, bool shrunk, Size size)
        {
            bool changed = _pageIndex.Value != pageIndex || _selected.Value != selected || _isShrunk != shrunk || _size != size;
            _pageIndex.Value = pageIndex;
            _selected.Value = selected;
            _isShrunk = shrunk;
            _size = size;
            if (changed)
                UpdateDotVisualSize();
        }

        public void DisposeScope() => _scope.Dispose();

        private Size DesiredDotSize()
        {
            if (_selected.Value)
                return _size;
            // Source for the ratios: PipsPager_themeresources.xaml, pips of 4 px grow to 6 under the pointer.
            float scale = GetInteraction() is { IsHovered: true } || GetInteraction() is { IsPressed: true }
                ? PipsPagerStyles.HoveredPipSize / PipsPagerStyles.NormalPipSize
                : _isShrunk ? PipsPagerStyles.EdgePipSize / PipsPagerStyles.NormalPipSize : 1f;
            return new Size(_size.Width * scale, _size.Height * scale);
        }

        private void UpdateDotVisualSize()
        {
            if (DesiredDotSize() != _lastDotSize)
                InvalidateLayout();
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            // The slot is that of the pip at rest, so hovering one moves no other.
            Size slot = constraints.Constrain(new Size(
                MathF.Max(PipsPagerStyles.PipSlotSize, _size.Width + PipMargin),
                MathF.Max(PipsPagerStyles.PipSlotSize, _size.Height + PipMargin)));
            Size dotSize = DesiredDotSize();
            if (dotSize != _lastDotSize)
            {
                _lastDotSize = dotSize;
                _dot.CornerRadius(MathF.Min(dotSize.Width, dotSize.Height) / 2);
            }

            if (children.Count > 0)
            {
                LayoutChild dotChild = children[0];
                dotChild.Measure(Constraints.Tight(dotSize));
                dotChild.Place((slot.Width - dotSize.Width) / 2, (slot.Height - dotSize.Height) / 2);
            }

            return slot;
        }

        private sealed class PipStateProbe : Node
        {
            private readonly PipButton _pip;

            public PipStateProbe(PipButton pip)
            {
                _pip = pip;
                MarkAsFragment();
            }

            /// <inheritdoc/>
            protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

            /// <inheritdoc/>
            protected override void OnStateSourceChanged() => _pip.UpdateDotVisualSize();
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A Fluent 2 / WinUI <c>PipsPager</c> displaying a sliding window of selectable page indicator pips with
    /// previous/next navigation buttons.
    /// </summary>
    /// <param name="numberOfPages">Reads the total page count, <c>-1</c> while it is unknown; tracked.</param>
    /// <param name="selectedPageIndex">Reads the zero-based active page index; tracked.</param>
    /// <param name="selectPage">Called with the requested zero-based page index when the user navigates or clicks a pip.</param>
    /// <param name="maxVisiblePips">Maximum number of simultaneously visible pips; <c>5</c> by default.</param>
    /// <param name="orientation">Layout orientation; <see cref="Orientation.Horizontal"/> by default.</param>
    /// <param name="previousButtonVisibility">When the previous button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <param name="nextButtonVisibility">When the next button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <remarks>Accessibility: role radio group with orientation; pips expose radio button semantics and page positions.</remarks>
    public static PipsPagerNode PipsPager(
        Func<int> numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        int maxVisiblePips = PipsPagerStyles.DefaultMaxVisiblePips,
        Orientation orientation = Orientation.Horizontal,
        PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver,
        PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)
    {
        ArgumentNullException.ThrowIfNull(numberOfPages);
        ArgumentNullException.ThrowIfNull(selectedPageIndex);
        ArgumentNullException.ThrowIfNull(selectPage);
        return new PipsPagerNode(
            numberOfPages,
            selectedPageIndex,
            selectPage,
            maxVisiblePips,
            orientation,
            previousButtonVisibility,
            nextButtonVisibility);
    }

    /// <summary>
    /// A Fluent 2 / WinUI <c>PipsPager</c> with a fixed page count and externally bound active page index.
    /// </summary>
    /// <param name="numberOfPages">Total number of pages, <c>-1</c> if unknown.</param>
    /// <param name="selectedPageIndex">Reads the zero-based active page index; tracked.</param>
    /// <param name="selectPage">Called with the requested zero-based page index.</param>
    /// <param name="maxVisiblePips">Maximum number of simultaneously visible pips; <c>5</c> by default.</param>
    /// <param name="orientation">Layout orientation; <see cref="Orientation.Horizontal"/> by default.</param>
    /// <param name="previousButtonVisibility">When the previous button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <param name="nextButtonVisibility">When the next button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <remarks><inheritdoc cref="PipsPager(Func{int}, Func{int}, Action{int}, int, Orientation, PipsPagerButtonVisibility, PipsPagerButtonVisibility)" path="/remarks"/></remarks>
    public static PipsPagerNode PipsPager(
        int numberOfPages,
        Func<int> selectedPageIndex,
        Action<int> selectPage,
        int maxVisiblePips = PipsPagerStyles.DefaultMaxVisiblePips,
        Orientation orientation = Orientation.Horizontal,
        PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver,
        PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfPages, -1);
        ArgumentNullException.ThrowIfNull(selectedPageIndex);
        ArgumentNullException.ThrowIfNull(selectPage);
        return new PipsPagerNode(
            () => numberOfPages,
            selectedPageIndex,
            selectPage,
            maxVisiblePips,
            orientation,
            previousButtonVisibility,
            nextButtonVisibility);
    }

    /// <summary>
    /// An uncontrolled Fluent 2 / WinUI <c>PipsPager</c> with a fixed page count that tracks its own selected page
    /// index, starting at page <c>0</c>.
    /// </summary>
    /// <param name="numberOfPages">Total number of pages, <c>-1</c> if unknown.</param>
    /// <param name="maxVisiblePips">Maximum number of simultaneously visible pips; <c>5</c> by default.</param>
    /// <param name="orientation">Layout orientation; <see cref="Orientation.Horizontal"/> by default.</param>
    /// <param name="previousButtonVisibility">When the previous button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <param name="nextButtonVisibility">When the next button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <remarks><inheritdoc cref="PipsPager(Func{int}, Func{int}, Action{int}, int, Orientation, PipsPagerButtonVisibility, PipsPagerButtonVisibility)" path="/remarks"/></remarks>
    public static PipsPagerNode PipsPager(
        int numberOfPages,
        int maxVisiblePips = PipsPagerStyles.DefaultMaxVisiblePips,
        Orientation orientation = Orientation.Horizontal,
        PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver,
        PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfPages, -1);
        var selected = new Signal<int>(0);
        return new PipsPagerNode(
            () => numberOfPages,
            () => selected.Value,
            page => selected.Value = page,
            maxVisiblePips,
            orientation,
            previousButtonVisibility,
            nextButtonVisibility);
    }

    /// <summary>
    /// An uncontrolled Fluent 2 / WinUI <c>PipsPager</c> with a tracked page count that tracks its own selected page
    /// index, starting at page <c>0</c>.
    /// </summary>
    /// <param name="numberOfPages">Reads the total page count, <c>-1</c> while it is unknown; tracked.</param>
    /// <param name="maxVisiblePips">Maximum number of simultaneously visible pips; <c>5</c> by default.</param>
    /// <param name="orientation">Layout orientation; <see cref="Orientation.Horizontal"/> by default.</param>
    /// <param name="previousButtonVisibility">When the previous button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <param name="nextButtonVisibility">When the next button is shown; <see cref="PipsPagerButtonVisibility.VisibleOnPointerOver"/> by default.</param>
    /// <remarks><inheritdoc cref="PipsPager(Func{int}, Func{int}, Action{int}, int, Orientation, PipsPagerButtonVisibility, PipsPagerButtonVisibility)" path="/remarks"/></remarks>
    public static PipsPagerNode PipsPager(
        Func<int> numberOfPages,
        int maxVisiblePips = PipsPagerStyles.DefaultMaxVisiblePips,
        Orientation orientation = Orientation.Horizontal,
        PipsPagerButtonVisibility previousButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver,
        PipsPagerButtonVisibility nextButtonVisibility = PipsPagerButtonVisibility.VisibleOnPointerOver)
    {
        ArgumentNullException.ThrowIfNull(numberOfPages);
        var selected = new Signal<int>(0);
        return new PipsPagerNode(
            numberOfPages,
            () => selected.Value,
            page => selected.Value = page,
            maxVisiblePips,
            orientation,
            previousButtonVisibility,
            nextButtonVisibility);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Sets the most pips a pips pager shows at once.</summary>
    [Modifier]
    public static PipsPagerNode MaxVisiblePips(this PipsPagerNode node, int count)
    {
        node.MaxVisiblePips = count;
        return node;
    }

    /// <summary>Sets the axis a pips pager lies along.</summary>
    [Modifier]
    public static PipsPagerNode Orientation(this PipsPagerNode node, Orientation orientation)
    {
        node.Orientation = orientation;
        return node;
    }

    /// <summary>Sets when a pips pager shows its previous button.</summary>
    [Modifier]
    public static PipsPagerNode PreviousButtonVisibility(this PipsPagerNode node, PipsPagerButtonVisibility visibility)
    {
        node.PreviousButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets when a pips pager shows its next button.</summary>
    [Modifier]
    public static PipsPagerNode NextButtonVisibility(this PipsPagerNode node, PipsPagerButtonVisibility visibility)
    {
        node.NextButtonVisibility = visibility;
        return node;
    }

    /// <summary>Sets whether a pips pager's buttons go round from the last page to the first.</summary>
    [Modifier]
    public static PipsPagerNode WrapMode(this PipsPagerNode node, PipsPagerWrapMode mode)
    {
        node.WrapMode = mode;
        return node;
    }

    /// <summary>Styles the pips of a pips pager that are not selected, in place of <see cref="PipsPagerStyles.NormalPip"/>.</summary>
    [Modifier]
    public static PipsPagerNode NormalPipStyle(this PipsPagerNode node, Style style)
    {
        node.NormalPipStyle = style;
        return node;
    }

    /// <summary>Styles the selected pip of a pips pager, in place of <see cref="PipsPagerStyles.SelectedPip"/>.</summary>
    [Modifier]
    public static PipsPagerNode SelectedPipStyle(this PipsPagerNode node, Style style)
    {
        node.SelectedPipStyle = style;
        return node;
    }

    /// <summary>Sets the size of the pips of a pips pager that are not selected.</summary>
    [Modifier]
    public static PipsPagerNode NormalPipSize(this PipsPagerNode node, Size size)
    {
        node.NormalPipSize = size;
        return node;
    }

    /// <summary>Sets the size of the selected pip of a pips pager.</summary>
    [Modifier]
    public static PipsPagerNode SelectedPipSize(this PipsPagerNode node, Size size)
    {
        node.SelectedPipSize = size;
        return node;
    }
}
