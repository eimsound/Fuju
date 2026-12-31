using Fuju.Platform;

namespace Fuju.Input;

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
    }

    // ---- Focus ----

    /// <summary>Focus the application gives; see <see cref="Node.Focus(FocusOrigin, bool)"/>.</summary>
    public bool Focus(Node node, FocusOrigin origin, bool preventScroll)
    {
        bool moves = _focused != node;
        if (!SetFocus(node, origin, scroll: origin != FocusOrigin.Pointer && !preventScroll) || _focused != node)
            return false;
        // A press asks for the soft keyboard again, as a tap on a focused field does; other focus only when it moves.
        if (moves || origin == FocusOrigin.Pointer)
            RequestKeyboard();
        return true;
    }

    /// <summary>Clears focus.</summary>
    public void ClearFocus() => SetFocus(null, FocusOrigin.Program, scroll: false);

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
                if (InlineTokenNode.KeepsFocus(node))
                    return;
                SetFocus(node, FocusOrigin.Pointer, scroll: false);
                RequestKeyboard();
                return;
            }
        }

        SetFocus(null, FocusOrigin.Pointer, scroll: false);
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

    /// <summary>Moves focus.</summary>
    /// <param name="node">The node, or <see langword="null"/> for none.</param>
    /// <param name="origin">Where it comes from, which decides whether it is visible; <see langword="null"/> for focus restored, which keeps it as it was.</param>
    /// <param name="scroll">Whether to scroll the node into view.</param>
    private bool SetFocus(Node? node, FocusOrigin? origin, bool scroll)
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
        if (node is not null && scroll && _focused == node)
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
                SetFocus(node, null, scroll: false);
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
            SetFocus(entry, null, scroll: false);
            return;
        }

        SetFocus(null, null, scroll: false);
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
        SetFocus(next, origin, scroll: true);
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

            if (!child.IsFragment && IsFocusable(child) && (child == _focused || child.InteractionState?.Input?.IsPassedByTab != true))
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

        if (!textFocused && PasteRouting.Installed is { } pasting && (_focused ?? _host.FocusRoot) is { } pasted && pasting.OnKey(_host, keyEvent, pasted))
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
        bool typing = textFocused && keyEvent.Key.IsCharacter;
        for (Shortcut? shortcut = first; shortcut is not null; shortcut = shortcut.Next)
        {
            if (shortcut.Match(keyEvent, PrimaryModifier, typing) is { } action)
            {
                Handlers.Invoke(node, action);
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

    internal static bool IsModifierKey(Key key) => key.Named is NamedKey.Shift or NamedKey.Control or NamedKey.Alt or NamedKey.Meta or
        NamedKey.AltGraph or NamedKey.CapsLock or NamedKey.Fn or NamedKey.NumLock;

    // ---- Scroll ----

    private PointerVelocity? _scrollVelocity;
    private Point _scrollTravel; // How far the gesture has scrolled, for its velocity.
    private long _scrollTicks; // When it last did.

    /// <summary>The scroll gesture's velocity with this event (<see cref="ScrollEventArgs.Velocity"/>).</summary>
    private Point ScrollVelocity(in ScrollEvent scrollEvent, long now)
    {
        PointerVelocity velocity = _scrollVelocity ??= new PointerVelocity();
        if (scrollEvent.Phase is ScrollPhase.Began or ScrollPhase.MayBegin ||
            (scrollEvent.Phase == ScrollPhase.None && !scrollEvent.IsMomentum && now - _scrollTicks > PointerVelocity.WindowTicks))
        {
            velocity.Clear();
            _scrollTravel = default;
        }

        _scrollTicks = now;
        _scrollTravel = new Point(_scrollTravel.X + scrollEvent.DeltaX, _scrollTravel.Y + scrollEvent.DeltaY);
        velocity.Add(now, _scrollTravel);
        return velocity.Velocity(now);
    }

    public void OnScroll(in ScrollEvent scrollEvent)
    {
        Node? target = _host.HitTest(scrollEvent.Position);
        if (target is null)
            return;
        long now = _host.InputNow;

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
        args.Reset(scrollEvent, target, now, ScrollVelocity(scrollEvent, now));
        try
        {
            bool skipping = topDisabled is not null;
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
            if (shared)
                _scrollArgsInUse = false;
        }
    }

    // ---- Text input ----

    private ITextInputTarget? TextTarget => _focused as ITextInputTarget;

    public void OnTextInput(ReadOnlySpan<char> text)
    {
        if (TextTarget is not null)
            _host.ObserveText();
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

        TextActions++;
        UpdateTextInput();
    }

    public void OnCompositionStart()
    {
        if (TextTarget is not { } target || _composing == target)
            return;
        EndComposition();
        _composing = target;
        try
        {
            target.OnCompositionStart();
        }
        finally
        {
            _host.ObserveComposition(started: true);
        }

        TextActions++;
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
        TextActions++;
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
        if (TextTarget is not null)
            _host.ObserveCommand(command);
        if (command == TextCommand.Paste && PasteRouting.Installed is { } pasting && _window is not null)
        {
            if (TextTarget is not { } box)
                return (_focused ?? _host.FocusRoot) is { } node && pasting.Paste(_host, node, null);
            if (_composing != box)
            {
                bool taken = pasting.Paste(_host, (Node)box, () => Perform(box, command, extendSelection));
                if (taken)
                    TextActions++;
                return taken;
            }
        }

        return TextTarget is { } target && Perform(target, command, extendSelection);
    }

    private bool Perform(ITextInputTarget target, TextCommand command, bool extendSelection)
    {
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

        if (performed)
            TextActions++;
        UpdateTextInput();
        return performed;
    }

    /// <summary>
    /// How many times a text target has taken text, a composition, an input method's edit or selection, or performed an
    /// editing command, on the UI thread: <see cref="KeyEventArgs.InterpretEditingKey"/> compares it before and after the
    /// system interprets a press, to tell whether anything it made of the press applied.
    /// </summary>
    internal static int TextActions { get; private set; }

    /// <summary>Whether a paste where the focus is now may find something to paste.</summary>
    public bool MayPaste => TextTarget is Node target
        ? target.MayPaste()
        : (_focused ?? _host.FocusRoot) is { } node && _host.Clipboard is { } clipboard && PasteRouting.Installed?.Takes(node, clipboard) == true;

    /// <summary>Whether the focused node takes text.</summary>
    public bool HasTextTarget => TextTarget is not null;

    /// <summary>The input method reads the focused text target's text.</summary>
    public string ReadText(int start, int length) => TextTarget is { } target && length > 0 ? target.ReadText(start, length) : "";

    /// <summary>The input method replaces a range of the focused text target's text.</summary>
    public void OnTextReplace(int start, int length, ReadOnlySpan<char> text)
    {
        if (TextTarget is not null)
            _host.ObserveText();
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

        TextActions++;
        UpdateTextInput();
    }

    /// <summary>The input method moves the focused text target's selection.</summary>
    public void OnTextSelect(int anchor, int caret)
    {
        if (TextTarget is not { } target)
            return;
        target.SelectText(anchor, caret);
        TextActions++;
        UpdateTextInput();
    }

    /// <summary>Where a range of the focused text target's text is shown, in window coordinates, as its caret is reported.</summary>
    public Rect ReadTextBounds(int start, int length)
    {
        if (_focused is not ITextInputTarget target)
            return default;
        Rect bounds = target.TextBounds(start, Math.Max(0, length));
        return _focused.MapTo(null, settled: false).MapBounds(bounds);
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
        try
        {
            target.OnCompositionEnd();
        }
        finally
        {
            _host.ObserveComposition(started: false);
        }
    }

    /// <summary>After each frame the caret may have moved with the text, layout or a transform.</summary>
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
            Rect caret = _focused.MapTo(null, settled: false).MapBounds(target.CaretBounds);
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
