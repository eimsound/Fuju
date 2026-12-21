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

    /// <summary>The edit bar, once a finger has opened it; for tests.</summary>
    internal TextEditBar? EditBar => _editBar;

    /// <summary>
    /// The edit menu (WinUI's <c>TextCommandBarFlyout</c>, as a menu): Cut, Copy, Paste, Undo and Select All. It opens
    /// where a context menu does: a secondary click or the menu key. A long press selects the word under the finger and
    /// opens the edit bar, a finger's commands in a row, instead. A context menu the application gives the node itself
    /// replaces both.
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
        return
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Cut, () => PerformCommand(TextCommand.Cut, false), isEnabled: () => _editor.HasSelection && !secret && !readOnly).As(TextCommand.Cut),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Copy, () => PerformCommand(TextCommand.Copy, false), isEnabled: () => _editor.HasSelection && !secret).As(TextCommand.Copy),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Paste, () => PerformCommand(TextCommand.Paste, false), isEnabled: () => !readOnly && CanPaste).As(TextCommand.Paste),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).SelectAll, SelectAllByFinger, isEnabled: () => _editor.Document.Length > 0 &&
                (_editor.SelectionStart > 0 || _editor.SelectionEnd < _editor.Document.Length)).As(TextCommand.SelectAll),
        ];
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

    private bool CanPaste => Host?.Clipboard is { HasText: not false };

    private MenuEntry[] EditMenuItems()
    {
        bool secret = _editor.IsPassword;
        bool readOnly = _editor.IsReadOnly;
        return
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Cut, () => PerformCommand(TextCommand.Cut, false), isEnabled: () => _editor.HasSelection && !secret && !readOnly),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Copy, () => PerformCommand(TextCommand.Copy, false), isEnabled: () => _editor.HasSelection && !secret),
            .. CanPaste
                ? new[] { UI.MenuFlyoutItem(() => ControlStrings.At(this).Paste, () => PerformCommand(TextCommand.Paste, false), isEnabled: () => !readOnly) }
                : Array.Empty<MenuEntry>(),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).Undo, () => PerformCommand(TextCommand.Undo, false), isEnabled: () => _editor.CanUndo && !readOnly),
            UI.MenuFlyoutItem(() => ControlStrings.At(this).SelectAll, () => PerformCommand(TextCommand.SelectAll, false), isEnabled: () => _editor.Document.Length > 0),
        ];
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
