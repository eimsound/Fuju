using Fuju.Platform;

namespace Fuju.Input;

/// <summary>Whether a node takes focus.</summary>
internal enum Focusability : byte
{
    /// <summary>Focusable if it is clickable or takes text.</summary>
    Default,
    Focusable,
    NotFocusable,
}

/// <summary>How a node groups focus traversal; see <c>.FocusScope()</c>.</summary>
internal enum FocusScopeKind : byte
{
    None,

    /// <summary>The scope is one stop in its parent's order; its contents are ordered among themselves.</summary>
    Group,

    /// <summary>A group that <c>Tab</c> does not leave, such as a dialog's.</summary>
    Contain,
}

/// <summary>
/// A node's keyboard, scroll, focus and cursor behaviour. Hangs off <see cref="Interaction"/> and is
/// allocated on first use, so nodes without it pay one null field.
/// </summary>
internal sealed class NodeInput
{
    public Focusability Focusability;
    public FocusScopeKind Scope;
    public bool HasCursor;

    /// <summary>Whether <see cref="Cursor"/> came from the style a tracked <c>.Style(() =&gt; ...)</c> picked, which the node's own cursor replaces.</summary>
    public bool VariantCursor;
    public CursorShape Cursor;

    /// <summary>
    /// Where <see cref="Cursor"/> applies, when not everywhere over the node: a selection area shows the text cursor only
    /// over the text it selects. Elsewhere the cursor of the node's ancestors applies.
    /// </summary>
    public CursorCondition? CursorCondition;
    public int FocusOrder;

    /// <summary>Focusable, but not a stop of <c>Tab</c> unless it has focus already (see <c>.TabStop(false)</c>).</summary>
    public bool SkipsTab;

    /// <summary>Whether <see cref="SkipsTab"/> was set by <c>.TabStop(...)</c>, which a control's default then leaves alone.</summary>
    public bool TabStopSet;

    /// <summary>Decides each time <c>Tab</c> is pressed whether it stops at the node, beside <see cref="SkipsTab"/>; a <see cref="FocusGroup"/>'s.</summary>
    public TabStopRule? TabStopRule;

    /// <summary>Whether <c>Tab</c> passes over the node, which is focusable, while it does not have focus.</summary>
    public bool IsPassedByTab => SkipsTab || TabStopRule is { IsTabStop: false };

    /// <summary>The application's key handlers (<c>.OnKeyDown(...)</c>): they run before <see cref="BehaviorKeyDown"/>.</summary>
    public Action<KeyEventArgs>? KeyDown;

    /// <summary>The application's key-release handlers (<c>.OnKeyUp(...)</c>).</summary>
    public Action<KeyEventArgs>? KeyUp;

    /// <summary>
    /// The node's own key behaviour, that of the control it is (a text box's editing keys, a slider's arrows, a scroller's
    /// paging): it runs only if the application's handlers on the node left the press unhandled. Each behaviour returns at
    /// once if the press is already handled, since several may share the node.
    /// </summary>
    public Action<KeyEventArgs>? BehaviorKeyDown;

    /// <summary>The node's own key-release behaviour, after <see cref="KeyUp"/>.</summary>
    public Action<KeyEventArgs>? BehaviorKeyUp;
    public Action<ScrollEventArgs>? Scroll;

    /// <summary>The application's handlers for a control's steps, which take them from its setter; see <c>.OnStep(...)</c>.</summary>
    public Action<double>? Step;
    public List<NestedScrollConnection>? NestedScroll;
    public Action<bool>? FocusChanged;

    /// <summary>The pointer came over the node or left it; see <c>.OnHoverChanged(...)</c>.</summary>
    public Action<bool>? HoverChanged;

    /// <summary>Context requests that reach the node; see <c>.OnContextRequested(...)</c>.</summary>
    public Action<ContextRequestedEventArgs>? ContextRequested;

    /// <summary>The first handler for pastes made in the node or its descendants; see <c>.OnPaste(...)</c>.</summary>
    public PasteHandler? Paste;

    /// <summary>
    /// For a node that keeps the focus for its items (a list): the node the menu key asks for a context menu instead, the
    /// current item's; <see langword="null"/> from it for the node itself.
    /// </summary>
    public Func<Node?>? KeyboardContextTarget;

    /// <summary>Pointer presses that reach the node; see <c>.OnPointerPressed(...)</c>.</summary>
    public Action<PointerEventArgs>? PointerPressed;

    /// <summary>Pointer releases that reach the node; see <c>.OnPointerReleased(...)</c>.</summary>
    public Action<PointerEventArgs>? PointerReleased;

    /// <summary>Pointer moves that reach the node; see <c>.OnPointerMoved(...)</c>.</summary>
    public Action<PointerEventArgs>? PointerMoved;

    /// <summary>Pointers the system took away over the node; see <c>.OnPointerCanceled(...)</c>.</summary>
    public Action<PointerEventArgs>? PointerCanceled;

    /// <summary>Pinches the node takes; see <c>.OnPinch(...)</c>.</summary>
    public Action<PinchEventArgs>? Pinch;

    /// <summary>Double clicks on the node; see <c>.OnDoubleClick(...)</c>.</summary>
    public Action? DoubleClick;

    /// <summary>
    /// The window gained or lost the focus while this node is the focused one. The node keeps its focus; only
    /// whether it is shown as focused changes (a text field stops and restarts its caret).
    /// </summary>
    public Action<bool>? WindowFocusChanged;

    /// <summary>The node's shortcuts in the order they were added.</summary>
    public Shortcut? FirstShortcut;
    public Shortcut? LastShortcut;

    public static NodeInput Of(Node node)
    {
        Interaction interaction = node.Interaction;
        return interaction.Input ??= new NodeInput();
    }

    /// <summary>Adds a control's own key behaviour to a node; a later one runs only if the earlier ones left the press unhandled.</summary>
    public static void AddBehaviorKeyDown(Node node, Action<KeyEventArgs> behavior)
    {
        NodeInput input = Of(node);
        if (input.BehaviorKeyDown is not { } earlier)
        {
            input.BehaviorKeyDown = behavior;
            return;
        }

        input.BehaviorKeyDown = e =>
        {
            earlier(e);
            if (!e.Handled)
                behavior(e);
        };
    }

    /// <summary>Adds a control's own key-release behaviour to a node, as <see cref="AddBehaviorKeyDown"/> does for presses.</summary>
    public static void AddBehaviorKeyUp(Node node, Action<KeyEventArgs> behavior)
    {
        NodeInput input = Of(node);
        if (input.BehaviorKeyUp is not { } earlier)
        {
            input.BehaviorKeyUp = behavior;
            return;
        }

        input.BehaviorKeyUp = e =>
        {
            earlier(e);
            if (!e.Handled)
                behavior(e);
        };
    }

    public void AddShortcut(KeyChord chord, Action action) => AddShortcut(new ChordShortcut(chord, action));

    public void AddShortcut(Shortcut shortcut)
    {
        if (LastShortcut is null)
            FirstShortcut = shortcut;
        else
            LastShortcut.Next = shortcut;
        LastShortcut = shortcut;
    }
}

/// <summary>Decides whether <c>Tab</c> stops at a node; see <see cref="NodeInput.TabStopRule"/>.</summary>
internal abstract class TabStopRule
{
    /// <summary>Whether <c>Tab</c> stops at the node now.</summary>
    public abstract bool IsTabStop { get; }
}

/// <summary>Decides whether a node's cursor applies over the node the pointer is on; see <see cref="NodeInput.CursorCondition"/>.</summary>
internal abstract class CursorCondition
{
    /// <summary>Whether <paramref name="owner"/>'s cursor applies over <paramref name="source"/>, a node inside it.</summary>
    public abstract bool Applies(Node source, Node owner);
}

/// <summary>What a node does for key chords pressed in its window; see <see cref="InputModifiers.Shortcut{T}(T, KeyChord, Action)"/>.</summary>
internal abstract class Shortcut
{
    public Shortcut? Next;

    /// <summary>What to do for a key press, or null when it is none of this one's.</summary>
    /// <param name="keyEvent">The key press.</param>
    /// <param name="primary">What <see cref="KeyModifiers.Primary"/> stands for.</param>
    /// <param name="typing">Whether a text box has focus and the key is a character.</param>
    internal abstract Action? Match(in KeyEvent keyEvent, KeyModifiers primary, bool typing);

    /// <summary>
    /// Whether a chord is pressed. While a text box has focus, a character key without Control or Meta (Alt or Option with
    /// a letter types a character on several systems) is the text box's even when it left the press unhandled; a named key
    /// it did not use (Escape, a function key, Enter in a single-line field) is not, and reaches the shortcuts.
    /// </summary>
    private protected static bool Applies(KeyChord chord, in KeyEvent keyEvent, KeyModifiers primary, bool typing) =>
        (!typing || (chord.Resolve(primary) & (KeyModifiers.Control | KeyModifiers.Meta)) != 0) && chord.Matches(keyEvent, primary);
}

/// <summary>One chord registered on a node.</summary>
internal sealed class ChordShortcut(KeyChord chord, Action action) : Shortcut
{
    internal override Action? Match(in KeyEvent keyEvent, KeyModifiers primary, bool typing) => Applies(chord, keyEvent, primary, typing) ? action : null;
}
