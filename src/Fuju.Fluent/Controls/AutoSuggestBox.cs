using Fuju.Theming;
using Fuju.Controls;
using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;

namespace Fuju.Fluent;

/// <summary>The looks and geometry of an <see cref="AutoSuggestBoxNode{T}"/> drop-down, sharing Fluent's flyout and combo-box styles.</summary>
public static class AutoSuggestBoxStyles
{
    /// <summary>The tallest the suggestion list grows, in logical pixels, before it scrolls.</summary>
    public const float MaxDropDownHeight = 360;

    /// <summary>The height of each suggestion row, in logical pixels.</summary>
    public const float ItemHeight = 32;

    /// <summary>The distance from one suggestion row's top to the next, in logical pixels.</summary>
    public const float ItemStride = ComboBoxStyles.ItemStride;

    /// <summary>The top and bottom margin inside the suggestion list, in logical pixels.</summary>
    public const float ListMargin = ComboBoxStyles.ListMargin;

    /// <summary>The drop-down presenter style (<see cref="FlyoutStyles.Presenter"/>).</summary>
    public static Style Presenter => FlyoutStyles.Presenter;

    /// <summary>A suggestion row's base style (<see cref="ComboBoxStyles.Item"/>).</summary>
    public static Style Item => ComboBoxStyles.Item;

    /// <summary>A highlighted suggestion row's fills (<see cref="ComboBoxStyles.SelectedItem"/>).</summary>
    public static Style SelectedItem => ComboBoxStyles.SelectedItem;

    /// <summary>An unhighlighted suggestion row's fills (<see cref="ComboBoxStyles.UnselectedItem"/>).</summary>
    public static Style UnselectedItem => ComboBoxStyles.UnselectedItem;

    /// <summary>The highlighted suggestion row's accent pill (<see cref="ComboBoxStyles.SelectionPill"/>).</summary>
    public static Style SelectionPill => ComboBoxStyles.SelectionPill;
}

/// <summary>
/// A text box with live suggestions and query submission: WinUI's <c>AutoSuggestBox</c>. Made by
/// <see cref="FluentUI.AutoSuggestBox{T}"/> or <see cref="FluentUI.AutoSuggestBox"/>.
/// </summary>
/// <typeparam name="T">The suggestion item type.</typeparam>
/// <remarks>
/// Accessibility: <see cref="Field"/> has role <see cref="SemanticRole.SearchInput"/> when a query icon is provided,
/// or <see cref="SemanticRole.EditableComboBox"/> otherwise; it exposes ExpandCollapse, <see cref="PopupKind.ListBox"/>,
/// controlled popup, and active descendant while open. The suggestion list is a <see cref="SemanticRole.ListBox"/>
/// whose rows are <see cref="SemanticRole.ListBoxOption"/>s that never steal keyboard focus from <see cref="Field"/>.
/// The field stands for the box (<see cref="Node.SemanticStandIn"/>): it reports the box's <c>.TestId</c>.
/// </remarks>
public sealed partial class AutoSuggestBoxNode<T> : Layout, ISemanticBehaviour
{
    private readonly Func<string> _text;
    private readonly Action<string> _onTextChanged;
    private readonly Func<IEnumerable<T>> _suggestions;
    private readonly Func<T, string> _itemText;
    private readonly Action<T>? _onSuggestionChosen;
    private readonly Action<string>? _onQuerySubmitted;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<int> _highlighted = new(-1);
    private readonly Signal<int> _snapshotVersion = new(0);
    private readonly List<T> _snapshot = [];
    private readonly List<Node> _rows = [];
    private readonly Effect _tracker;
    private ScrollViewNode? _scroll;
    private string? _lastPushed;
    private bool _suppressFieldChange;
    private bool _suppressOpen;
    private bool _hasUserEdited;

    internal AutoSuggestBoxNode(
        Func<string> text,
        Action<string> onTextChanged,
        Func<IEnumerable<T>> suggestions,
        Func<T, string> itemText,
        Action<T>? onSuggestionChosen,
        Action<string>? onQuerySubmitted,
        string? placeholder,
        VectorPath? queryIcon)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(onTextChanged);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(itemText);

        _text = text;
        _onTextChanged = onTextChanged;
        _suggestions = suggestions;
        _itemText = itemText;
        _onSuggestionChosen = onSuggestionChosen;
        _onQuerySubmitted = onQuerySubmitted;
        PlaceholderText = placeholder;

        Field = UI.TextField("");
        if (placeholder is not null)
            Field.PlaceholderText = placeholder;
        if (queryIcon is not null)
        {
            Field.InputPurpose = TextInputPurpose.Search;
            Field.EndButton(queryIcon, static () => ControlStrings.Current.Search, SubmitQuery);
            Field.EndButtonAt(Field.EndButtonCount - 1).Semantics(static s => s.Name(ControlStrings.Current.Search));
        }

        Field.Role(queryIcon is not null ? SemanticRole.SearchInput : SemanticRole.EditableComboBox);
        Field.SemanticBehaviour = this;
        SemanticStandIn = Field;
        Field.OnTextChanged(OnFieldTextChanged);
        Field.OnFocusChanged(OnFieldFocusChanged);

        // Handle arrow navigation, Enter and Escape before TextEditorNode's arrow/line behavior,
        // while keeping application Field.OnKeyDown handlers first.
        Field.OnControlKeyDown(OnFieldKeyDown, first: true);

        AddChild(Field);
        Binding<string>.Start(this, text, static (n, v) => ((AutoSuggestBoxNode<T>)n).OnBoundTextChanged(v));
        _tracker = Effect.Start(OnTrackedSuggestionsChanged);

        var options = new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Gap = FlyoutStyles.TargetGap,
            Margin = FlyoutStyles.SurfaceMargin,
            Anchor = Field,
            MatchesAnchorWidth = true,
            TakesKeyboard = false,
            LightDismiss = true,
            Dismissed = OnPopupDismissed,
            MaxSize = new Size(float.PositiveInfinity, AutoSuggestBoxStyles.MaxDropDownHeight),
            Adjustments = PopupAdjustments.Slide | PopupAdjustments.Shrink,
            Backdrop = FlyoutStyles.FlyoutBackdrop,
        };
        Popup = UI.ShowPopup(() => _open.Value, BuildDropDown, options);
        Field.AttachFragment(Popup); // On the node that describes it, so that the field is described again when its list opens.
    }

    /// <summary>The underlying single-line text field.</summary>
    public TextEditorNode Field { get; }

    /// <summary>The suggestion list popup.</summary>
    public PopupNode Popup { get; }

    /// <summary>Whether the suggestion list popup is open; tracked.</summary>
    public bool IsSuggestionListOpen => _open.Value;

    /// <summary>The index of the keyboard-highlighted suggestion, or -1 for none; tracked.</summary>
    public int HighlightedIndex => _highlighted.Value;

    /// <summary>The placeholder shown while the field is empty, if any.</summary>
    public string? PlaceholderText { get; }

    /// <summary>The suggestion rows currently materialized in the open popup, for tests.</summary>
    public ReadOnlySpan<Node> ItemRows => CollectionsMarshal.AsSpan(_rows);

    /// <summary>Opens the suggestion list if enabled and suggestions are available.</summary>
    public void Open()
    {
        if (!IsEffectivelyEnabled)
            return;
        RefreshSnapshot(track: false);
        if (_snapshot.Count == 0)
            return;
        _suppressOpen = false;
        _highlighted.Value = -1;
        _open.Value = true;
    }

    /// <summary>Closes the suggestion list and clears the active highlight.</summary>
    public void Close()
    {
        _open.Value = false;
        _highlighted.Value = -1;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild field = children[0];
        Size size = field.Measure(constraints);
        field.Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        Close();
        _scroll = null;
        _rows.Clear();
    }

    private void OnBoundTextChanged(string? value)
    {
        string next = value ?? string.Empty;
        if (string.Equals(next, _lastPushed, StringComparison.Ordinal) && string.Equals(next, Field.Text, StringComparison.Ordinal))
            return;
        _lastPushed = null;
        SetFieldText(next);
    }

    private void OnFieldTextChanged(string text)
    {
        if (_suppressFieldChange)
            return;

        _hasUserEdited = true;
        _suppressOpen = false;
        _lastPushed = text;
        _onTextChanged(text);

        string bound = Reactive.Untracked(_text) ?? string.Empty;
        if (!string.Equals(bound, text, StringComparison.Ordinal))
        {
            int fromEnd = text.Length - Field.Selection.Caret;
            _lastPushed = bound;
            SetFieldText(bound);
            int caret = Math.Clamp(bound.Length - fromEnd, 0, bound.Length);
            Field.Select(caret, caret);
        }

        RefreshSnapshot(track: false);
        _highlighted.Value = -1;
        _open.Value = IsEffectivelyEnabled && IsMounted && _snapshot.Count > 0;
    }

    private void OnFieldFocusChanged(bool focused)
    {
        if (!focused)
            Close();
    }

    private void OnFieldKeyDown(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || Field.IsComposing || !IsEffectivelyEnabled)
            return;

        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        if (mods != KeyModifiers.None)
            return;

        switch (e.Key.Named)
        {
            case NamedKey.ArrowDown:
            case NamedKey.ArrowUp:
            {
                bool down = e.Key.Named == NamedKey.ArrowDown;
                if (!_open.Peek())
                {
                    RefreshSnapshot(track: false);
                    if (_snapshot.Count == 0)
                        return;
                    _suppressOpen = false;
                    _open.Value = true;
                    _highlighted.Value = down ? 0 : _snapshot.Count - 1;
                }
                else
                {
                    int count = _snapshot.Count;
                    if (count == 0)
                    {
                        Close();
                        return;
                    }

                    int current = _highlighted.Peek();
                    int next = down
                        ? (current < 0 || current >= count - 1 ? 0 : current + 1)
                        : (current <= 0 || current >= count ? count - 1 : current - 1);
                    _highlighted.Value = next;
                    if ((uint)next < (uint)_rows.Count)
                        _scroll?.ScrollIntoView(_rows[next]);
                }

                e.Handled = true;
                break;
            }

            case NamedKey.Enter:
            {
                int highlighted = _highlighted.Peek();
                if (_open.Peek() && (uint)highlighted < (uint)_snapshot.Count)
                    Choose(highlighted);
                else
                    SubmitQuery();
                e.Handled = true;
                break;
            }

            case NamedKey.Escape when _open.Peek():
                Close();
                e.Handled = true;
                break;
        }
    }

    private void OnPopupDismissed()
    {
        _open.Value = false;
        _highlighted.Value = -1;
        _scroll = null;
        _rows.Clear();
    }

    private void Choose(int index)
    {
        if ((uint)index >= (uint)_snapshot.Count)
            return;

        T item = _snapshot[index];
        string chosenText = _itemText(item) ?? string.Empty;
        _suppressOpen = true;
        Close();
        _lastPushed = chosenText;
        _onTextChanged(chosenText);
        _onSuggestionChosen?.Invoke(item);
        SetFieldText(chosenText);
    }

    private void SubmitQuery()
    {
        Close();
        _onQuerySubmitted?.Invoke(Field.Text);
    }

    private void SetFieldText(string text)
    {
        if (string.Equals(Field.Text, text, StringComparison.Ordinal))
            return;
        _suppressFieldChange = true;
        try
        {
            Field.Text = text;
        }
        finally
        {
            _suppressFieldChange = false;
        }
    }

    private void RefreshSnapshot(bool track)
    {
        IEnumerable<T>? items = track ? _suggestions() : Reactive.Untracked(_suggestions);
        _snapshot.Clear();
        if (items is not null)
        {
            foreach (T item in items)
                _snapshot.Add(item);
        }

        _snapshotVersion.Value = _snapshotVersion.Peek() + 1;
    }

    private void OnTrackedSuggestionsChanged()
    {
        RefreshSnapshot(track: true);
        int count = _snapshot.Count;
        if (_highlighted.Peek() >= count)
            _highlighted.Value = count > 0 ? 0 : -1;

        if (_open.Peek())
        {
            if (count == 0)
                Close();
        }
        else if (_hasUserEdited && !_suppressOpen && IsEffectivelyEnabled && Field.IsFocused && count > 0)
        {
            _open.Value = true;
        }
    }

    private Node BuildDropDown()
    {
        var host = new StackLayout();
        host.AlignItems(Align.Stretch);
        host.Add(UI.Dynamic(BuildSuggestionsColumn));

        ScrollViewNode scroll = UI.ScrollView(host);
        scroll.Focusable(false).AlignSelf(Align.Stretch, Align.Start);
        _scroll = scroll;

        StackLayout root = UI.Stack(scroll)
            .Style(AutoSuggestBoxStyles.Presenter)
            .AlignItems(Align.Stretch);
        var cleanup = new DropDownCleanup(this);
        root.AttachFragment(cleanup);
        return root;
    }

    private Node BuildSuggestionsColumn()
    {
        _ = _snapshotVersion.Value;
        _rows.Clear();

        var column = new ColumnLayout();
        column.AlignItems(Align.Stretch)
            .Padding(0, AutoSuggestBoxStyles.ListMargin, 0, AutoSuggestBoxStyles.ListMargin)
            .Role(SemanticRole.ListBox);

        int count = _snapshot.Count;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            string label = _itemText(_snapshot[i]) ?? string.Empty;
            StackLayout pill = UI.Stack()
                .Width(3)
                .Height(16)
                .Style(AutoSuggestBoxStyles.SelectionPill)
                .Opacity(() => _highlighted.Value == index ? 1f : 0f)
                .AlignSelf(Align.Center);

            RowLayout row = UI.Row(pill, UI.Text(label).MaxLines(1).Grow().Padding(start: 8))
                .AlignItems(Align.Center)
                .Height(AutoSuggestBoxStyles.ItemHeight)
                .Padding(end: 11)
                .Style(AutoSuggestBoxStyles.Item)
                .Style(() => _highlighted.Value == index ? AutoSuggestBoxStyles.SelectedItem : AutoSuggestBoxStyles.UnselectedItem)
                .Clickable(() => Choose(index))
                .Focusable(false)
                .Role(SemanticRole.ListBoxOption)
                .Semantics(s => s.Selected(_highlighted.Value == index).PositionInSet(index + 1, count));

            _rows.Add(row);
            column.Add(UI.Stack(row).Padding(5, 2, 5, 2).AlignItems(Align.Stretch));
        }

        int highlighted = _highlighted.Peek();
        if ((uint)highlighted < (uint)_rows.Count)
            _scroll?.ScrollIntoView(_rows[highlighted]);

        return column;
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics)
    {
        bool open = IsSuggestionListOpen;
        semantics.Expanded(open).HasPopup(PopupKind.ListBox)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (open)
        {
            if (Popup.Popup is { IsClosed: false, Root: { } root })
                semantics.Controls(root);
            int highlighted = HighlightedIndex;
            if ((uint)highlighted < (uint)_rows.Count)
                semantics.ActiveDescendant(_rows[highlighted]);
        }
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

    private sealed class DropDownCleanup : Node
    {
        private readonly AutoSuggestBoxNode<T> _owner;

        public DropDownCleanup(AutoSuggestBoxNode<T> owner)
        {
            _owner = owner;
            MarkAsFragment();
        }

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnUnmount()
        {
            _owner._scroll = null;
            if (!_owner._open.Peek())
                _owner._rows.Clear();
        }
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A text box with live suggestions and query submission: WinUI's <c>AutoSuggestBox</c>.
    /// </summary>
    /// <typeparam name="T">The suggestion item type.</typeparam>
    /// <param name="text">Reads the current text; tracked.</param>
    /// <param name="onTextChanged">Called when the text changes from user input or choosing a suggestion.</param>
    /// <param name="suggestions">Returns the current suggestions; tracked.</param>
    /// <param name="itemText">Formats each suggestion item for display and insertion into the field.</param>
    /// <param name="onSuggestionChosen">Called after the user picks a suggestion from the drop-down list.</param>
    /// <param name="onQuerySubmitted">Called when the user presses <c>Enter</c> without a highlighted suggestion or clicks the query button.</param>
    /// <param name="placeholder">Text shown while the field is empty.</param>
    /// <param name="queryIcon">Optional icon shown as an end query button inside the field.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/>, <paramref name="onTextChanged"/>, <paramref name="suggestions"/>, or <paramref name="itemText"/> is <see langword="null"/>.</exception>
    public static AutoSuggestBoxNode<T> AutoSuggestBox<T>(
        Func<string> text,
        Action<string> onTextChanged,
        Func<IEnumerable<T>> suggestions,
        Func<T, string> itemText,
        Action<T>? onSuggestionChosen = null,
        Action<string>? onQuerySubmitted = null,
        string? placeholder = null,
        VectorPath? queryIcon = null) =>
        new(text, onTextChanged, suggestions, itemText, onSuggestionChosen, onQuerySubmitted, placeholder, queryIcon);

    /// <summary>
    /// A text box with live string suggestions and query submission: WinUI's <c>AutoSuggestBox</c>.
    /// </summary>
    /// <param name="text">Reads the current text; tracked.</param>
    /// <param name="onTextChanged">Called when the text changes from user input or choosing a suggestion.</param>
    /// <param name="suggestions">Returns the current string suggestions; tracked.</param>
    /// <param name="onQuerySubmitted">Called when the user presses <c>Enter</c> without a highlighted suggestion or clicks the query button.</param>
    /// <param name="placeholder">Text shown while the field is empty.</param>
    /// <param name="queryIcon">Optional icon shown as an end query button inside the field.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/>, <paramref name="onTextChanged"/>, or <paramref name="suggestions"/> is <see langword="null"/>.</exception>
    public static AutoSuggestBoxNode<string> AutoSuggestBox(
        Func<string> text,
        Action<string> onTextChanged,
        Func<IEnumerable<string>> suggestions,
        Action<string>? onQuerySubmitted = null,
        string? placeholder = null,
        VectorPath? queryIcon = null) =>
        AutoSuggestBox(text, onTextChanged, suggestions, static s => s, null, onQuerySubmitted, placeholder, queryIcon);
}
