using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

public sealed partial class TextEditorNode : ISelectionHandleOwner
{
    private bool _handlesShown;
    private SelectionHandle? _draggedHandle;
    private float _handleGrabY;

    /// <summary>The selection handles, while both are shown; for tests.</summary>
    internal (Node Start, Node End)? Handles =>
        _handlesShown && Host is { } host && SelectionHandleLayer.Find(host) is { } layer ? layer.ShownFor(this) : null;

    /// <summary>
    /// Shows the selection handles (Android's and iOS's teardrops at the selection's ends), for a selection a finger
    /// made: a long press or a double tap. Dragging one moves its end of the selection.
    /// </summary>
    private void ShowHandles()
    {
        if (!_editor.HasSelection || Host is not { } host)
            return;
        _handlesShown = true;
        SelectionHandleLayer.Of(host).Attach(this);
    }

    /// <summary>The selection changed some other way (a key, a mouse, an edit) or the box lost focus: the handles go.</summary>
    private void HideHandles()
    {
        _editBar?.Close(); // As does the edit bar.
        if (!_handlesShown)
            return;
        _handlesShown = false;
        _draggedHandle = null;
        if (Host is { } host)
            SelectionHandleLayer.Find(host)?.Detach(this);
    }

    Node ISelectionHandleOwner.HandleOwnerNode => this;

    void ISelectionHandleOwner.HideHandles() => HideHandles();

    /// <summary>A tap outside the box: the selection goes, the caret stays where the selection ended.</summary>
    void ISelectionHandleOwner.TappedElsewhere()
    {
        if (_editor.HasSelection)
            _editor.Select(_editor.Caret, _editor.Caret);
        HideHandles();
    }

    /// <inheritdoc cref="ISelectionHandleOwner.TryGetHandleTip"/>
    private bool TryGetHandleTip(bool start, out Point tip)
    {
        tip = default;
        if (!_handlesShown || !IsFocused || !_editor.HasSelection || Host is null)
            return false;
        Rect caret = _editor.CaretRect(start ? _editor.SelectionStart : _editor.SelectionEnd, upstream: !start, _scrollY, rangeEnd: !start);
        Size viewport = _viewport.Size;
        float x = (float)caret.X - _scrollX;
        if (x < -0.5f || x > viewport.Width + 0.5f || caret.Bottom <= 0 || caret.Y >= viewport.Height)
            return false;
        Edges padding = ResolvedPadding;
        var local = new Rect(ViewportLeft(padding, IsRightToLeft) + x, TextTop(padding) + (float)caret.Y, 1, (float)caret.Height);
        return SelectionHandleLayer.TipBelow(this, local, out tip);
    }

    bool ISelectionHandleOwner.TryGetHandleTip(bool start, out Point tip) => TryGetHandleTip(start, out tip);

    void ISelectionHandleOwner.BeginHandleDrag(SelectionHandle handle, Point position)
    {
        _draggedHandle = handle;
        _editMenu?.Close();

        // The finger holds the handle below the line; the point it moves is the line's middle, as far above the finger.
        Rect caret = _editor.CaretRect(handle.IsStart ? _editor.SelectionStart : _editor.SelectionEnd, !handle.IsStart, _scrollY, rangeEnd: !handle.IsStart);
        float lineMiddle = TextTop(ResolvedPadding) + (float)(caret.Y + (caret.Height / 2));
        _handleGrabY = PointerTracking.ToLocal(this, position).Y - lineMiddle;
    }

    void ISelectionHandleOwner.DragHandle(SelectionHandle handle, Point position)
    {
        if (_draggedHandle != handle)
            return;

        // The point the handle moves, the line's middle above the finger: held beyond an edge, the text scrolls on.
        var point = new Point(position.X, position.Y - (_handleGrabY * ScaleToWindow()));
        DragHandleTo(TrackEdge(point, _handleFollow ??= DragHandleTo));
    }

    private Action<Point>? _handleFollow;

    private void DragHandleTo(Point point)
    {
        if (_draggedHandle is not { } handle)
            return;
        _selectsAtEdge = IsEdgeScrolling;
        Point local = ToView(point, _selectsAtEdge);
        int index = _editor.HitTest(local, out _, _scrollY);
        int start = _editor.SelectionStart, end = _editor.SelectionEnd;

        // A handle never passes the other one: the selection keeps at least one character.
        if (handle.IsStart)
            _editor.Select(end, Math.Min(index, TextBoundaries.PreviousGrapheme(_editor.Document, _editor.Breaker, end)));
        else
            _editor.Select(start, Math.Max(index, TextBoundaries.NextGrapheme(_editor.Document, _editor.Breaker, start)));
        _selectsAtEdge = false;
    }

    void ISelectionHandleOwner.EndHandleDrag(SelectionHandle handle)
    {
        if (_draggedHandle != handle)
            return;
        _draggedHandle = null;
        StopEdgeScrolling();

        OpenEditBar(); // It comes back once the finger has lifted, if it had been closed.
    }

    private float ScaleToWindow() => Size.Height > 0 ? BoundsInWindow.Height / Size.Height : 1f;
}
