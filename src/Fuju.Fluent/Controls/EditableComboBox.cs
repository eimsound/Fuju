using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// A drop-down selection whose box can be typed in, made by <see cref="FluentUI.EditableComboBox{T, TKey}"/>: WinUI's
/// <c>ComboBox</c> with <c>IsEditable</c>.
/// </summary>
/// <remarks>
/// Accessibility: <see cref="Field"/> has role <see cref="SemanticRole.EditableComboBox"/>, the text as its value,
/// ExpandCollapse, and while the list is open its "controls" relation to the list and the marked option as active
/// descendant; keyboard focus stays in it. It stands for the box (<see cref="Node.SemanticStandIn"/>): it reports the
/// box's <c>.TestId</c>. The arrow at its end is not an element of its own, as in WinUI.
/// </remarks>
public sealed partial class EditableComboBoxNode<T, TKey> : Layout, ISemanticBehaviour, IHeaderedControl
    where TKey : notnull
{
    private readonly Func<T?> _selected;
    private readonly Action<T> _select;
    private readonly Func<T, TKey> _key;
    private readonly Func<string?>? _customText;
    private readonly Action<string>? _submitText;
    private readonly SuggestionList<T> _list;
    private ContentSlot? _header;
    private ContentSlot? _description;
    private int _match = -1; // The item typed or moved to, until it is chosen.
    private string _lastText = ""; // The text and its selection as of the last edit, to tell typing from deleting.
    private int _lastSelected;
    private bool _setting;
    private bool _committing;

    internal EditableComboBoxNode(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, string> text,
        Func<string?>? customText, Action<string>? submitText, ContentSlot? placeholder)
    {
        _selected = selected;
        _select = select;
        _key = key;
        _customText = customText;
        _submitText = submitText;

        Field = UI.TextField("");
        if (placeholder is not null)
            Field.Placeholder(() => placeholder.Name ?? string.Empty);
        Field.ClearButton(false); // WinUI's text box in a combo box has none.
        Field.EndButton(Glyphs.ChevronDown, "", Toggle);
        Field.EndButtonAt(Field.EndButtonCount - 1).AccessibilityHidden();
        Field.Role(SemanticRole.EditableComboBox);
        Field.SemanticBehaviour = this;
        SemanticStandIn = Field;
        Field.OnEditStateChanged(OnEdited);
        Field.OnFocusChanged(focused =>
        {
            if (!focused)
                Commit();
        });
        Field.OnControlKeyDown(OnKey, first: true); // Before the editor takes the arrows and Enter.
        AddChild(Field);
        _list = new SuggestionList<T>(Field, items, item => key(item), text, Choose, dismissed: Commit, asDropDown: true)
        {
            MaxHeight = ComboBoxStyles.MaxDropDownHeight,
        };
        Binding<string>.Start(this, ShownText, static (node, value) => ((EditableComboBoxNode<T, TKey>)node).SetText(value));
        Effect.Start(() =>
        {
            if (_list.IsOpen)
                _list.Refresh(track: true);
        });
        this.MinWidth(64); // Source: ComboBox_themeresources.xaml, ComboBoxThemeMinWidth.
    }

    /// <summary>The text box, which has the keyboard focus.</summary>
    public TextEditorNode Field { get; }

    /// <summary>The drop-down's popup.</summary>
    public PopupNode Popup => _list.Popup;

    /// <summary>Whether the drop-down is open; tracked.</summary>
    public bool IsDropDownOpen => _list.IsOpen;

    /// <summary>The selected item, if any; tracked.</summary>
    public T? Selected => _selected();

    /// <summary>The index of the item marked in the open drop-down, or -1; tracked.</summary>
    public int HighlightedIndex => _list.HighlightedIndex;

    /// <summary>The drop-down's item rows while it is open, for tests: those in or near view, the only ones there are.</summary>
    public ReadOnlySpan<Node> ItemRows => _list.BuiltRows;

    /// <inheritdoc cref="ComboBoxNode{T, TKey}.MaxDropDownHeight"/>
    public float MaxDropDownHeight
    {
        get => _list.MaxHeight;
        set => _list.MaxHeight = value;
    }

    /// <inheritdoc/>
    public ContentSlot? HeaderContent
    {
        get => _header;
        set => Field.Header((_header = value) ?? "");
    }

    /// <inheritdoc/>
    public ContentSlot? DescriptionContent
    {
        get => _description;
        set => Field.HelpText((_description = value) ?? "");
    }

    /// <summary>
    /// The box's validation, shown below it; <see cref="Validation.None"/> for none. It is the field's
    /// (<see cref="TextEditorNode.ValidationStatus"/>).
    /// </summary>
    public Validation ValidationStatus
    {
        get => Field.ValidationStatus;
        set => Field.ValidationStatus = value;
    }

    internal DropDownItems<T, object> Items => _list.Items;

    /// <summary>Opens the drop-down, if there are items, and gives the box the keyboard focus.</summary>
    public void Open()
    {
        if (!IsEffectivelyEnabled || _list.IsOpenNow)
            return;
        _list.Refresh(track: false);
        if (Items.Count == 0)
            return;
        if (!Field.IsFocused)
            Field.Focus();
        _list.Highlight(Pending() ? _match : IndexOfSelected());
        _list.Open();
    }

    /// <summary>Closes the drop-down and takes what the box says, as <c>Enter</c> does.</summary>
    public void Close()
    {
        _list.Close();
        Commit();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size size = children[0].Measure(constraints);
        children[0].Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <inheritdoc/>
    protected override void OnUnmount() => _list.Close();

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

    /// <summary>What the box says while nothing is being typed: the selected item, else the application's own text.</summary>
    private string ShownText() => (_selected() is { } item ? Items.TextOf(item) : _customText?.Invoke()) ?? string.Empty;

    /// <summary>Whether the box says something else than what is chosen.</summary>
    private bool Pending() => !string.Equals(Field.Text, Reactive.Untracked(ShownText), StringComparison.Ordinal);

    private int IndexOfSelected() =>
        Reactive.Untracked(_selected) is { } item ? Items.IndexOf(new DropDownKey<object>(_key(item), 0)) : -1;

    private void Toggle()
    {
        if (_list.IsOpenNow)
            Close();
        else
            Open();
    }

    private void Choose(T item)
    {
        _match = -1;
        _select(item);
        SetText(Reactive.Untracked(ShownText));
        Field.SelectAll();
        Remember();
    }

    /// <summary>
    /// Takes what the box says (WinUI's <c>CommitRevertEditableSearch</c>): the item it names, or another text if the
    /// application takes those; otherwise, and if it is blank, the box says what is chosen again.
    /// </summary>
    private void Commit()
    {
        if (_committing || Field.IsComposing)
            return;
        _committing = true;
        try
        {
            string text = Field.Text;
            if (_match >= 0 || Pending())
            {
                _list.Refresh(track: false);
                bool moved = (uint)_match < (uint)Items.Count && SameText(Items.TextOf(Items[_match]), text) && Items.IsEnabled(_match);
                int index = moved ? _match : IndexOfText(text);
                if (index >= 0)
                {
                    if (index != IndexOfSelected())
                        _select(Items[index]);
                }
                else if (_submitText is not null && !string.IsNullOrWhiteSpace(text))
                {
                    _submitText(text);
                }
            }

            _match = -1;
            SetText(Reactive.Untracked(ShownText));
            if (Field.IsFocused)
                Field.SelectAll();
            Remember();
        }
        finally
        {
            _committing = false;
        }
    }

    private void Revert()
    {
        _match = -1;
        SetText(Reactive.Untracked(ShownText));
        Field.SelectAll();
        Remember();
    }

    private void SetText(string text)
    {
        if (string.Equals(Field.Text, text, StringComparison.Ordinal))
            return;
        bool setting = _setting;
        _setting = true;
        Field.Text = text;
        _setting = setting;
        Remember();
    }

    private void Remember()
    {
        _lastText = Field.Text;
        (int anchor, int caret) = Field.Selection;
        _lastSelected = Math.Abs(caret - anchor);
    }

    /// <summary>
    /// Follows the typing: the first item that starts with the text is marked, and the rest of its text is filled in,
    /// selected, so that typing on replaces it. Deleting fills nothing in, and finds only an item with exactly the text.
    /// </summary>
    private void OnEdited(TextEditorNode field)
    {
        if (_setting || field.IsComposing)
            return;
        string text = field.Text;
        if (string.Equals(text, _lastText, StringComparison.Ordinal))
        {
            Remember(); // Only the selection moved.
            return;
        }

        bool typed = text.Length > _lastText.Length - _lastSelected;
        Remember();
        _list.Refresh(track: false);
        _match = text.Length == 0 ? -1 : typed ? IndexOfPrefix(text) : IndexOfText(text);
        if (_match >= 0 && typed && field.Selection == (text.Length, text.Length))
        {
            _setting = true;
            field.Text = Items.TextOf(Items[_match]);
            field.Select(text.Length, field.Text.Length);
            _setting = false;
            Remember();
        }

        if (_list.IsOpenNow)
            _list.Highlight(_match);
    }

    private int IndexOfPrefix(string text) => Find(text, static (item, typed) => item.StartsWith(typed, StringComparison.CurrentCultureIgnoreCase));

    private int IndexOfText(string text) => Find(text, SameText);

    private int Find(string text, Func<string, string, bool> matches)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (matches(Items.TextOf(Items[i]), text) && Items.IsEnabled(i))
                return i;
        }

        return -1;
    }

    private static bool SameText(string item, string text) => string.Equals(item, text, StringComparison.CurrentCultureIgnoreCase);

    private void OnKey(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || Field.IsComposing || !IsEffectivelyEnabled)
            return;
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        NamedKey key = e.Key.Named;
        bool vertical = key is NamedKey.ArrowDown or NamedKey.ArrowUp;
        if ((key == NamedKey.F4 && mods == KeyModifiers.None) || (vertical && mods == KeyModifiers.Alt))
        {
            Toggle();
            e.Handled = true;
            return;
        }

        if (mods != KeyModifiers.None)
            return;
        bool open = _list.IsOpenNow;
        if (vertical)
        {
            if (!open)
                Open();
            else
                Move(key == NamedKey.ArrowDown ? 1 : -1);
            e.Handled = true;
        }
        else if (key == NamedKey.Enter && (open || Pending()))
        {
            Close();
            e.Handled = true;
        }
        else if (key == NamedKey.Escape && (open || Pending()))
        {
            Revert(); // First, so that closing takes nothing.
            _list.Close();
            e.Handled = true;
        }
        else if (key == NamedKey.Tab)
        {
            Close(); // And Tab goes on.
        }
    }

    /// <summary>Marks the item after or before the marked one, without wrapping, and says it in the box; it is chosen when the list closes.</summary>
    private void Move(int step)
    {
        int next = Items.Seek(_list.HighlightedIndex + step, step);
        if (next < 0)
            next = _list.HighlightedIndex >= 0 ? -1 : Items.Seek(0, 1);
        if (next < 0)
            return;
        _match = next;
        _list.Highlight(next);
        SetText(Items.TextOf(Items[next]));
        Field.SelectAll();
        Remember();
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A drop-down selection whose box can be typed in: WinUI's <c>ComboBox</c> with <c>IsEditable</c>. Typing finds the
    /// first item that starts with the text and fills in the rest; the arrow, <c>F4</c>, <c>Up</c> or <c>Down</c> opens
    /// the list below the box.
    /// </summary>
    /// <param name="selected">The selected item, or <see langword="null"/> for none; tracked.</param>
    /// <param name="select">Writes the item the user chose, from the list or by its text.</param>
    /// <param name="items">The items, as <c>For</c> takes them; tracked while the list is open.</param>
    /// <param name="key">Identifies an item (the selection is matched by key).</param>
    /// <param name="text">An item's text, shown in the list and in the box, and matched, whatever its case, with what is typed.</param>
    /// <param name="customText">What the box says while no item is selected: a text of the user's own, submitted before; tracked.</param>
    /// <param name="submitText">
    /// Takes a text that no item has: WinUI's <c>TextSubmitted</c>. It may keep it for <paramref name="customText"/>, or
    /// add an item and select it. Without it only the items can be chosen, and another text is taken back.
    /// </param>
    /// <param name="placeholder">Shown while the box is empty: a text, or one that follows state. A field draws text only, so other content shows as its name.</param>
    /// <remarks>
    /// What the box says is taken on <c>Enter</c> or <c>Tab</c>, and when it loses focus or the list closes, not while the
    /// user types or moves through the list; <c>Escape</c> takes back what was typed. A blank text chooses nothing.
    /// </remarks>
    public static EditableComboBoxNode<T, TKey> EditableComboBox<T, TKey>(Func<T?> selected, Action<T> select, Func<IEnumerable<T>> items,
        Func<T, TKey> key, Func<T, string> text, Func<string?>? customText = null, Action<string>? submitText = null, ContentSlot? placeholder = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        return new EditableComboBoxNode<T, TKey>(selected, select, items, key, text, customText, submitText, placeholder);
    }

    /// <summary>A drop-down selection of strings whose box takes any other text too, bound to the text (<see langword="null"/> for none).</summary>
    /// <param name="text">The text chosen or typed; tracked.</param>
    /// <param name="setText">Writes it, once the user has finished typing or chose an item.</param>
    /// <param name="items">The texts the list offers.</param>
    /// <param name="placeholder">Shown while the box is empty.</param>
    /// <example><c>EditableComboBox(() =&gt; Size, v =&gt; Size = v, ["10", "12", "14"])</c></example>
    public static EditableComboBoxNode<string, string> EditableComboBox(Func<string?> text, Action<string> setText, string[] items, ContentSlot? placeholder = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(setText);
        ArgumentNullException.ThrowIfNull(items);
        return EditableComboBox(() => text() is { } chosen && Array.IndexOf(items, chosen) >= 0 ? chosen : null, setText, () => items,
            static s => s, static s => s, text, setText, placeholder);
    }
}

public static partial class FluentModifiers
{
    /// <summary>Shows a validation message below the box and, with an error, turns its border red; <see cref="Validation.None"/> removes it.</summary>
    /// <param name="box">The editable drop-down selection.</param>
    /// <param name="validation">The state and its message.</param>
    [Modifier]
    public static EditableComboBoxNode<T, TKey> Validation<T, TKey>(this EditableComboBoxNode<T, TKey> box, Validation validation)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        box.ValidationStatus = validation;
        return box;
    }

    /// <summary>Shows content of your own for each item in the list; its text stays what the box says, and its accessible name.</summary>
    /// <param name="box">The editable drop-down selection.</param>
    /// <param name="template">Creates an item's content, for each row that comes into view; not tracked.</param>
    public static EditableComboBoxNode<T, TKey> ItemTemplate<T, TKey>(this EditableComboBoxNode<T, TKey> box, Func<T, Node> template)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(template);
        box.Items.ItemTemplate = template;
        return box;
    }

    /// <inheritdoc cref="ItemContainer{T, TKey}(ComboBoxNode{T, TKey}, Action{T, Node})"/>
    public static EditableComboBoxNode<T, TKey> ItemContainer<T, TKey>(this EditableComboBoxNode<T, TKey> box, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(configure);
        box.Items.ItemContainer += configure;
        return box;
    }
}
