using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Chained modifiers for focus, the keyboard, scrolling and the cursor: each changes the node it is
/// called on and returns it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Focus.</b> At most one node has focus. A node can take it when it is mounted, focusable,
/// visible and enabled (ancestors included). Focus arrives by a primary press (the nearest focusable
/// node at or above the one pressed; pressing anything else clears focus), by <c>Tab</c> and
/// <c>Shift</c>+<c>Tab</c>, or by <see cref="Node.Focus()"/>. Focus that arrives by keyboard is
/// <i>visible</i> and shows the <c>FocusVisible</c> style; focus from a press is not; programmatic
/// focus is visible if the keyboard was used last. Both focus styles show only while the window
/// itself has keyboard focus.
/// </para>
/// <para>
/// <b>Restoration.</b> When the focused node is removed, hidden or disabled, focus moves to its nearest
/// ancestor that can take it; failing that, to the most recently focused node that still can (so
/// closing a dialog returns focus to what had it before); failing that, nothing has focus.
/// </para>
/// <para>
/// <b>Traversal order.</b> Focusable nodes in tree order, within each focus scope stably sorted by
/// their focus order. A nested scope is one stop in its parent's order, at its own position and
/// order, and its contents follow it as a block. <c>Tab</c> wraps at the end. Inside a containing scope
/// it wraps within the scope instead.
/// </para>
/// <para>
/// <b>Key presses</b> go to the focused node and bubble to the root. At each node, in turn: the
/// application's key handlers (<see cref="OnKeyDown{T}"/>, in the order they were added); then, if they
/// left the press unhandled, the node's own behaviour as a control (a text box's editing keys, a slider's
/// or a radio group's arrows, a list's, a tab strip's or a scroller's navigation, a dialog's
/// <c>Escape</c>); for the focused node itself, the clickable behaviour (<c>Enter</c> clicks on press,
/// <c>Space</c> on release, and the node shows as pressed while the key is held); its shortcuts. So an
/// application's handler on a control always sees a press before the control does, and can take it (turn
/// <c>Enter</c> in a text area into "send"). A key that types a character (a character key without
/// <c>Control</c>, <c>Alt</c> or <c>Meta</c>) sent to a node that takes text stops after that node,
/// unhandled, so that the platform turns it into text and no container scrolls on <c>Space</c>. Then
/// every other shortcut in the window, front-most first in hit-testing order (later siblings and
/// children before their parents), limited to the containing scope that holds focus, if any. Then
/// <c>Tab</c> moves focus. Shortcuts on hidden or disabled nodes are inactive, and so are all shortcuts
/// while the window lacks keyboard focus. While a text-taking node has focus, a character key with neither
/// <c>Control</c> nor <c>Meta</c> matches no shortcut (with <c>Alt</c> or <c>Option</c> it may type a character); a
/// named key the text box left unhandled (<c>Escape</c>, a function key, <c>Enter</c> in a single-line field) does
/// match, so an <c>Escape</c> shortcut closes a panel while its search field has focus.
/// </para>
/// <para>
/// <b>Scrolling</b> goes to the deepest node under the pointer and bubbles until handled, skipping
/// disabled nodes. <b>The cursor</b> is that of the nearest enabled node at or above the node under the
/// pointer (or the node that captured it) that sets one, else the arrow. <b>Typed text</b> and input
/// method compositions go to the focused node if it implements <see cref="ITextInputTarget"/>.
/// </para>
/// <para>
/// Handlers receive one reused event object per window, and routing allocates nothing per event.
/// </para>
/// </remarks>
public static partial class InputModifiers
{
    // ---- Focus ----

    /// <summary>
    /// Lets the node take focus, or stops it from doing so. Clickable nodes and nodes that take text are
    /// focusable without this; <c>.Focusable(false)</c> takes them out of focus and <c>Tab</c> order.
    /// </summary>
    public static T Focusable<T>(this T node, bool focusable = true)
        where T : Node
    {
        NodeInput.Of(node).Focusability = focusable ? Focusability.Focusable : Focusability.NotFocusable;
        return node;
    }

    /// <summary>
    /// Places the node in <c>Tab</c> order among the other stops of its focus scope: stops are sorted
    /// by this value, and those with the same value (zero by default) keep their tree order.
    /// </summary>
    public static T FocusOrder<T>(this T node, int order)
        where T : Node
    {
        NodeInput.Of(node).FocusOrder = order;
        return node;
    }

    /// <summary>
    /// Makes the node a focus scope: the focusable nodes inside it are ordered among themselves, and the
    /// scope is one stop in its parent's order, so its contents are visited together.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="contain">
    /// Keeps <c>Tab</c> inside the scope once focus is in it, wrapping at its ends, and limits
    /// window-wide shortcuts to those inside it, as a modal dialog needs.
    /// </param>
    public static T FocusScope<T>(this T node, bool contain = false)
        where T : Node
    {
        NodeInput.Of(node).Scope = contain ? FocusScopeKind.Contain : FocusScopeKind.Group;
        return node;
    }

    /// <summary>Calls a handler when the node gains (<see langword="true"/>) or loses focus.</summary>
    public static T OnFocusChanged<T>(this T node, Action<bool> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput input = NodeInput.Of(node);
        input.FocusChanged += handler;
        return node;
    }

    /// <summary>Stops calling a handler that <see cref="OnFocusChanged{T}"/> added.</summary>
    public static T RemoveFocusChanged<T>(this T node, Action<bool> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (node.InteractionState?.Input is { } input)
            input.FocusChanged -= handler;
        return node;
    }

    /// <summary>
    /// Calls a handler when the pointer comes over the node or a descendant (<see langword="true"/>) and when it leaves
    /// them (<see langword="false"/>), also because the node goes from the window under it. Moving among the node's
    /// descendants calls nothing.
    /// </summary>
    /// <remarks>
    /// This is the state that the style's <c>Hover</c> layer and <see cref="Node.IsHovered"/> show: a look that only
    /// changes under the pointer needs the layer alone. Each node above a hovered one is hovered too, and a node hidden
    /// behind another at the pointer is not. A finger hovers nothing. Do not put there what
    /// people using the keyboard or a touch screen could not reach another way.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="handler">What to call.</param>
    /// <example><c>Row(...).OnHoverChanged(over =&gt; Hovered = over ? item : null)</c></example>
    public static T OnHoverChanged<T>(this T node, Action<bool> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput.Of(node).HoverChanged += handler;
        return node;
    }

    /// <summary>Stops calling a handler that <see cref="OnHoverChanged{T}"/> added.</summary>
    public static T RemoveHoverChanged<T>(this T node, Action<bool> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (node.InteractionState?.Input is { } input)
            input.HoverChanged -= handler;
        return node;
    }

    // ---- Keyboard ----

    /// <summary>
    /// Adds a control's own handling of key presses to the node: what a control does with a key (a list's arrows, a text
    /// box's editing). It runs after the application's <see cref="OnKeyDown{T}"/> handlers on the node left the press
    /// unhandled, so an application can always take a key from a control. Several run in the order they were added, each
    /// only if the ones before left the press unhandled; <paramref name="first"/> puts this one before them, as a control
    /// built around another (a number box around a text box) takes the arrows before the inner control does.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="handler">The handling; it sets <see cref="KeyEventArgs.Handled"/> for a key it used.</param>
    /// <param name="first">Whether it runs before the control handling the node already has.</param>
    public static T OnControlKeyDown<T>(this T node, Action<KeyEventArgs> handler, bool first = false)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (!first)
        {
            NodeInput.AddBehaviorKeyDown(node, handler);
            return node;
        }

        NodeInput input = NodeInput.Of(node);
        Action<KeyEventArgs>? later = input.BehaviorKeyDown;
        input.BehaviorKeyDown = later is null ? handler : e =>
        {
            handler(e);
            if (!e.Handled)
                later(e);
        };
        return node;
    }

    /// <summary>
    /// Calls a handler for key presses (and repeats) that reach the node: those sent to it while it has
    /// focus and those bubbling up from a focused descendant. Set <see cref="KeyEventArgs.Handled"/> to
    /// stop the press. Handlers added to one node run in the order they were added, and before the node's
    /// own behaviour as a control: on a text area, a handler that takes <c>Enter</c> runs before the line
    /// break is inserted.
    /// </summary>
    /// <example><c>TextArea(() => Draft, v => Draft = v).OnKeyDown(e => { if (e.Key == Key.Enter &amp;&amp; e.Modifiers == KeyModifiers.None) { Send(); e.Handled = true; } })</c></example>
    public static T OnKeyDown<T>(this T node, Action<KeyEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput input = NodeInput.Of(node);
        input.KeyDown += handler;
        return node;
    }

    /// <summary>Calls a handler for key releases that reach the node, as <see cref="OnKeyDown{T}"/> does for presses.</summary>
    public static T OnKeyUp<T>(this T node, Action<KeyEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput input = NodeInput.Of(node);
        input.KeyUp += handler;
        return node;
    }

    /// <summary>
    /// Calls an action when a key chord is pressed anywhere in the node's window while the window has
    /// keyboard focus and the node is mounted, visible and enabled. The registration lives as long as
    /// the node: it ends when the node leaves the tree.
    /// </summary>
    /// <remarks>
    /// When several shortcuts share a chord, the one nearest the focused node (on its path to the root)
    /// wins; otherwise the front-most, in the order hit testing uses. Inside a containing focus scope
    /// only the shortcuts within it are active. Write <c>Command</c>-or-<c>Control</c> as
    /// <see cref="KeyModifiers.Primary"/>.
    /// </remarks>
    public static T Shortcut<T>(this T node, KeyChord chord, Action action)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(action);
        NodeInput.Of(node).AddShortcut(chord, action);
        return node;
    }

    // ---- Pasting ----

    /// <summary>
    /// Calls a handler when the user pastes while the node or a descendant has focus: with the paste key, the system's
    /// Edit menu, a text box's own menu or an on-screen keyboard. The handler runs before a text box takes the text; set
    /// <see cref="PasteEventArgs.Handled"/> to take the paste over. On the root of a page it hears of every text box's
    /// pastes in it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The paste goes to the focused node and bubbles to the root, as a key press does. A node that takes no text hears of
    /// pastes too, when it is focusable. The clipboard's content is read from <see cref="PasteEventArgs.Clipboard"/>.
    /// <c>TextEditorNode.Paste()</c> is a paste as well.
    /// </para>
    /// <para>
    /// <paramref name="kinds"/> says what the handler takes. It is not called when the system knows that the clipboard has
    /// none of it, and a text box's menu offers Paste when the clipboard has some of it: a message box that takes images
    /// offers it for a copied picture. Some systems, browsers among them, do not say what the clipboard has before it is
    /// read, so a handler checks what it got.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// TextArea(() =&gt; Draft, v =&gt; Draft = v).OnPaste(async e =&gt;
    /// {
    ///     e.Handled = true; // Before the first await.
    ///     if (await e.Clipboard.GetImageAsync() is { } png)
    ///         Attach(png);
    ///     else
    ///         e.Continue(); // Text: the text box's own paste.
    /// }, PasteKinds.Image)
    /// </code>
    /// </example>
    /// <param name="node">The node.</param>
    /// <param name="handler">What to do with a paste. Several run in the order they were added, until one takes it.</param>
    /// <param name="kinds">What the handler takes.</param>
    public static T OnPaste<T>(this T node, Action<PasteEventArgs> handler, PasteKinds kinds = PasteKinds.Text)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PasteRequests.Install();
        NodeInput input = NodeInput.Of(node);
        var added = new PasteHandler(handler, kinds);
        if (input.Paste is not { } last)
        {
            input.Paste = added;
            return node;
        }

        while (last.Next is { } next)
            last = next;
        last.Next = added;
        return node;
    }

    /// <summary>
    /// Pastes in a node as the user's own command does, for a control that takes text and has a Paste command of its own
    /// (a menu item, a button): the handlers of <see cref="OnPaste{T}"/> on the node and its ancestors hear of it first,
    /// and <paramref name="paste"/> runs if none took it. A paste that arrives through
    /// <see cref="ITextInputTarget.OnTextCommand"/> has been to the handlers already.
    /// </summary>
    /// <param name="node">The node that pastes.</param>
    /// <param name="paste">The control's own paste; returns whether it pasted or began to.</param>
    /// <returns>Whether the paste was taken, by a handler or the control.</returns>
    public static bool RequestPaste(this Node node, Func<bool> paste)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(paste);
        return PasteRouting.Installed is { } routing && node.Host is { } host ? routing.Paste(host, node, paste) : paste();
    }

    /// <summary>
    /// Whether a paste in a node may find something: text on the clipboard, or what a handler of <see cref="OnPaste{T}"/>
    /// on the node or its ancestors takes. For a control's own Paste command, to offer it only then. It never reads the
    /// clipboard's content and is not tracked: read it when a menu opens.
    /// </summary>
    /// <param name="node">The node that would paste.</param>
    public static bool MayPaste(this Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Host?.Clipboard is { } clipboard &&
            (clipboard.HasText != false || PasteRouting.Installed?.Takes(node, clipboard) == true);
    }

    // ---- Context menus ----

    /// <summary>
    /// Calls a handler when the user asks for a context menu on the node or a descendant: presses the secondary button
    /// over it (on release on Windows, on press elsewhere; <c>Control</c>-click on Apple systems), holds a touch on it
    /// still for half a second, or presses the menu key or <c>Shift</c>+<c>F10</c> while it or a descendant has focus.
    /// The request goes to the deepest node concerned and bubbles to its ancestors until a handler sets
    /// <see cref="ContextRequestedEventArgs.Handled"/>; disabled nodes are skipped. <c>.ContextMenu(...)</c> is built on it.
    /// </summary>
    /// <remarks>
    /// A long press that a handler took cancels the touch's press, so it clicks nothing when it lifts; so does a
    /// <c>Control</c>-click. The first use of this modifier installs the routing; an application that never calls it
    /// carries none of its code.
    /// </remarks>
    public static T OnContextRequested<T>(this T node, Action<ContextRequestedEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        ContextRequests.Install();
        NodeInput input = NodeInput.Of(node);
        input.ContextRequested += handler;
        return node;
    }

    // ---- Scrolling ----

    /// <summary>
    /// Calls a handler for wheel and trackpad scrolling over the node or its descendants. Scrolling goes
    /// to the deepest node under the pointer and bubbles to its ancestors until a handler sets
    /// <see cref="ScrollEventArgs.Handled"/>. Disabled nodes are skipped.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="first">
    /// Whether it runs before the handlers the node has, which then run only if it left the scroll unhandled: for a control
    /// built around another (a number box steps with the wheel before its text box scrolls).
    /// </param>
    public static T OnScroll<T>(this T node, Action<ScrollEventArgs> handler, bool first = false)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput input = NodeInput.Of(node);
        if (!first || input.Scroll is not { } later)
        {
            input.Scroll += handler;
            return node;
        }

        input.Scroll = e =>
        {
            handler(e);
            if (!e.Handled)
                later(e);
        };
        return node;
    }

    /// <summary>
    /// Lets a connection share direct pans and their flings with a <see cref="Scroller"/> at or below this node.
    /// Connections on the same node nest in registration order, the first outermost. Wheel and trackpad
    /// input continues to use <see cref="OnScroll{T}"/>. Keys and programmatic moves do not enter this chain.
    /// </summary>
    public static T NestedScroll<T>(this T node, NestedScrollConnection connection)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(connection);
        (NodeInput.Of(node).NestedScroll ??= []).Add(connection);
        return node;
    }

    // ---- Cursor ----

    /// <summary>
    /// Sets the cursor shown while the pointer is over the node or a descendant that sets none.
    /// Disabled nodes' cursors are ignored, so the nearest enabled ancestor's applies.
    /// </summary>
    public static T Cursor<T>(this T node, CursorShape cursor)
        where T : Node
    {
        SetCursor(node, cursor);
        return node;
    }

    /// <summary>Binds the cursor shown over the node to a tracked function.</summary>
    /// <remarks>
    /// A delegate that returns an enum makes a Native AOT application keep <see cref="Enum"/>'s formatting and
    /// reflection, because ILC keeps every delegate's <c>Invoke</c> invocable through reflection, which boxes the
    /// result. Where the cursor only switches between two shapes, the overload that takes a condition costs nothing.
    /// </remarks>
#pragma warning disable FUJU0205 // A public form for cursors that switch between more than two shapes; its cost is in the remarks.
    public static T Cursor<T>(this T node, Func<CursorShape> cursor)
        where T : Node
    {
        Binding<CursorShape>.Start(node, cursor, static (n, v) => SetCursor((Node)n, v));
        return node;
    }
#pragma warning restore FUJU0205

    /// <summary>
    /// Shows <paramref name="cursor"/> over the node while a tracked condition holds and <paramref name="otherwise"/>
    /// while it does not.
    /// </summary>
    /// <example><code>Handle().Cursor(() =&gt; IsDragging, CursorShape.Grabbing, CursorShape.Grab)</code></example>
    /// <param name="node">The node.</param>
    /// <param name="when">The tracked condition.</param>
    /// <param name="cursor">The cursor while the condition holds.</param>
    /// <param name="otherwise">The cursor while it does not; the arrow by default.</param>
    public static T Cursor<T>(this T node, Func<bool> when, CursorShape cursor, CursorShape otherwise = CursorShape.Arrow)
        where T : Node
    {
        // A Func<bool> and an Action<object, bool>, so that no delegate over the enum is created (see the overload above).
        byte on = (byte)cursor, off = (byte)otherwise;
        Binding<bool>.Start(node, when, (n, v) => SetCursor((Node)n, (CursorShape)(v ? on : off)));
        return node;
    }

    private static void SetCursor(Node node, CursorShape cursor)
    {
        NodeInput input = NodeInput.Of(node);
        input.VariantCursor = false;
        if (input.HasCursor && input.Cursor == cursor)
            return;
        input.HasCursor = true;
        input.Cursor = cursor;
        node.Host?.Input.OnCursorChanged(node);
    }

    /// <summary>
    /// The cursor of the style a tracked <c>.Style(() =&gt; ...)</c> picked, or none: applied unless the node has a
    /// cursor of its own, which wins.
    /// </summary>
    internal static void SetVariantCursor(Node node, CursorShape? cursor)
    {
        NodeInput? existing = node.InteractionState?.Input;
        if (existing is { HasCursor: true, VariantCursor: false })
            return;
        if (cursor is not { } shape)
        {
            if (existing is not { VariantCursor: true } had)
                return;
            had.VariantCursor = false;
            had.HasCursor = false;
            node.Host?.Input.OnCursorChanged(node);
            return;
        }

        NodeInput input = NodeInput.Of(node);
        if (input.HasCursor && input.Cursor == shape)
            return;
        input.HasCursor = true;
        input.VariantCursor = true;
        input.Cursor = shape;
        node.Host?.Input.OnCursorChanged(node);
    }
}
