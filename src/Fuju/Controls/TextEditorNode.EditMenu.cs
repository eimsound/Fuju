using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public sealed partial class TextEditorNode
{
    private readonly Scope? _ownerScope;
    private readonly Action<ContextRequestedEventArgs> _editMenuHandler;
    private MenuBehaviour? _editMenu;
    private TextEditBar? _editBar;
    private bool _touchPress;
    private bool _focusedAtPress;
    private bool _fingerDrags; // A long press goes on as a drag that selects (and no scroll).

    // Read by CanCut and its siblings, and raised once per edit or change of the selection, only once one has been read.
    private int _commandsVersion;
    private bool _followsCommands;

    /// <summary>What the application makes of the standard commands (<c>.EditMenu(...)</c>), if anything.</summary>
    internal Func<TextEditMenu, MenuEntry[]>? CustomizeMenu { get; set; }

    /// <summary>
    /// Whether <see cref="Cut"/> has something to cut: a selection, in a box that is not read-only and holds no password.
    /// Tracked, as its siblings are, so a toolbar's button follows it: <c>.Enabled(() =&gt; box.CanCut)</c>.
    /// </summary>
    public bool CanCut
    {
        get
        {
            TrackCommands();
            return _editor.HasSelection && !_editor.IsPassword && !_editor.IsReadOnly && !_editor.IsComposing;
        }
    }

    /// <summary>Whether <see cref="Copy"/> has something to copy: a selection, in a box that holds no password. Tracked.</summary>
    public bool CanCopy
    {
        get
        {
            TrackCommands();
            return _editor.HasSelection && !_editor.IsPassword && !_editor.IsComposing;
        }
    }

    /// <summary>
    /// Whether <see cref="Paste()"/> may have something to paste: the box is not read-only and the clipboard does not say
    /// that it has no text and nothing else a paste handler takes (a system that cannot tell without reading it does not say so). Reading it never reads the clipboard's
    /// content. The box's state is tracked; the clipboard's is not, so read it when a menu opens.
    /// </summary>
    public bool CanPaste
    {
        get
        {
            TrackCommands();
            return !_editor.IsReadOnly && !_editor.IsComposing && this.MayPaste();
        }
    }

    /// <summary>Whether <see cref="Undo"/> has an edit to take back. Tracked.</summary>
    public bool CanUndo
    {
        get
        {
            TrackCommands();
            return _editor.CanUndo && !_editor.IsReadOnly;
        }
    }

    /// <summary>Whether <see cref="Redo"/> has an edit to make again. Tracked.</summary>
    public bool CanRedo
    {
        get
        {
            TrackCommands();
            return _editor.CanRedo && !_editor.IsReadOnly;
        }
    }

    /// <summary>
    /// Cuts the selection to the clipboard, as the user's own command does: the change handler hears of the edit and it
    /// can be undone.
    /// </summary>
    /// <returns>Whether there was something to cut (<see cref="CanCut"/>).</returns>
    public bool Cut() => Run(TextCommand.Cut, Reactive.Untracked(() => CanCut));

    /// <summary>Copies the selection to the clipboard.</summary>
    /// <returns>Whether there was something to copy (<see cref="CanCopy"/>).</returns>
    public bool Copy() => Run(TextCommand.Copy, Reactive.Untracked(() => CanCopy));

    /// <summary>
    /// Pastes the clipboard's text over the selection or at the caret, as the user's own command does. Where the system
    /// hands the text over later (a browser), it is inserted then.
    /// </summary>
    /// <returns>Whether a paste was made or begun (<see cref="CanPaste"/>).</returns>
    public bool Paste()
    {
        if (!Reactive.Untracked(() => CanPaste))
            return false;
        PrepareForInput();
        RequestPaste();
        return true;
    }

    /// <summary>Pastes by a command of the box's own: the application's paste handlers hear of it first.</summary>
    private void RequestPaste() => this.RequestPaste(() => PerformCommand(TextCommand.Paste, false));

    /// <summary>Takes back the last edit, with the selection it had.</summary>
    /// <returns>Whether there was one (<see cref="CanUndo"/>).</returns>
    public bool Undo() => Run(TextCommand.Undo, Reactive.Untracked(() => CanUndo));

    /// <summary>Makes the last edit taken back again.</summary>
    /// <returns>Whether there was one (<see cref="CanRedo"/>).</returns>
    public bool Redo() => Run(TextCommand.Redo, Reactive.Untracked(() => CanRedo));

    private bool Run(TextCommand command, bool applies)
    {
        if (!applies)
            return false;
        PrepareForInput();
        PerformCommand(command, false);
        return true;
    }

    private void TrackCommands()
    {
        if (Computation.Current is null)
            return;
        if (!_followsCommands)
        {
            _followsCommands = true;
            _editor.EditCompleted += OnCommandsChanged;
        }

        Track(ref _commandsVersion);
    }

    private void OnCommandsChanged() => Set(ref _commandsVersion, _commandsVersion + 1);

    /// <summary>The edit bar, once a finger has opened it; for tests.</summary>
    internal TextEditBar? EditBar => _editBar;

    /// <summary>
    /// The edit menu (WinUI's <c>TextCommandBarFlyout</c>, as a menu): Cut, Copy, Paste, Undo and Select All. It opens
    /// where a context menu does: a secondary click or the menu key. A long press selects the word under the finger and
    /// opens the edit bar, a finger's commands in a row, instead. A context menu the application gives the node itself
    /// replaces both; <c>.EditMenu(...)</c> changes their commands.
    /// </summary>
    private void OnContextRequested(ContextRequestedEventArgs e)
    {
        if (_nativeField is not null || !ReferenceEquals(InteractionState?.Input?.ContextRequested, _editMenuHandler) || !IsEffectivelyEnabled)
            return;
        if (_draggedHandle is not null)
        {
            e.Handled = true; // A finger resting on a handle is not a long press on the text.
            return;
        }

        if (e.Position is { } at)
        {
            if (IsOnActingContent(at))
                return;
            if (!IsFocused)
                Focus();
            PrepareForInput();
            Point local = ToView(at);
            int index = _editor.HitTest(local, out bool upstream, _scrollY);
            bool inSelection = _editor.HasSelection &&
                index >= Math.Min(_editor.Anchor, _editor.Caret) && index <= Math.Max(_editor.Anchor, _editor.Caret);
            int token = TokenAt(at, out _);
            if (token >= 0)
                inSelection = token >= _editor.SelectionStart && token < _editor.SelectionEnd;
            if (e.Source == ContextRequestSource.Hold && !inSelection && _editor.Document.Length > 0)
            {
                (int start, int end) = token >= 0 ? (token, token + 1) : _editor.WordAt(index);
                _editor.Select(start, end);
            }
            if (e.Source == ContextRequestSource.Hold)
            {
                ShowHandles();
                OpenEditBar();
                e.Handled = true;
                if (_touchPress && _editor.HasSelection)
                {
                    // The finger goes on: dragging it extends the selection by words, as on a phone.
                    _touchPress = false;
                    _dragging = _fingerDrags = true;
                    _granularity = 2;
                    _dragAnchorStart = _editor.SelectionStart;
                    _dragAnchorEnd = _editor.SelectionEnd;
                    e.KeepsPress = true;
                }

                return;
            }

            if (!inSelection && token >= 0)
                _editor.Select(token, token + 1);
            else if (!inSelection)
                _editor.Select(index, index, upstream);
        }

        if (CustomizeMenu is not null && Reactive.Untracked(EditMenuItems).Length == 0)
            return; // The application leaves nothing to show.
        _editMenu ??= CreateEditMenu();
        _editMenu.OnContextRequested(e);
    }

    /// <summary>Opens the edit bar above the selection or the caret; it shows once the finger has lifted.</summary>
    private void OpenEditBar()
    {
        if (!ReferenceEquals(InteractionState?.Input?.ContextRequested, _editMenuHandler))
            return; // The application's own context menu replaces it.
        if (_editBar is null)
        {
            Scope.Activation activation = _ownerScope is { } scope ? scope.Enter() : Scope.EnterNone();
            try
            {
                _editBar = new TextEditBar(this, EditBarCommands, SelectionInWindow);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        _editBar.Open();
    }

    /// <summary>A finger's commands: the edit menu's that apply to a selection or a caret, without Undo, as on a phone.</summary>
    private MenuEntry[] EditBarCommands()
    {
        bool secret = _editor.IsPassword;
        bool readOnly = _editor.IsReadOnly;
        MenuEntry[] items =
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Cut, () => PerformCommand(TextCommand.Cut, false), isEnabled: () => _editor.HasSelection && !secret && !readOnly).As(TextCommand.Cut),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Copy, () => PerformCommand(TextCommand.Copy, false), isEnabled: () => _editor.HasSelection && !secret).As(TextCommand.Copy),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Paste, RequestPaste, isEnabled: () => !readOnly && this.MayPaste()).As(TextCommand.Paste),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).SelectAll, SelectAllByFinger, isEnabled: () => _editor.Document.Length > 0 &&
                (_editor.SelectionStart > 0 || _editor.SelectionEnd < _editor.Document.Length)).As(TextCommand.SelectAll),
        ];
        return TextEditMenu.Build(items, isEditBar: true, CustomizeMenu);
    }

    /// <summary>Select All from the edit bar: the handles and the bar come back around the whole text.</summary>
    private void SelectAllByFinger()
    {
        PerformCommand(TextCommand.SelectAll, false);
        ShowHandles();
        OpenEditBar();
    }

    /// <summary>
    /// The selection (or the caret) in the window, the part of it in sight, and below it the handles, which a bar
    /// placed below leaves free; <see langword="null"/> when it is out of sight or the box has no focus.
    /// </summary>
    private Rect? SelectionInWindow()
    {
        if (!IsFocused || Host is null)
            return null;
        int start = _editor.SelectionStart, end = _editor.SelectionEnd;
        Rect first = _editor.CaretRect(start, upstream: false, _scrollY);
        Rect last = start == end ? first : _editor.CaretRect(end, upstream: true, _scrollY, rangeEnd: true);
        Edges padding = ResolvedPadding;
        float left = ViewportLeft(padding, IsRightToLeft) - _scrollX, top = TextTop(padding);
        Size viewport = _viewport.Size;
        bool oneLine = Math.Abs(first.Y - last.Y) < 0.5;
        float x0 = oneLine ? (float)Math.Min(first.X, last.X) : _scrollX, x1 = oneLine ? (float)Math.Max(first.Right, last.Right) : _scrollX + viewport.Width;
        float y0 = (float)Math.Max(first.Y, 0), y1 = (float)Math.Min(last.Bottom, viewport.Height);
        if (y1 < y0 || x1 < _scrollX - 0.5f || x0 > _scrollX + viewport.Width + 0.5f)
            return null;
        x0 = Math.Max(x0, _scrollX);
        x1 = Math.Min(x1, _scrollX + viewport.Width);
        if (_handlesShown)
            y1 += SelectionHandle.DropSize;
        return TextEditBar.InWindow(this, new Rect(left + x0, top + y0, Math.Max(1, x1 - x0), y1 - y0));
    }

    private MenuBehaviour CreateEditMenu()
    {
        Scope.Activation activation = _ownerScope is { } scope ? scope.Enter() : Scope.EnterNone();
        try
        {
            return new MenuBehaviour(this, EditMenuItems, atPoint: true);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private MenuEntry[] EditMenuItems()
    {
        bool secret = _editor.IsPassword;
        bool readOnly = _editor.IsReadOnly;
        MenuEntry[] items =
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Cut, () => PerformCommand(TextCommand.Cut, false), isEnabled: () => _editor.HasSelection && !secret && !readOnly).As(TextCommand.Cut),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Copy, () => PerformCommand(TextCommand.Copy, false), isEnabled: () => _editor.HasSelection && !secret).As(TextCommand.Copy),
            .. this.MayPaste()
                ? new[] { UI.MenuFlyoutItem(() => ControlStrings.At(this).Paste, RequestPaste, isEnabled: () => !readOnly).As(TextCommand.Paste) }
                : Array.Empty<MenuEntry>(),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Undo, () => PerformCommand(TextCommand.Undo, false), isEnabled: () => _editor.CanUndo && !readOnly).As(TextCommand.Undo),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).SelectAll, () => PerformCommand(TextCommand.SelectAll, false), isEnabled: () => _editor.Document.Length > 0).As(TextCommand.SelectAll),
        ];
        return TextEditMenu.Build(items, isEditBar: false, CustomizeMenu);
    }

    /// <summary>
    /// A tap: the caret goes where the finger lifted, and a selection goes, as on Android. On the caret of a box that had
    /// the focus already it shows or hides the edit bar instead (Paste, Select All). On a token, it selects the token.
    /// </summary>
    private void TapAt(Point window)
    {
        if (TokenAt(window, out _) is >= 0 and int token)
        {
            _editor.Select(token, token + 1);
            ShowHandles();
            OpenEditBar();
            return;
        }

        Point local = ToView(window);
        int index = _editor.HitTest(local, out bool upstream, _scrollY);
        if (_editor.HasSelection || !_focusedAtPress || index != _editor.Caret)
        {
            _editor.Select(index, index, upstream);
            return;
        }

        if (_editBar is { IsOpen: true } bar)
            bar.Close();
        else
            OpenEditBar();
    }
}
