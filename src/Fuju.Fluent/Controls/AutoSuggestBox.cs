using Fuju.Theming;
using Fuju.Controls;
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
    private readonly Func<T, string> _itemText;
    private readonly Action<T>? _onSuggestionChosen;
    private readonly Action<string>? _onQuerySubmitted;
    private readonly SuggestionList<T> _list;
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
        ContentSlot? placeholder,
        IconSlot? queryIcon)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(onTextChanged);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(itemText);

        _text = text;
        _onTextChanged = onTextChanged;
        _itemText = itemText;
        _onSuggestionChosen = onSuggestionChosen;
        _onQuerySubmitted = onQuerySubmitted;
        PlaceholderContent = placeholder;

        Field = UI.TextField("");
        if (placeholder is not null)
            Field.Placeholder(() => placeholder.Name ?? string.Empty);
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
        // Without a key of its own, a suggestion is the same one while its text is.
        _list = new SuggestionList<T>(Field, suggestions, item => itemText(item) ?? string.Empty, itemText, Choose);
        Effect.Start(OnTrackedSuggestionsChanged);
    }

    /// <summary>The underlying single-line text field.</summary>
    public TextEditorNode Field { get; }

    /// <summary>
    /// The box's validation, shown below its field as a text box shows its own, and above nothing else of the box;
    /// <see cref="Validation.None"/> for none. It is the field's (<see cref="TextEditorNode.ValidationStatus"/>).
    /// </summary>
    public Validation ValidationStatus
    {
        get => Field.ValidationStatus;
        set => Field.ValidationStatus = value;
    }

    /// <summary>The suggestion list popup.</summary>
    public PopupNode Popup => _list.Popup;

    /// <summary>Whether the suggestion list popup is open; tracked.</summary>
    public bool IsSuggestionListOpen => _list.IsOpen;

    /// <summary>The index of the keyboard-highlighted suggestion, or -1 for none; tracked. It follows its suggestion when the others change.</summary>
    public int HighlightedIndex => _list.HighlightedIndex;

    /// <summary>The placeholder shown while the field is empty, if any; tracked.</summary>
    public string? PlaceholderText => PlaceholderContent?.Name;

    /// <summary>The placeholder as it was given.</summary>
    public ContentSlot? PlaceholderContent { get; }

    internal DropDownItems<T, object> Items => _list.Items;

    /// <summary>The suggestion rows in the open popup, for tests: those in or near view, the only ones there are.</summary>
    public ReadOnlySpan<Node> ItemRows => _list.BuiltRows;

    /// <summary>
    /// The tallest the suggestion list grows, in logical pixels, before it scrolls (WinUI's
    /// <c>MaxSuggestionListHeight</c>); <see cref="AutoSuggestBoxStyles.MaxDropDownHeight"/> by default. A change shows
    /// the next time it opens.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive, finite number.</exception>
    public float MaxDropDownHeight
    {
        get => _list.MaxHeight;
        set => _list.MaxHeight = value;
    }

    /// <summary>Opens the suggestion list if enabled and suggestions are available.</summary>
    public void Open()
    {
        if (!IsEffectivelyEnabled)
            return;
        _list.Refresh(track: false);
        if (_list.Items.Count == 0)
            return;
        _suppressOpen = false;
        _list.Highlight(-1);
        _list.Open();
    }

    /// <summary>Closes the suggestion list and clears the active highlight.</summary>
    public void Close() => _list.Close();

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        LayoutChild field = children[0];
        Size size = field.Measure(constraints);
        field.Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <inheritdoc/>
    protected override void OnUnmount() => Close();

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

        _list.Refresh(track: false);
        _list.Highlight(-1);
        if (IsEffectivelyEnabled && IsMounted && _list.Items.Count > 0)
        {
            _list.ScrollToStart();
            _list.Open();
        }
        else
        {
            _list.Close();
        }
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
                if (!_list.IsOpenNow)
                {
                    _list.Refresh(track: false);
                    if (_list.Items.Count == 0)
                        return;
                    _suppressOpen = false;
                    _list.Highlight(-1);
                    _list.Open();
                }

                _list.MoveHighlight(e.Key.Named == NamedKey.ArrowDown);
                e.Handled = true;
                break;
            }

            case NamedKey.Enter:
                if (!_list.ChooseHighlighted())
                    SubmitQuery();
                e.Handled = true;
                break;

            case NamedKey.Escape when _list.IsOpenNow:
                Close();
                e.Handled = true;
                break;
        }
    }

    private void Choose(T item)
    {
        string chosenText = _itemText(item) ?? string.Empty;
        _suppressOpen = true;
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

    private void OnTrackedSuggestionsChanged()
    {
        _list.Refresh(track: true);
        int count = _list.Items.Count;
        if (_list.IsOpenNow)
        {
            if (count == 0)
                Close();
        }
        else if (_hasUserEdited && !_suppressOpen && IsEffectivelyEnabled && Field.IsFocused && count > 0)
        {
            _list.Open();
        }
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) => _list.Describe(semantics);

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

public static partial class FluentUI
{
    /// <summary>
    /// A text box with live suggestions and query submission: WinUI's <c>AutoSuggestBox</c>.
    /// </summary>
    /// <typeparam name="T">The suggestion item type.</typeparam>
    /// <param name="text">Reads the current text; tracked.</param>
    /// <param name="onTextChanged">Called when the text changes from user input or choosing a suggestion.</param>
    /// <param name="suggestions">Returns the current suggestions; tracked.</param>
    /// <param name="itemText">A suggestion's text: what choosing it puts into the field, and what its row shows without an <c>.ItemTemplate(...)</c>.</param>
    /// <param name="onSuggestionChosen">Called after the user picks a suggestion from the drop-down list.</param>
    /// <param name="onQuerySubmitted">Called when the user presses <c>Enter</c> without a highlighted suggestion or clicks the query button.</param>
    /// <param name="placeholder">Shown while the field is empty: a text, or one that follows state. A field draws text only, so other content shows as its name.</param>
    /// <param name="queryIcon">Optional icon shown as an end query button inside the field: a path, an image or any content.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/>, <paramref name="onTextChanged"/>, <paramref name="suggestions"/>, or <paramref name="itemText"/> is <see langword="null"/>.</exception>
    public static AutoSuggestBoxNode<T> AutoSuggestBox<T>(
        Func<string> text,
        Action<string> onTextChanged,
        Func<IEnumerable<T>> suggestions,
        Func<T, string> itemText,
        Action<T>? onSuggestionChosen = null,
        Action<string>? onQuerySubmitted = null,
        ContentSlot? placeholder = null,
        IconSlot? queryIcon = null) =>
        new(text, onTextChanged, suggestions, itemText, onSuggestionChosen, onQuerySubmitted, placeholder, queryIcon);

    /// <summary>
    /// A text box with live string suggestions and query submission: WinUI's <c>AutoSuggestBox</c>.
    /// </summary>
    /// <param name="text">Reads the current text; tracked.</param>
    /// <param name="onTextChanged">Called when the text changes from user input or choosing a suggestion.</param>
    /// <param name="suggestions">Returns the current string suggestions; tracked.</param>
    /// <param name="onQuerySubmitted">Called when the user presses <c>Enter</c> without a highlighted suggestion or clicks the query button.</param>
    /// <param name="placeholder">Shown while the field is empty: a text, or one that follows state. A field draws text only, so other content shows as its name.</param>
    /// <param name="queryIcon">Optional icon shown as an end query button inside the field: a path, an image or any content.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/>, <paramref name="onTextChanged"/>, or <paramref name="suggestions"/> is <see langword="null"/>.</exception>
    public static AutoSuggestBoxNode<string> AutoSuggestBox(
        Func<string> text,
        Action<string> onTextChanged,
        Func<IEnumerable<string>> suggestions,
        Action<string>? onQuerySubmitted = null,
        ContentSlot? placeholder = null,
        IconSlot? queryIcon = null) =>
        AutoSuggestBox(text, onTextChanged, suggestions, static s => s, null, onQuerySubmitted, placeholder, queryIcon);
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows a validation message below the box and, with an error, turns its border red, as <c>.Validation(...)</c> does
    /// for a text box; <see cref="Validation.None"/> removes it.
    /// </summary>
    /// <param name="box">The text box with suggestions.</param>
    /// <param name="validation">The state and its message.</param>
    /// <example><c>AutoSuggestBox(...).Validation(() =&gt; City.Length &gt; 0 ? Validation.None : Validation.Error("Enter a city"))</c></example>
    [Modifier]
    public static AutoSuggestBoxNode<T> Validation<T>(this AutoSuggestBoxNode<T> box, Validation validation)
    {
        ArgumentNullException.ThrowIfNull(box);
        box.ValidationStatus = validation;
        return box;
    }

    /// <summary>
    /// Shows content of your own for each suggestion, as WinUI's <c>ItemTemplate</c> does; <c>itemText</c> stays what
    /// choosing one puts into the field, and its accessible name. Rows are as high as their content, and at least 32 px.
    /// </summary>
    /// <param name="box">The text box with suggestions.</param>
    /// <param name="template">Creates a suggestion's content, for each row that comes into view; not tracked.</param>
    /// <example><c>AutoSuggestBox(...).ItemTemplate(p =&gt; Column(Text(p.Name), Text(p.Address)))</c></example>
    public static AutoSuggestBoxNode<T> ItemTemplate<T>(this AutoSuggestBoxNode<T> box, Func<T, Node> template)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(template);
        box.Items.ItemTemplate = template;
        return box;
    }

    /// <summary>
    /// Changes the row the list makes for a suggestion with any modifier: <c>.Enabled(...)</c>, a tooltip, a test
    /// identifier. The arrows pass over a disabled row. Called again, it adds to what was said before.
    /// </summary>
    /// <param name="box">The text box with suggestions.</param>
    /// <param name="configure">
    /// Called with the suggestion and its row after the control's own modifiers, for each row that comes into view, and
    /// not tracked. It is also called with a row that is never shown, to learn whether a suggestion out of view is
    /// enabled, so leave everything but the row alone.
    /// </param>
    public static AutoSuggestBoxNode<T> ItemContainer<T>(this AutoSuggestBoxNode<T> box, Action<T, Node> configure)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(configure);
        box.Items.ItemContainer += configure;
        return box;
    }
}
