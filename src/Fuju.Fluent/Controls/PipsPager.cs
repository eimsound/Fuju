using Fuju.Controls;
using System.Globalization;
using System.Runtime.InteropServices;
using Fuju.Accessibility;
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
    private readonly int _maxVisiblePips;
    private readonly Orientation _orientation;
    private readonly PipsPagerButtonVisibility _previousVisibility;
    private readonly PipsPagerButtonVisibility _nextVisibility;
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

    private int _cachedCount = -1;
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
        _orientation = orientation;
        _previousVisibility = previousButtonVisibility;
        _nextVisibility = nextButtonVisibility;
        _ownerScope = Scope.Current;

        VectorPath prevGlyph = orientation == Orientation.Horizontal ? Glyphs.CaretStart : Glyphs.CaretUp;
        VectorPath nextGlyph = orientation == Orientation.Horizontal ? Glyphs.CaretEnd : Glyphs.CaretDown;

        _prev = CreateNavigationButton(prevGlyph, static () => ControlStrings.Current.Previous, MovePrevious);
        _next = CreateNavigationButton(nextGlyph, static () => ControlStrings.Current.Next, MoveNext);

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
    }

    /// <summary>The total number of pages clamped to zero or greater; reading it is tracked.</summary>
    public int NumberOfPages => Math.Max(0, _numberOfPages());

    /// <summary>The active zero-based page index clamped to <c>[0, NumberOfPages - 1]</c>, or <c>-1</c> when empty; reading it is tracked.</summary>
    public int SelectedPageIndex
    {
        get
        {
            int count = NumberOfPages;
            return count == 0 ? -1 : Math.Clamp(_selectedPageIndex(), 0, count - 1);
        }
    }

    /// <summary>The maximum number of pips shown at once in the sliding window.</summary>
    public int MaxVisiblePips => _maxVisiblePips;

    /// <summary>The axis along which the navigation buttons and pips are laid out.</summary>
    public Orientation Orientation => _orientation;

    /// <summary>How the visibility of <see cref="PreviousButton"/> is controlled.</summary>
    public PipsPagerButtonVisibility PreviousButtonVisibility => _previousVisibility;

    /// <summary>How the visibility of <see cref="NextButton"/> is controlled.</summary>
    public PipsPagerButtonVisibility NextButtonVisibility => _nextVisibility;

    /// <summary>The navigation button that steps to the previous page.</summary>
    public Node PreviousButton => _prev;

    /// <summary>The navigation button that steps to the next page.</summary>
    public Node NextButton => _next;

    /// <inheritdoc/>
    protected override SemanticRole SemanticRoleHint => SemanticRole.RadioGroup;

    private int CountUntracked => Reactive.Untracked(() => NumberOfPages);

    private int SelectedUntracked => Reactive.Untracked(() => SelectedPageIndex);

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Orientation(_orientation);

    private StackLayout CreateNavigationButton(VectorPath glyph, Func<string> accessibleName, Action onClick)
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
    }

    private void MoveNext()
    {
        int count = CountUntracked;
        int current = SelectedUntracked;
        if (current >= 0 && current + 1 < count)
            SelectPage(current + 1);
    }

    private void SelectPage(int pageIndex)
    {
        int count = CountUntracked;
        if (count <= 0)
            return;
        _selectPage(Math.Clamp(pageIndex, 0, count - 1));
    }

    private void SyncState()
    {
        int count = Math.Max(0, _numberOfPages());
        int selected = count == 0 ? -1 : Math.Clamp(_selectedPageIndex(), 0, count - 1);
        int visibleCount = Math.Min(count, _maxVisiblePips);
        int windowStart = count <= _maxVisiblePips
            ? 0
            : Math.Clamp(Math.Max(0, selected) - (visibleCount / 2), 0, count - visibleCount);

        bool countChanged = count != _cachedCount;
        bool selectionChanged = selected != _cachedSelected;
        bool windowChanged = windowStart != _windowStart || visibleCount != _visibleCount;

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
        bool canPrev = count > 1 && selected > 0;
        bool canNext = count > 1 && selected < count - 1;

        _prev.IsEnabled = canPrev;
        _prev.IsVisible = canPrev && (_previousVisibility == PipsPagerButtonVisibility.Visible ||
            (_previousVisibility == PipsPagerButtonVisibility.VisibleOnPointerOver && pointerOver));

        _next.IsEnabled = canNext;
        _next.IsVisible = canNext && (_nextVisibility == PipsPagerButtonVisibility.Visible ||
            (_nextVisibility == PipsPagerButtonVisibility.VisibleOnPointerOver && pointerOver));

        bool hasOverflowBefore = windowStart > 0;
        bool hasOverflowAfter = windowStart + visibleCount < count;
        for (int i = 0; i < _pipSlots.Count; i++)
        {
            int pageIndex = windowStart + i;
            bool isSelected = pageIndex == selected;
            bool isShrunk = (i == 0 && hasOverflowBefore) || (i == visibleCount - 1 && hasOverflowAfter);
            _pipSlots[i].Sync(pageIndex, isSelected, isShrunk && !isSelected);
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

    private void RebuildChildOrder()
    {
        _childrenBuffer.Clear();
        _childrenBuffer.Add(_prev);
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
        if (count <= 0)
            return;

        int current = SelectedUntracked;
        int target = int.MinValue;
        if (_orientation == Orientation.Horizontal)
        {
            bool rtl = IsRightToLeft;
            switch (e.Key.Named)
            {
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    int delta = (e.Key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1;
                    target = Math.Clamp(current + delta, 0, count - 1);
                    break;
                case NamedKey.Home:
                    target = 0;
                    break;
                case NamedKey.End:
                    target = count - 1;
                    break;
            }
        }
        else
        {
            switch (e.Key.Named)
            {
                case NamedKey.ArrowUp:
                    target = Math.Clamp(current - 1, 0, count - 1);
                    break;
                case NamedKey.ArrowDown:
                    target = Math.Clamp(current + 1, 0, count - 1);
                    break;
                case NamedKey.Home:
                    target = 0;
                    break;
                case NamedKey.End:
                    target = count - 1;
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

        float prevReserve = _previousVisibility != PipsPagerButtonVisibility.Collapsed ? PipsPagerStyles.NavigationButtonSize : 0;
        float nextReserve = _nextVisibility != PipsPagerButtonVisibility.Collapsed ? PipsPagerStyles.NavigationButtonSize : 0;
        float prevGap = prevReserve > 0 ? PipsPagerStyles.NavigationButtonSpacing : 0;
        float nextGap = nextReserve > 0 ? PipsPagerStyles.NavigationButtonSpacing : 0;
        float pipsSpan = visiblePips * PipsPagerStyles.PipSlotSize;

        float totalMain = prevReserve + prevGap + pipsSpan + nextGap + nextReserve;
        float totalCross = (prevReserve > 0 || nextReserve > 0)
            ? MathF.Max(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.PipSlotSize)
            : PipsPagerStyles.PipSlotSize;

        if (_orientation == Orientation.Horizontal)
        {
            Size own = constraints.Constrain(new Size(totalMain, totalCross));
            float originMain = MathF.Max(0, (own.Width - totalMain) / 2);
            float originCross = MathF.Max(0, (own.Height - totalCross) / 2);

            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                if (child.Node == _prev)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.NavigationButtonSize)));
                    child.Place(originMain, originCross + ((totalCross - PipsPagerStyles.NavigationButtonSize) / 2));
                }
                else if (child.Node == _next)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.NavigationButtonSize)));
                    child.Place(
                        originMain + totalMain - PipsPagerStyles.NavigationButtonSize,
                        originCross + ((totalCross - PipsPagerStyles.NavigationButtonSize) / 2));
                }
                else if (child.Node is PipButton pip)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.PipSlotSize, PipsPagerStyles.PipSlotSize)));
                    child.Place(
                        originMain + prevReserve + prevGap + (pip.SlotIndex * PipsPagerStyles.PipSlotSize),
                        originCross + ((totalCross - PipsPagerStyles.PipSlotSize) / 2));
                }
            }

            return own;
        }
        else
        {
            Size own = constraints.Constrain(new Size(totalCross, totalMain));
            float originCross = MathF.Max(0, (own.Width - totalCross) / 2);
            float originMain = MathF.Max(0, (own.Height - totalMain) / 2);

            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                if (child.Node == _prev)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.NavigationButtonSize)));
                    child.Place(originCross + ((totalCross - PipsPagerStyles.NavigationButtonSize) / 2), originMain);
                }
                else if (child.Node == _next)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.NavigationButtonSize, PipsPagerStyles.NavigationButtonSize)));
                    child.Place(
                        originCross + ((totalCross - PipsPagerStyles.NavigationButtonSize) / 2),
                        originMain + totalMain - PipsPagerStyles.NavigationButtonSize);
                }
                else if (child.Node is PipButton pip)
                {
                    child.Measure(Constraints.Tight(new Size(PipsPagerStyles.PipSlotSize, PipsPagerStyles.PipSlotSize)));
                    child.Place(
                        originCross + ((totalCross - PipsPagerStyles.PipSlotSize) / 2),
                        originMain + prevReserve + prevGap + (pip.SlotIndex * PipsPagerStyles.PipSlotSize));
                }
            }

            return own;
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
        private float _lastDotSize = -1;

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
                _dot.Style(() => _selected.Value ? PipsPagerStyles.SelectedPip : PipsPagerStyles.NormalPip);
                this.Style(PipsPagerStyles.PipContainer)
                    .Selectable(() => _selected.Value, () => _owner.SelectPage(_pageIndex.Value), enterSelects: true)
                    .Role(SemanticRole.RadioButton)
                    .TabStop(() => !_owner._focusInside.Value && _selected.Value)
                    .OnFocusChanged(_ => _owner.OnPipFocusChanged())
                    .Semantics(s =>
                    {
                        int page = _pageIndex.Value;
                        int count = _owner.NumberOfPages;
                        if (page >= 0 && count > 0)
                        {
                            s.Name((page + 1).ToString(CultureInfo.InvariantCulture))
                                .PositionInSet(page + 1, count);
                        }
                    });
            });
        }

        public int SlotIndex { get; }

        public void Sync(int pageIndex, bool selected, bool shrunk)
        {
            bool changed = _pageIndex.Value != pageIndex || _selected.Value != selected || _isShrunk != shrunk;
            _pageIndex.Value = pageIndex;
            _selected.Value = selected;
            _isShrunk = shrunk;
            if (changed)
                UpdateDotVisualSize();
        }

        public void DisposeScope() => _scope.Dispose();

        private float DesiredDotSize()
        {
            if (_selected.Value)
                return PipsPagerStyles.SelectedPipSize;
            if (GetInteraction() is { IsHovered: true } || GetInteraction() is { IsPressed: true })
                return PipsPagerStyles.HoveredPipSize;
            return _isShrunk ? PipsPagerStyles.EdgePipSize : PipsPagerStyles.NormalPipSize;
        }

        private void UpdateDotVisualSize()
        {
            float size = DesiredDotSize();
            if (size != _lastDotSize)
                InvalidateLayout();
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size slot = constraints.Constrain(new Size(PipsPagerStyles.PipSlotSize, PipsPagerStyles.PipSlotSize));
            float dotSize = DesiredDotSize();
            if (dotSize != _lastDotSize)
            {
                _lastDotSize = dotSize;
                _dot.CornerRadius(dotSize / 2);
            }

            if (children.Count > 0)
            {
                LayoutChild dotChild = children[0];
                dotChild.Measure(Constraints.Tight(new Size(dotSize, dotSize)));
                dotChild.Place((slot.Width - dotSize) / 2, (slot.Height - dotSize) / 2);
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
    /// <param name="numberOfPages">Reads the total page count; tracked.</param>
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
    /// <param name="numberOfPages">Total number of pages.</param>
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
        ArgumentOutOfRangeException.ThrowIfNegative(numberOfPages);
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
    /// <param name="numberOfPages">Total number of pages.</param>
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
        ArgumentOutOfRangeException.ThrowIfNegative(numberOfPages);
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
    /// <param name="numberOfPages">Reads the total page count; tracked.</param>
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
