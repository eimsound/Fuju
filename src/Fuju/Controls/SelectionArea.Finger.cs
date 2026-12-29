using Fuju.Controls;
using Fuju.Platform;

namespace Fuju;

// What a finger gets on selected text, as on a phone: a handle below each end of a selection it made (a long press, a
// double tap, Select All from the edit bar), which a finger drags to move that end, and the edit bar above it. A mouse,
// a key or the program changing the selection takes them away; so does a tap, here or anywhere else in the window.
public sealed partial class SelectionArea : ISelectionHandleOwner
{
    private TextEditBar? _editBar;
    private bool _handlesShown;
    private bool _byFinger; // The selection is changing by a finger: its handles stay.
    private SelectionHandle? _draggedHandle;
    private float _handleGrabY;

    /// <summary>The edit bar, once a finger has opened it; for tests.</summary>
    internal TextEditBar? EditBar => _editBar;

    /// <summary>The selection handles, while both are shown; for tests.</summary>
    internal (Node Start, Node End)? Handles =>
        _handlesShown && _node.Host is { } host && SelectionHandleLayer.Find(host) is { } layer ? layer.ShownFor(this) : null;

    Node ISelectionHandleOwner.HandleOwnerNode => _node;

    private void ShowHandles()
    {
        if (!HasSelection || _node.Host is not { } host)
            return;
        _handlesShown = true;
        SelectionHandleLayer.Of(host).Attach(this);
    }

    /// <summary>The handles go, and the edit bar with them.</summary>
    private void HideHandles()
    {
        _editBar?.Close();
        if (!_handlesShown)
            return;
        _handlesShown = false;
        _draggedHandle = null;
        if (_node.Host is { } host)
            SelectionHandleLayer.Find(host)?.Detach(this);
    }

    void ISelectionHandleOwner.HideHandles() => HideHandles();

    void ISelectionHandleOwner.TappedElsewhere() => Clear();

    bool ISelectionHandleOwner.TryGetHandleTip(bool start, out Point tip)
    {
        tip = default;
        return _handlesShown && HasSelection && EndOf(start, out Node node, out Rect caret) &&
               SelectionHandleLayer.TipBelow(node, caret, out tip);
    }

    /// <summary>The caret at one end of the selection, in the coordinates of the participant it is in.</summary>
    private bool EndOf(bool start, out Node node, out Rect caret)
    {
        caret = default;
        if (!ResolveLive(start ? _start : _end, out node, out int offset))
            return false;
        caret = CaretOf(node, offset);
        return true;
    }

    void ISelectionHandleOwner.BeginHandleDrag(SelectionHandle handle, Point position)
    {
        _draggedHandle = handle;
        _byFinger = true;

        // A drag by characters from the other end. The finger holds the handle below the line; the point it moves is
        // the line's middle, as far above the finger.
        _dragStart = _dragEnd = handle.IsStart ? _end : _start;
        _granularity = 1;
        _dragging = true;
        _dragMoved = false;
        _handleGrabY = 0;
        if (EndOf(handle.IsStart, out Node node, out Rect caret))
        {
            Rect box = node.BoundsInWindow;
            float scale = node.Size.Height > 0 ? box.Height / node.Size.Height : 1f;
            _handleGrabY = position.Y - (box.Y + ((caret.Y + (caret.Height / 2)) * scale));
        }
    }

    void ISelectionHandleOwner.DragHandle(SelectionHandle handle, Point position)
    {
        if (_draggedHandle == handle)
            Drag(new Point(position.X, position.Y - _handleGrabY));
    }

    void ISelectionHandleOwner.EndHandleDrag(SelectionHandle handle)
    {
        if (_draggedHandle != handle)
            return;
        _draggedHandle = null;
        _ = Release();
        _byFinger = false;
        OpenEditBar(); // It comes back once the finger has lifted, if it had been closed.
    }

    /// <summary>Opens the edit bar above the selection; it shows once the finger has lifted.</summary>
    private void OpenEditBar()
    {
        if (_editBar is null)
        {
            Scope.Activation activation = _ownerScope is { } scope ? scope.Enter() : Scope.EnterNone();
            try
            {
                _editBar = new TextEditBar(_node, EditBarCommands, SelectionInWindow);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        _editBar.Open();
    }

    private MenuEntry[] EditBarCommands()
    {
        MenuEntry[] items =
        [
            UI.MenuFlyoutItem(() => ControlStrings.At(_node).Copy, () => Copy(), isEnabled: () => HasSelection).As(TextCommand.Copy),
            UI.MenuFlyoutItem(() => ControlStrings.At(_node).SelectAll, SelectAllByFinger).As(TextCommand.SelectAll),
        ];
        return TextEditMenu.Build(items, isEditBar: true, CustomizeMenu);
    }

    /// <summary>Select All from the edit bar: the handles and the bar come back around the whole text.</summary>
    private void SelectAllByFinger()
    {
        _byFinger = true;
        SelectAll();
        _byFinger = false;
        ShowHandles();
        OpenEditBar();
    }

    /// <summary>
    /// The selection in the window, the part of it in sight, and below it the handles, which a bar placed below leaves
    /// free; <see langword="null"/> when none of it is in sight.
    /// </summary>
    private Rect? SelectionInWindow()
    {
        if (!HasSelection)
            return null;
        Rect? start = EndInWindow(start: true), end = EndInWindow(start: false);
        Rect bounds;
        if (start is { } a && end is { } b)
        {
            float left = Math.Min(a.X, b.X), top = Math.Min(a.Y, b.Y);
            bounds = new Rect(left, top, Math.Max(a.Right, b.Right) - left, Math.Max(a.Bottom, b.Bottom) - top);
        }
        else if ((start ?? end) is { } one)
        {
            bounds = one;
        }
        else
        {
            return null;
        }

        return _handlesShown ? new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height + SelectionHandle.DropSize) : bounds;
    }

    private Rect? EndInWindow(bool start) =>
        EndOf(start, out Node node, out Rect caret) && node.Host is not null ? TextEditBar.InWindow(node, caret) : null;
}
