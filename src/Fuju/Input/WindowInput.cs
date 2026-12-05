using Fuju.Platform;

namespace Fuju.Input;

/// <summary>How focus arrived, which decides whether it is shown as keyboard focus.</summary>
internal enum FocusOrigin : byte
{
    Pointer,
    Keyboard,
    Program,
    Restore,
}

/// <summary>
/// One window's focus, keyboard routing, shortcuts, scroll routing, text input and cursor. The
/// <see cref="WindowHost"/> owns one and forwards the platform's input callbacks to it; pointer hit
/// testing, hover and press tracking stay in the host.
/// </summary>
/// <remarks>The rules it follows are documented on <see cref="InputModifiers"/>.</remarks>
internal sealed class WindowInput
{
    private const int HistoryLength = 8;
    private const KeyModifiers CommandModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;

    private readonly WindowHost _host;
    private readonly Node?[] _history = new Node?[HistoryLength];
    private readonly List<Node> _order = [];
    private readonly List<Node> _items = [];
    private readonly List<Node> _scrollPath = [];
    private readonly KeyEventArgs _keyArgs;
    private readonly ScrollEventArgs _scrollArgs;
    private bool _keyArgsInUse;
    private bool _scrollArgsInUse;
    private int _historyNext;

    private IPlatformWindow? _window;
    private Node? _focused;
    private bool _focusVisible;
    private bool _windowFocused = true;
    private bool _keyboardModality;

    private Node? _keyPressed;
    private KeyCode _keyPressedCode;
    private Key _keyPressedKey;
    private bool _keyPressedClicksOnRelease;

    private ITextInputTarget? _composing;
    private TextInputState _textState = TextInputState.Inactive;
    private CursorShape _cursor = CursorShape.Arrow;

    internal WindowInput(WindowHost host)
    {
        _host = host;
        _keyArgs = new KeyEventArgs(host);
        _scrollArgs = new ScrollEventArgs(host);
    }

    /// <summary>The focused node, if any.</summary>
    public Node? Focused => _focused;

    /// <summary>Whether the window has keyboard focus.</summary>
    public bool WindowFocused => _windowFocused;

    /// <summary>What <see cref="KeyModifiers.Primary"/> stands for on this window's platform.</summary>
    public KeyModifiers PrimaryModifier { get; private set; } = KeyModifiers.Control;

    /// <summary>The cursor last asked of the platform.</summary>
    public CursorShape Cursor => _cursor;

    public void Attach(IPlatformWindow window, IPlatform platform)
    {
        _window = window;
        PrimaryModifier = platform.PrimaryModifier;
        _windowFocused = window.IsFocused;
    }

    /// <summary>
    /// A popup starts with its owner's modality: focus a menu opened from the keyboard gives its first item is shown as
    /// keyboard focus, as it would be in the owner.
    /// </summary>
    public void InheritModality(WindowInput owner) => _keyboardModality = owner._keyboardModality;

    /// <summary>The node that had focus most recently before the current one, if it is still mounted.</summary>
    public Node? LastFocused => _history[(_historyNext + HistoryLength - 1) % HistoryLength] is { IsMounted: true } node ? node : null;

    /// <summary>Whether the keyboard was used last (programmatic focus is then shown as keyboard focus).</summary>
    public bool KeyboardModality => _keyboardModality;

    public void Detach()
    {
        _window = null;
        _focused = _keyPressed = null;
        _composing = null;
        Array.Clear(_history);
        _order.Clear();
        _items.Clear();
        _scrollPath.Clear();
    }

    // ---- Focus ----

    /// <summary>Programmatic focus; see <see cref="Node.Focus"/>.</summary>
    public bool Focus(Node node)
    {
        bool moves = _focused != node;
        if (!SetFocus(node, FocusOrigin.Program) || _focused != node)
            return false;
        if (moves)
            RequestKeyboard();
        return true;
    }

    /// <summary>Clears focus.</summary>
    public void ClearFocus() => SetFocus(null, FocusOrigin.Program);

    /// <summary>Moves focus to the next or previous node in traversal order, as <c>Tab</c> does.</summary>
    /// <returns>Whether anything could take focus.</returns>
    public bool MoveFocus(bool backward)
    {
        Node? before = _focused;
        if (!MoveFocus(backward, FocusOrigin.Program))
            return false;
        if (_focused != before)
            RequestKeyboard(); // As Focus does: a flyout that opens on a form asks for the keyboard for its first field.
        return true;
    }

    /// <summary>
    /// Focus that a press gives to a node other than the nearest focusable one it landed in: a selection area takes it
    /// from a scroller inside it. Not shown as keyboard focus, and nothing scrolls.
    /// </summary>
    public bool FocusFromPointer(Node node)
    {
        if (!SetFocus(node, FocusOrigin.Pointer) || _focused != node)
            return false;
        RequestKeyboard();
        return true;
    }

    /// <summary>A touch landed: what is focused from now on shows no keyboard focus visual, though focus has not moved yet.</summary>
    public void OnTouchDown() => _keyboardModality = false;

    /// <summary>A primary press on <paramref name="hit"/>: focus follows it.</summary>
    public void OnPointerPressed(Node? hit)
    {
        _keyboardModality = false;
        if (IActsForFocusedNode.IsIn(hit))
            return;
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (CanFocus(node))
            {
                SetFocus(node, FocusOrigin.Pointer);
                RequestKeyboard();
                return;
            }
        }

        SetFocus(null, FocusOrigin.Pointer);
    }

    public void OnFocusChanged(bool focused)
    {
        if (focused == _windowFocused)
            return;
        _windowFocused = focused;
        if (!focused)
        {
            ReleaseKeyPress();
            EndComposition();
        }

        if (_focused is not null)
        {
            ApplyFocusState(_focused, true);
            if (_focused.InteractionState?.Input?.WindowFocusChanged is { } windowFocusChanged)
                Handlers.Invoke(_focused, windowFocusChanged, focused);
        }
    }

    /// <summary>A node was hidden, shown, disabled or enabled.</summary>
    public void OnAvailabilityChanged(Node node)
    {
        if (_focused is { } focused && node.IsAncestorOrSelf(focused) && !CanFocus(focused))
            Restore(excluded: null, start: node.Parent);
        if (_keyPressed is { } pressed && node.IsAncestorOrSelf(pressed) && !CanFocus(pressed))
            ReleaseKeyPress();
        UpdateCursor(_host.PointerTarget);
    }

    /// <summary>A mounted subtree is about to be removed; nothing may keep pointing into it.</summary>
    public void OnSubtreeRemoving(Node subtree, Node? parent)
    {
        for (int i = 0; i < _history.Length; i++)
        {
            if (_history[i] is { } entry && subtree.IsAncestorOrSelf(entry))
                _history[i] = null;
        }

        if (_keyPressed is { } pressed && subtree.IsAncestorOrSelf(pressed))
            ReleaseKeyPress();
        if (_focused is { } focused && subtree.IsAncestorOrSelf(focused))
            Restore(excluded: subtree, start: parent);
    }

    private bool SetFocus(Node? node, FocusOrigin origin)
    {
        if (node is not null && !CanFocus(node))
            return false;

        bool visible = origin switch
        {
            FocusOrigin.Keyboard => true,
            FocusOrigin.Pointer => false,
            FocusOrigin.Program => _keyboardModality,
            _ => _focusVisible,
        };

        Node? old = _focused;
        if (old == node)
        {
            if (node is not null && visible != _focusVisible)
            {
                _focusVisible = visible;
                ApplyFocusState(node, true);
            }

            return true;
        }

        EndComposition();
        ReleaseKeyPress();
        if (old is not null)
        {
            Remember(old);
            ApplyFocusState(old, false);
        }

        _focused = node;
        _focusVisible = visible;
        if (node is not null)
            ApplyFocusState(node, true);

        if (old?.InteractionState?.Input?.FocusChanged is { } lost)
            Handlers.Invoke(old, lost, false);
        if (node?.InteractionState?.Input?.FocusChanged is { } gained)
            Handlers.Invoke(node, gained, true);
        UpdateTextInput();
        _host.ActiveSemantics?.OnFocusChanged();

        // Focus that the keyboard or the program moved must be visible: scroll it into view. A press
        // already happened where the user was looking, and restoring focus must not move the content.
        if (node is not null && origin is FocusOrigin.Keyboard or FocusOrigin.Program && _focused == node)
            Scroller.BringIntoView(node);
        return true;
    }

    private void ApplyFocusState(Node node, bool focused)
    {
        if (node.InteractionState is not { } interaction)
            return;
        bool shown = focused && _windowFocused;
        bool visible = shown && _focusVisible;
        if (interaction.IsFocused == shown && interaction.IsFocusVisible == visible)
            return;
        interaction.IsFocused = shown;
        interaction.IsFocusVisible = visible;
        interaction.OnStateChanged(node, interaction.Focused ?? interaction.FocusVisible);
    }

    private void Restore(Node? excluded, Node? start)
    {
        for (Node? node = start; node is not null; node = node.Parent)
        {
            if ((excluded is null || !excluded.IsAncestorOrSelf(node)) && CanFocus(node))
            {
                SetFocus(node, FocusOrigin.Restore);
                return;
            }
        }

        for (int k = 1; k <= HistoryLength; k++)
        {
            int index = (_historyNext - k + HistoryLength) % HistoryLength;
            Node? entry = _history[index];
            if (entry is null || entry == _focused || (excluded is not null && excluded.IsAncestorOrSelf(entry)) || !CanFocus(entry))
                continue;
            _history[index] = null;
            SetFocus(entry, FocusOrigin.Restore);
            return;
        }

        SetFocus(null, FocusOrigin.Restore);
    }

    private void Remember(Node node)
    {
        _history[_historyNext] = node;
        _historyNext = (_historyNext + 1) % HistoryLength;
    }

    internal static bool IsFocusable(Node node)
    {
        Interaction? interaction = node.InteractionState;
        return (interaction?.Input?.Focusability ?? Focusability.Default) switch
        {
            Focusability.Focusable => true,
            Focusability.NotFocusable => false,
            _ => interaction?.Click is not null || node is ITextInputTarget,
        };
    }

    private bool CanFocus(Node node) =>
        node.Host == _host && !node.IsFragment && IsFocusable(node) && node.IsEffectivelyEnabled && node.IsEffectivelyVisible;

    private static FocusScopeKind ScopeOf(Node node) => node.InteractionState?.Input?.Scope ?? FocusScopeKind.None;

    /// <summary>The innermost containing scope at or above a node.</summary>
    private static Node? ContainingScope(Node? node)
    {
        for (; node is not null; node = node.Parent)
        {
            if (ScopeOf(node) == FocusScopeKind.Contain)
                return node;
        }

        return null;
    }

    // ---- Traversal ----

    private bool MoveFocus(bool backward, FocusOrigin origin)
    {
        Node? root = ContainingScope(_focused) ?? _host.FocusRoot;
        if (root is null)
            return false;

        BuildOrder(root);
        int count = _order.Count;
        if (count == 0)
            return false;

        int index = -1;
        for (int i = 0; i < count; i++)
        {
            if (_order[i] == _focused)
            {
                index = i;
                break;
            }
        }

        Node next = index < 0
            ? _order[backward ? count - 1 : 0]
            : _order[(index + (backward ? count - 1 : 1)) % count];
        _order.Clear();
        SetFocus(next, origin);
        return true;
    }

    /// <summary>Fills <see cref="_order"/> with the nodes <c>Tab</c> visits under a root, in order.</summary>
    internal void BuildOrder(Node root)
    {
        _order.Clear();
        if (root.IsEffectivelyVisible && root.IsEffectivelyEnabled && !root.IsFragment && IsFocusable(root))
            _order.Add(root);
        EmitScope(root);
    }

    /// <summary>The order <see cref="BuildOrder"/> last produced, for tests.</summary>
    internal List<Node> Order => _order;

    private void EmitScope(Node scope)
    {
        int start = _items.Count;
        Gather(scope);
        int end = _items.Count;
        SortByFocusOrder(start, end);
        for (int i = start; i < end; i++)
        {
            Node item = _items[i];
            if (ScopeOf(item) != FocusScopeKind.None)
            {
                if (!item.IsFragment && IsFocusable(item))
                    _order.Add(item);
                EmitScope(item);
            }
            else
            {
                _order.Add(item);
            }
        }

        _items.RemoveRange(start, end - start);
    }

    /// <summary>Collects a scope's own stops: focusable nodes and nested scopes, not looking into those.</summary>
    private void Gather(Node node)
    {
        ReadOnlySpan<Node> children = node.Children;
        for (int i = 0; i < children.Length; i++)
        {
            Node child = children[i];
            if (!child.IsVisible || !child.IsEnabled || child.IsExiting)
                continue;
            if (ScopeOf(child) != FocusScopeKind.None)
            {
                _items.Add(child);
                continue;
            }

            if (!child.IsFragment && IsFocusable(child) && (child == _focused || child.InteractionState?.Input?.SkipsTab != true))
                _items.Add(child);
            Gather(child);
        }
    }

    /// <summary>A stable insertion sort by focus order; scopes are small.</summary>
    private void SortByFocusOrder(int start, int end)
    {
        for (int i = start + 1; i < end; i++)
        {
            Node item = _items[i];
            int order = FocusOrderOf(item);
            int j = i - 1;
            while (j >= start && FocusOrderOf(_items[j]) > order)
            {
                _items[j + 1] = _items[j];
                j--;
            }

            _items[j + 1] = item;
        }
    }

    private static int FocusOrderOf(Node node) => node.InteractionState?.Input?.FocusOrder ?? 0;

    // ---- Keyboard ----

    public bool OnKey(in KeyEvent keyEvent)
    {
        if (_window is null)
            return false;
        KeyEventArgs args = RentKeyArgs();
        args.Reset(keyEvent, _focused);
        try
        {
            return keyEvent.Kind == KeyEventKind.Down ? KeyDown(args) : KeyUp(args);
        }
        finally
        {
            if (args == _keyArgs)
                _keyArgsInUse = false;
        }
    }

    private KeyEventArgs RentKeyArgs()
    {
        // A handler that synthesises a key event gets a fresh object; the shared one is still in use.
        if (_keyArgsInUse)
            return new KeyEventArgs(_host);
        _keyArgsInUse = true;
        return _keyArgs;
    }

    private bool KeyDown(KeyEventArgs args)
    {
        KeyEvent keyEvent = args.Event;
        if (!IsModifierKey(keyEvent.Key))
            _keyboardModality = true;
        bool textFocused = _focused is ITextInputTarget;

        Node? target = _focused;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled || node.InteractionState is not { } interaction)
                continue;
            NodeInput? input = interaction.Input;
            if (input?.KeyDown is { } handler)
            {
                Handlers.Invoke(node, handler, args);
                if (args.Handled)
                    return true;
            }

            if (input?.BehaviorKeyDown is { } behavior && node.IsMounted)
            {
                Handlers.Invoke(node, behavior, args);
                if (args.Handled)
                    return true;
            }

            if (node == target && interaction.Click is not null && TryActivate(node, interaction, keyEvent))
                return true;
            if (_windowFocused && input?.FirstShortcut is { } first && TryShortcuts(node, first, keyEvent, textFocused))
                return true;
            if (!node.IsMounted)
                break; // A handler removed it.

            // A key that types text into the focused text-taking node ends here, unhandled, so that the platform turns
            // it into text: no container's paging (Space in a scroller) or arrow keys get it first. A field backed by a
            // native control leaves it the keys it edits with (arrows, Home, End, deletion) in the same way.
            if (node == target && textFocused &&
                (IsTextKey(keyEvent) || (node is TextEditorNode { IsNativeTextField: true } editor && editor.LeavesKeyToNativeField(keyEvent))))
            {
                return false;
            }
        }

        if (ContextRouting.Installed is { } context && context.OnKey(_host, keyEvent, _focused))
            return true;

        if (_windowFocused && _host.FocusRoot is { } root && SearchShortcuts(ContainingScope(_focused) ?? root, keyEvent, textFocused))
            return true;

        if (keyEvent.Key.Named == NamedKey.Tab && (keyEvent.Modifiers & CommandModifiers) == 0)
            return MoveFocus((keyEvent.Modifiers & KeyModifiers.Shift) != 0, FocusOrigin.Keyboard);
        return false;
    }

    private bool KeyUp(KeyEventArgs args)
    {
        KeyEvent keyEvent = args.Event;
        for (Node? node = _focused; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled || node.InteractionState?.Input is not { } input)
                continue;
            if (input.KeyUp is { } handler)
                Handlers.Invoke(node, handler, args);
            if (!args.Handled && node.IsMounted && input.BehaviorKeyUp is { } behavior)
                Handlers.Invoke(node, behavior, args);
            if (args.Handled || !node.IsMounted)
                break;
        }

        bool handled = args.Handled;
        if (_keyPressed is { } pressed && keyEvent.Code == _keyPressedCode &&
            (keyEvent.Code != KeyCode.Unidentified || keyEvent.Key == _keyPressedKey))
        {
            bool click = _keyPressedClicksOnRelease && !handled && pressed == _focused && CanFocus(pressed);
            Action? action = pressed.InteractionState?.Click;
            ReleaseKeyPress();
            if (click && action is not null)
                Handlers.Invoke(pressed, action);
            handled = true;
        }

        return handled;
    }

    /// <summary>The clickable behaviour's keys: <c>Enter</c> clicks on press, <c>Space</c> on release.</summary>
    private bool TryActivate(Node node, Interaction interaction, in KeyEvent keyEvent)
    {
        if ((keyEvent.Modifiers & CommandModifiers) != 0)
            return false;
        bool space = keyEvent.Key == Key.Space;
        bool enter = keyEvent.Key.Named == NamedKey.Enter && interaction.EnterClicks;
        if (!space && !enter)
            return false;
        if (keyEvent.IsRepeat)
            return true; // Held: one activation per press.

        ReleaseKeyPress();
        _keyPressed = node;
        _keyPressedCode = keyEvent.Code;
        _keyPressedKey = keyEvent.Key;
        _keyPressedClicksOnRelease = space;
        interaction.IsKeyPressed = true;
        interaction.OnStateChanged(node, interaction.Pressed);
        if (enter)
            Handlers.Invoke(node, interaction.Click!);
        return true;
    }

    private void ReleaseKeyPress()
    {
        if (_keyPressed is not { } pressed)
            return;
        _keyPressed = null;
        if (pressed.InteractionState is { IsKeyPressed: true } interaction)
        {
            interaction.IsKeyPressed = false;
            interaction.OnStateChanged(pressed, interaction.Pressed);
        }
    }

    private bool TryShortcuts(Node node, Shortcut first, in KeyEvent keyEvent, bool textFocused)
    {
        // While a text box has focus, a character key without Control or Meta (Alt or Option with a letter types a character
        // on several systems) is the text box's even when it left the press unhandled; a named key it did not use
        // (Escape, a function key, Enter in a single-line field) is not, and reaches the shortcuts.
        bool typing = textFocused && keyEvent.Key.IsCharacter;
        for (Shortcut? shortcut = first; shortcut is not null; shortcut = shortcut.Next)
        {
            if (typing && (shortcut.Chord.Resolve(PrimaryModifier) & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
                continue;
            if (shortcut.Chord.Matches(keyEvent, PrimaryModifier))
            {
                Handlers.Invoke(node, shortcut.Action);
                return true;
            }
        }

        return false;
    }

    /// <summary>Front-most first: children from last to first, then the node itself, as hit testing goes.</summary>
    private bool SearchShortcuts(Node node, in KeyEvent keyEvent, bool textFocused)
    {
        if (!node.IsVisible || !node.IsEnabled || node.IsExiting)
            return false;
        ReadOnlySpan<Node> children = node.Children;
        for (int i = children.Length - 1; i >= 0; i--)
        {
            if (SearchShortcuts(children[i], keyEvent, textFocused))
                return true;
        }

        return node.InteractionState?.Input?.FirstShortcut is { } first && TryShortcuts(node, first, keyEvent, textFocused);
    }

    /// <summary>A press that types a character: a character key without <c>Control</c>, <c>Alt</c> or <c>Meta</c>.</summary>
    private static bool IsTextKey(in KeyEvent keyEvent) =>
        keyEvent.Key.IsCharacter && (keyEvent.Modifiers & CommandModifiers) == 0;

    private static bool IsModifierKey(Key key) => key.Named is NamedKey.Shift or NamedKey.Control or NamedKey.Alt or NamedKey.Meta or
        NamedKey.AltGraph or NamedKey.CapsLock or NamedKey.Fn or NamedKey.NumLock;

    // ---- Scroll ----

    public void OnScroll(in ScrollEvent scrollEvent)
    {
        Node? target = _host.HitTest(scrollEvent.Position);
        if (target is null)
            return;

        // Disabled is inherited: everything at or below the topmost disabled node is skipped.
        Node? topDisabled = null;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                topDisabled = node;
        }

        ScrollEventArgs args = _scrollArgsInUse ? new ScrollEventArgs(_host) : _scrollArgs;
        bool shared = args == _scrollArgs;
        _scrollArgsInUse = true;
        args.Reset(scrollEvent, target);
        List<Node>? previewPath = null;
        try
        {
            bool skipping = topDisabled is not null;
            if (NodeInput.HasPreviewScroll)
            {
                previewPath = shared ? _scrollPath : [];
                previewPath.Clear();
                for (Node? node = target; node is not null; node = node.Parent)
                {
                    if (!skipping && node.InteractionState?.Input?.PreviewScroll is not null)
                        previewPath.Add(node);
                    if (node == topDisabled)
                        skipping = false;
                }

                for (int i = previewPath.Count - 1; i >= 0; i--)
                {
                    Node node = previewPath[i];
                    if (node.InteractionState?.Input?.PreviewScroll is { } previewHandler)
                    {
                        Handlers.Invoke(node, previewHandler, args);
                        if (args.Handled)
                            return;
                    }
                }
            }

            skipping = topDisabled is not null;
            for (Node? node = target; node is not null; node = node.Parent)
            {
                if (!skipping && node.InteractionState?.Input?.Scroll is { } handler)
                {
                    Handlers.Invoke(node, handler, args);
                    if (args.Handled)
                        return;
                }

                if (node == topDisabled)
                    skipping = false;
            }
        }
        finally
        {
            previewPath?.Clear();
            if (shared)
                _scrollArgsInUse = false;
        }
    }

    // ---- Text input ----

    private ITextInputTarget? TextTarget => _focused as ITextInputTarget;

    public void OnTextInput(ReadOnlySpan<char> text)
    {
        if (TextTarget is not { } target)
            return;
        Handlers.Entered entered = Handlers.Enter((Node)target); // The text field's setter runs as any handler does.
        try
        {
            target.OnTextInput(text);
        }
        finally
        {
            Handlers.Exit(entered);
        }

        UpdateTextInput();
    }

    public void OnCompositionStart()
    {
        if (TextTarget is not { } target || _composing == target)
            return;
        EndComposition();
        _composing = target;
        target.OnCompositionStart();
        UpdateTextInput();
    }

    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength) =>
        OnCompositionUpdate(text, selectionStart, selectionLength, default);

    /// <summary>A composition update with the input method's clauses (none: the target derives the underline).</summary>
    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        if (TextTarget is not { } target)
            return;
        if (_composing != target)
            OnCompositionStart();
        if (clauses.IsEmpty)
            target.OnCompositionUpdate(text, selectionStart, selectionLength);
        else
            target.OnCompositionUpdate(text, selectionStart, selectionLength, clauses);
        UpdateTextInput();
    }

    public void OnCompositionEnd()
    {
        EndComposition();
        UpdateTextInput();
    }

    /// <summary>An editing command from the system (macOS's key bindings or a menu's standard action), for the focused text target.</summary>
    public bool OnTextCommand(TextCommand command, bool extendSelection)
    {
        if (TextTarget is not { } target)
            return false;
        bool performed;
        Handlers.Entered entered = Handlers.Enter((Node)target);
        try
        {
            performed = target.OnTextCommand(command, extendSelection);
        }
        finally
        {
            Handlers.Exit(entered);
        }

        UpdateTextInput();
        return performed;
    }

    /// <summary>The input method reads the focused text target's text.</summary>
    public string ReadText(int start, int length) => TextTarget is { } target && length > 0 ? target.ReadText(start, length) : "";

    /// <summary>The input method replaces a range of the focused text target's text.</summary>
    public void OnTextReplace(int start, int length, ReadOnlySpan<char> text)
    {
        if (TextTarget is not { } target)
            return;
        Handlers.Entered entered = Handlers.Enter((Node)target);
        try
        {
            target.ReplaceText(start, length, text);
        }
        finally
        {
            Handlers.Exit(entered);
        }

        UpdateTextInput();
    }

    /// <summary>The input method moves the focused text target's selection.</summary>
    public void OnTextSelect(int anchor, int caret)
    {
        if (TextTarget is not { } target)
            return;
        target.SelectText(anchor, caret);
        UpdateTextInput();
    }

    /// <summary>Where a range of the focused text target's text is shown, in window coordinates, as its caret is reported.</summary>
    public Rect ReadTextBounds(int start, int length)
    {
        if (TextTarget is not { } target)
            return default;
        Rect bounds = target.TextBounds(start, Math.Max(0, length));
        for (Node? node = _focused; node is not null; node = node.Parent)
            bounds = bounds.Offset(node.Position.X, node.Position.Y);
        return bounds;
    }

    /// <summary>The offset of the character of the focused text target's text under a point in the window, or -1.</summary>
    public int HitTestText(Point point) =>
        TextTarget is { } target && _focused is { } node ? target.HitTestText(PointerTracking.ToLocal(node, point)) : -1;

    /// <summary>Whether a composition is in progress, for tests.</summary>
    internal bool IsComposing => _composing is not null;

    private void EndComposition()
    {
        if (_composing is not { } target)
            return;
        _composing = null;
        target.OnCompositionEnd();
    }

    /// <summary>After each frame: the caret may have moved with the layout or the text.</summary>
    public void AfterFrame()
    {
        if (_focused is ITextInputTarget)
            UpdateTextInput();
    }

    /// <summary>The user or the program put focus on an element that takes text: the on-screen keyboard may show.</summary>
    private void RequestKeyboard()
    {
        if (_window is not null && _focused is ITextInputTarget && _textState.IsActive)
            _window.ShowSoftKeyboard();
    }

    private void UpdateTextInput()
    {
        if (_window is null)
            return;
        TextInputState state = TextInputState.Inactive;
        if (_focused is ITextInputTarget target && target is not TextEditorNode { IsNativeTextField: true })
        {
            Rect caret = target.CaretBounds;
            for (Node? node = _focused; node is not null; node = node.Parent)
                caret = caret.Offset(node.Position.X, node.Position.Y);
            state = new TextInputState(true, caret, target.Purpose) { Content = target.Content };
        }

        if (state == _textState)
            return;
        _textState = state;
        _window.SetTextInput(state);
    }

    // ---- Cursor ----

    /// <summary>Asks the platform for the cursor of the node the pointer is over (or captured by).</summary>
    public void UpdateCursor(Node? source)
    {
        if (_window is null)
            return;
        CursorShape shape = ResolveCursor(source);
        if (shape == _cursor)
            return;
        _cursor = shape;
        _window.SetCursor(shape);
    }

    /// <summary>A node's cursor changed.</summary>
    public void OnCursorChanged(Node node)
    {
        Node? source = _host.PointerTarget;
        if (source is not null && node.IsAncestorOrSelf(source))
            UpdateCursor(source);
    }

    /// <summary>The cursor of the nearest enabled node at or above <paramref name="source"/> that sets one.</summary>
    private static CursorShape ResolveCursor(Node? source)
    {
        Node? topDisabled = null;
        for (Node? node = source; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                topDisabled = node;
        }

        bool skipping = topDisabled is not null;
        for (Node? node = source; node is not null; node = node.Parent)
        {
            if (!skipping && node.InteractionState?.Input is { HasCursor: true } input && (input.CursorCondition is null || input.CursorCondition.Applies(source!, node)))
                return input.Cursor;
            if (node == topDisabled)
                skipping = false;
        }

        return CursorShape.Arrow;
    }
}
