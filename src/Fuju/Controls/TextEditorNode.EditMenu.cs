using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public sealed partial class TextEditorNode
{
    private readonly Scope? _ownerScope;
    private readonly Action<ContextRequestedEventArgs> _editMenuHandler;
    private MenuBehaviour? _editMenu;
    private bool _touchPress;

    /// <summary>
    /// The edit menu (WinUI's <c>TextCommandBarFlyout</c>, as a menu): Cut, Copy, Paste, Undo and Select All. It opens
    /// where a context menu does: a secondary click, the menu key, or a long press, which first selects the word under
    /// the finger. A context menu the application gives the node itself replaces it.
    /// </summary>
    private void OnContextRequested(ContextRequestedEventArgs e)
    {
        if (!ReferenceEquals(InteractionState?.Input?.ContextRequested, _editMenuHandler) || !IsEffectivelyEnabled)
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
            if (e.Source == ContextRequestSource.Hold && !inSelection && _editor.Document.Length > 0)
            {
                (int start, int end) = _editor.WordAt(index);
                _editor.Select(start, end);
            }
            if (e.Source == ContextRequestSource.Hold)
                ShowHandles();
            else if (!inSelection)
            {
                _editor.Select(index, index, upstream);
            }
        }

        _editMenu ??= CreateEditMenu();
        if (e.Source == ContextRequestSource.Hold && e.Position is { } finger)
        {
            // Below the handles, which stay free to take; without them (the long press was in a selection already
            // ended out of sight) below the caret's line, the one under the finger, no lower than the box: the selection
            // it made stays in sight.
            if (TryGetHandleTip(start: false, out Point tip))
            {
                _editMenu.OpenAt(new Point(finger.X, tip.Y + SelectionHandle.DropSize));
                e.Handled = true;
                return;
            }

            Rect box = BoundsInWindow;
            float scale = Size.Height > 0 ? box.Height / Size.Height : 1f;
            float lineBottom = box.Y + (((ITextInputTarget)this).CaretBounds.Bottom * scale);
            float below = float.IsFinite(lineBottom) ? Math.Clamp(lineBottom, finger.Y, Math.Max(finger.Y, box.Bottom)) : finger.Y;
            _editMenu.OpenAt(new Point(finger.X, below));
            e.Handled = true;
            return;
        }

        _editMenu.OnContextRequested(e);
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
        ControlStrings strings = ControlStrings.CurrentUntracked;
        bool secret = _editor.IsPassword;
        bool readOnly = _editor.IsReadOnly;
        return
        [
            UI.MenuFlyoutItem(strings.Cut, () => PerformCommand(TextCommand.Cut, false), isEnabled: () => _editor.HasSelection && !secret && !readOnly),
            UI.MenuFlyoutItem(strings.Copy, () => PerformCommand(TextCommand.Copy, false), isEnabled: () => _editor.HasSelection && !secret),
            UI.MenuFlyoutItem(strings.Paste, () => PerformCommand(TextCommand.Paste, false), isEnabled: () => !readOnly),
            UI.MenuFlyoutItem(strings.Undo, () => PerformCommand(TextCommand.Undo, false), isEnabled: () => _editor.CanUndo && !readOnly),
            UI.MenuFlyoutItem(strings.SelectAll, () => PerformCommand(TextCommand.SelectAll, false), isEnabled: () => _editor.Document.Length > 0),
        ];
    }

    /// <summary>A tap: the caret goes where the finger lifted.</summary>
    private void PlaceCaretAt(Point window)
    {
        Point local = ToView(window);
        int index = _editor.HitTest(local, out bool upstream, _scrollY);
        _editor.Select(index, index, upstream);
    }
}
