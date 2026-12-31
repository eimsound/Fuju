using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// A list of suggestions beside a text box that keeps the keyboard: its popup, which one is highlighted, and what the
/// text box tells assistive technology. When it opens, and which keys drive it, is its owner's.
/// </summary>
internal sealed class SuggestionList<T>
{
    private readonly TextEditorNode _field;
    private readonly bool _asDropDown;
    private readonly Func<IEnumerable<T>> _suggestions;
    private readonly Action<T> _choose;
    private readonly DropDownItems<T, object> _items;
    private readonly Signal<bool> _open = new(false);
    private readonly Signal<int> _highlighted = new(-1);
    private readonly Signal<int> _version = new(0);
    private DropDownKey<object> _highlightedKey;
    private DropDownListNode<T, object>? _list; // The last one opened.
    private float _maxHeight = AutoSuggestBoxStyles.MaxDropDownHeight;

    /// <param name="field">The text box.</param>
    /// <param name="suggestions">The suggestions.</param>
    /// <param name="key">Identifies a suggestion; those with the same key are told apart by their order.</param>
    /// <param name="text">A suggestion's text.</param>
    /// <param name="choose">Takes the suggestion the user chose; the list has closed.</param>
    /// <param name="dismissed">Called when the user dismissed the list.</param>
    /// <param name="atCaret">Whether the list opens at the caret, as wide as its rows, instead of under the whole box and at least as wide.</param>
    /// <param name="asDropDown">Whether it opens as a combo box's list does: against the box, growing from it, and shrinking back.</param>
    public SuggestionList(TextEditorNode field, Func<IEnumerable<T>> suggestions, Func<T, object> key, Func<T, string> text,
        Action<T> choose, Action? dismissed = null, bool atCaret = false, bool asDropDown = false)
    {
        _field = field;
        _asDropDown = asDropDown;
        _suggestions = suggestions;
        _choose = choose;
        _items = new DropDownItems<T, object>(key, text);
        PopupPresenter look = AppTheme.Design.Popups;
        Popup = UI.ShowPopup(() => _open.Value, Build, new PopupOptions
        {
            Direction = PopupDirection.Below,
            Align = PopupAlign.Start,
            Gap = asDropDown ? 0 : look.TargetGap,
            Margin = look.ShadowMargin,
            Anchor = field,
            AnchorRect = atCaret ? () => field.CaretBoundsInWindow : null,
            MatchesAnchorWidth = !atCaret,
            TakesKeyboard = false,
            Dismissed = () =>
            {
                Close();
                dismissed?.Invoke();
            },
            Adjustments = atCaret ? PopupAdjustments.All : PopupAdjustments.Slide | PopupAdjustments.Shrink,
            Backdrop = look.FlyoutBackdrop,
        });
        field.AttachFragment(Popup); // On the node that describes it, so that the field is described again when its list opens.
    }

    public PopupNode Popup { get; }

    public DropDownItems<T, object> Items => _items;

    /// <summary>Tracked.</summary>
    public bool IsOpen => _open.Value;

    /// <summary>Whether it is open, not tracked.</summary>
    public bool IsOpenNow => _open.Peek();

    /// <summary>The highlighted suggestion's index, or -1; tracked. It follows its suggestion when the others change.</summary>
    public int HighlightedIndex => _highlighted.Value;

    public float MaxHeight
    {
        get => _maxHeight;
        set => _maxHeight = DropDownListStyles.CheckedMaxHeight(value);
    }

    public ReadOnlySpan<Node> BuiltRows => View is { } list ? list.BuiltRows() : default;

    private DropDownListNode<T, object>? View => _list is { IsMounted: true } list ? list : null;

    public void Open() => _open.Value = true;

    public void Close()
    {
        _open.Value = false;
        Highlight(-1);
    }

    /// <summary>Reads the suggestions again; whether they changed. The rows of those that stay are kept, and so is the highlight on one of them.</summary>
    public bool Refresh(bool track)
    {
        bool changed = _items.Load(track ? _suggestions() : Reactive.Untracked(_suggestions));
        if (!changed)
            return false;
        if (_highlighted.Peek() >= 0)
            _highlighted.Value = _items.IndexOf(_highlightedKey);
        _version.Value = _version.Peek() + 1;
        return true;
    }

    public void Highlight(int index)
    {
        if (index >= 0)
        {
            _highlightedKey = _items.KeyAt(index);
            View?.Reveal(index);
        }

        _highlighted.Value = index;
    }

    /// <summary>Highlights the next suggestion that can be chosen, or the one before, around the ends; from none, the first or the last.</summary>
    public void MoveHighlight(bool down)
    {
        int current = _highlighted.Peek();
        int next = down
            ? _items.Seek(current + 1, 1)
            : current < 0 ? -1 : _items.Seek(current - 1, -1);
        if (next < 0)
            next = down ? _items.Seek(0, 1) : _items.Seek(_items.Count - 1, -1);
        Highlight(next);
    }

    /// <summary>Shows the first suggestion, for a list of others than before.</summary>
    public void ScrollToStart() => View?.ScrollToStart();

    /// <summary>Chooses the highlighted suggestion; whether there was one in an open list.</summary>
    public bool ChooseHighlighted()
    {
        int index = _highlighted.Peek();
        if (!_open.Peek() || (uint)index >= (uint)_items.Count || !_items.IsEnabled(index))
            return false;
        Choose(index);
        return true;
    }

    /// <summary>What the text box says of its list: whether it is open, which popup it is and which option is highlighted.</summary>
    public void Describe(SemanticsBuilder semantics)
    {
        bool open = IsOpen;
        semantics.Expanded(open).HasPopup(PopupKind.ListBox)
            .Actions(open ? SemanticActions.Collapse : SemanticActions.Expand);
        if (!open)
            return;
        if (Popup.Popup is { IsClosed: false, Root: { } root })
            semantics.Controls(root);
        if (View?.RowAt(HighlightedIndex) is { } row)
            semantics.ActiveDescendant(row);
    }

    private void Choose(int index)
    {
        T item = _items[index];
        Close();
        _choose(item);
    }

    private DropDownListNode<T, object> Build()
    {
        _list = new DropDownListNode<T, object>(_items, () => _ = _version.Value, IsHighlighted, Choose, null, _maxHeight);
        _list.Reveal(_highlighted.Peek());
        if (!_asDropDown)
            return _list;
        _list.SplitFrom(() =>
        {
            Rect frame = _field.FrameArea;
            return _field.PointToWindow(new Point(0, frame.Y + (frame.Height / 2))).Y - Popup.Placement.Y;
        }, _open);
        return _list.Exit(static s => s.Opacity(0)).ExitTiming(StyleProperties.Opacity, ComboBoxStyles.CloseFade, ComboBoxStyles.CloseFadeDelay);
    }

    private bool IsHighlighted(DropDownKey<object> key) => _highlighted.Value >= 0 && _highlightedKey.Equals(key);
}

/// <summary>
/// The suggestions attached to a text box with <see cref="FluentModifiers.Suggestions{T}"/>: whether they show, and
/// which one is highlighted.
/// </summary>
/// <typeparam name="T">The suggestion type.</typeparam>
/// <remarks>
/// Accessibility: the text box keeps its role and gains ExpandCollapse, a list box popup, and while it is open its
/// "controls" relation to the list and the highlighted option as active descendant.
/// </remarks>
public sealed class SuggestionsBehaviour<T> : ISemanticBehaviour
{
    private readonly SuggestionList<T> _list;
    private readonly Action<T> _choose;
    private readonly Signal<bool> _focused = new(false);
    private string _text;
    private bool _dismissed;
    private bool _choosing;

    internal SuggestionsBehaviour(TextEditorNode field, Func<IEnumerable<T>> suggestions, Func<T, object> key, Func<T, string> itemText,
        Action<T> choose, bool atCaret, Func<T, Node>? itemTemplate, Action<T, Node>? itemContainer)
    {
        Field = field;
        _choose = choose;
        _text = field.Text;
        _list = new SuggestionList<T>(field, suggestions, key, itemText, Choose, () => _dismissed = true, atCaret);
        _list.Items.ItemTemplate = itemTemplate;
        _list.Items.ItemContainer = itemContainer;
        _list.Popup.Behaviour = this;
        field.OnFocusChanged(focused => _focused.Value = focused);
        field.OnEditStateChanged(OnEdited);
        field.OnControlKeyDown(OnKey, first: true); // Before the editor takes the arrows and Enter.
        field.AddSemanticBehaviour(this);
        Effect.Start(() =>
        {
            if (_list.Refresh(track: true))
                _dismissed = false; // Other suggestions than those dismissed or chosen from.
            Update(_focused.Value);
        });
    }

    /// <summary>The text box.</summary>
    public TextEditorNode Field { get; }

    /// <summary>The popup the suggestions show in.</summary>
    public PopupNode Popup => _list.Popup;

    /// <summary>Whether the suggestions show; tracked.</summary>
    public bool IsOpen => _list.IsOpen;

    /// <summary>The index of the highlighted suggestion, or -1 while none show; tracked.</summary>
    public int HighlightedIndex => _list.HighlightedIndex;

    /// <summary>The suggestions attached to a text box, if any are of this type.</summary>
    public static SuggestionsBehaviour<T>? Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        for (Node? n = node.AttachedFragment; n is not null; n = n.AttachedFragment)
        {
            if (n is PopupNode { Behaviour: SuggestionsBehaviour<T> found })
                return found;
        }

        return null;
    }

    /// <summary>Hides the suggestions until they or the text change, as <c>Escape</c> does.</summary>
    public void Dismiss()
    {
        _dismissed = true;
        _list.Close();
    }

    void ISemanticBehaviour.Describe(SemanticsBuilder semantics) => _list.Describe(semantics);

    bool ISemanticBehaviour.Perform(Node node, in SemanticActionRequest request)
    {
        switch (request.Action)
        {
            case SemanticAction.Expand:
                _dismissed = false;
                Update(_focused.Peek());
                return true;
            case SemanticAction.Collapse:
                Dismiss();
                return true;
            default:
                return false;
        }
    }

    private void OnEdited(TextEditorNode field)
    {
        string text = field.Text;
        if (!_choosing && !string.Equals(text, _text, StringComparison.Ordinal))
            _dismissed = false;
        _text = text;
        Update(_focused.Peek());
    }

    /// <summary>Shows the list while there is something to suggest to the user typing here, always with one highlighted, which Enter takes.</summary>
    private void Update(bool focused)
    {
        if (!focused || _dismissed || _choosing || _list.Items.Count == 0 || Field.IsComposing || !Field.IsEffectivelyEnabled)
        {
            if (_list.IsOpenNow)
                _list.Close();
            return;
        }

        _list.Open();
        if (Reactive.Untracked(() => _list.HighlightedIndex) < 0)
            _list.Highlight(_list.Items.Seek(0, 1));
    }

    private void Choose(T item)
    {
        _dismissed = true;
        _choosing = true;
        try
        {
            _choose(item);
        }
        finally
        {
            _choosing = false;
        }
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Kind != KeyEventKind.Down || e.Handled || !_list.IsOpenNow || Field.IsComposing ||
            (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift)) != KeyModifiers.None)
            return;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowDown:
                _list.MoveHighlight(down: true);
                break;
            case NamedKey.ArrowUp:
                _list.MoveHighlight(down: false);
                break;
            case NamedKey.Enter when _list.ChooseHighlighted():
                break;
            case NamedKey.Escape:
                Dismiss();
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Shows suggestions beside a text box while there are any and it has focus: people after an <c>@</c>, commands after
    /// a <c>/</c>, completions of a word. The text box keeps the keyboard: the up and down arrows move the highlight,
    /// which starts on the first suggestion, <c>Enter</c> or a click chooses, <c>Escape</c> hides the list until the
    /// text or the suggestions change.
    /// </summary>
    /// <typeparam name="T">The suggestion type.</typeparam>
    /// <param name="field">The text box: a <c>TextField</c> or a <c>TextArea</c>, over text or a document.</param>
    /// <param name="suggestions">What to suggest now, and nothing while there is nothing to complete; tracked.</param>
    /// <param name="key">Identifies a suggestion: the highlight and the rows of those that stay are kept when the others change.</param>
    /// <param name="itemText">A suggestion's text, and its accessible name when a template shows it.</param>
    /// <param name="choose">Called with the suggestion the user chose, to put it into the text; the list has closed.</param>
    /// <param name="atCaret">Whether the list opens at the caret instead of under the whole text box, as wide as it at least.</param>
    /// <param name="itemTemplate">Creates what a suggestion's row shows instead of its text, for each row that comes into view; not tracked.</param>
    /// <param name="itemContainer">
    /// Changes a suggestion's row after the control's own modifiers, not tracked: <c>.Enabled(...)</c>, a test identifier. The
    /// arrows pass over a disabled row. It is also called with a row that is never shown, to learn whether a suggestion out
    /// of view is enabled.
    /// </param>
    /// <remarks>
    /// The list looks like an <see cref="FluentUI.AutoSuggestBox{T}"/>'s, which is the control for a search box: there
    /// <c>Enter</c> submits the text unless the user has moved to a suggestion. <see cref="SuggestionsBehaviour{T}.Of"/>
    /// returns what is attached.
    /// </remarks>
    /// <example><c>TextArea(draft).Suggestions(() =&gt; Matches, p =&gt; p.Id, p =&gt; p.Name, Mention, atCaret: true)</c></example>
    public static TextEditorNode Suggestions<T>(this TextEditorNode field, Func<IEnumerable<T>> suggestions, Func<T, object> key,
        Func<T, string> itemText, Action<T> choose, bool atCaret = false,
        Func<T, Node>? itemTemplate = null, Action<T, Node>? itemContainer = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(itemText);
        ArgumentNullException.ThrowIfNull(choose);
        _ = new SuggestionsBehaviour<T>(field, suggestions, key, itemText, choose, atCaret, itemTemplate, itemContainer);
        return field;
    }
}
