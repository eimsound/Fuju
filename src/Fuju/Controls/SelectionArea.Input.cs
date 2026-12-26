using Fuju.Animation;
using Fuju.Editing;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

// The pointer and the keyboard: a press, a drag (scrolling a container whose edge the pointer is held beyond), double
// and triple clicks, Shift with a click or the movement keys, select-all and copy. A finger selects as on a phone: its
// press may be a scroll and changes nothing; a tap clears the selection, a double tap or a long press selects a word
// with a handle at each end and opens the edit bar (Copy, Select All) above it (SelectionArea.Finger.cs).
public sealed partial class SelectionArea : IPointerTracker
{
    private SelectionEndpoint _dragStart;
    private SelectionEndpoint _dragEnd;
    private int _granularity;
    private bool _dragging;
    private bool _dragMoved;
    private SelectionArea? _pressedFor;
    private EdgeScroller? _edge;
    private bool _touchTap;

    /// <summary>Sets up the area's node: focusable but no Tab stop, the text cursor over its text, its keys, presses and Copy action.</summary>
    internal void Install()
    {
        NodeInput input = NodeInput.Of(_node);
        input.Focusability = Focusability.Focusable;
        // Not a Tab stop, as WinUI's selectable TextBlock is not (TextBlock is no Control and takes focus only for the
        // selection a press makes); .TabStop(true) makes it one, in either order.
        if (!input.TabStopSet)
            input.SkipsTab = true;
        NodeInput.AddBehaviorKeyDown(_node, OnKeyDown);
        input.HasCursor = true;
        input.Cursor = CursorShape.Text;
        input.CursorCondition = TextCursor.Instance;
        _node.Interaction.Tracker = this;
        _node.AccessibleAction(static () => ControlStrings.Current.Copy, CopyFromAction); // Kept only where accessibility is (a trimmed switch).
        input.ContextRequested += OnContextRequested;
        input.FocusChanged += focused =>
        {
            if (!focused)
                HideHandles();
        };
        ContextRequests.Install();
    }

    /// <summary>A long press selects the word under the finger.</summary>
    private void OnContextRequested(ContextRequestedEventArgs e)
    {
        if (e.Source != ContextRequestSource.Hold || e.Position is not { } at || _node.Host is not { } host)
            return;
        SelectionArea area = Effective;
        if (!area.SelectWordAt(host, at))
            return;
        e.Handled = true;
        if (_pressedFor == area)
        {
            // The finger goes on: dragging it extends the selection by words, as on a phone.
            area._dragging = area._byFinger = true;
            area._dragMoved = false;
            e.KeepsPress = true;
        }
    }

    /// <summary>Selects the word at a window position, as a finger does; false where there is no text.</summary>
    private bool SelectWordAt(WindowHost host, Point position)
    {
        if (!Locate(position, out Node participant, out int offset) || !PositionOf(participant, offset, out SelectionEndpoint at))
            return false;
        _node.Focus(FocusOrigin.Pointer);
        _granularity = 2;
        (int start, int end) = GranuleAt(participant, offset);
        _dragStart = at.WithOffset(start);
        _dragEnd = at.WithOffset(end);
        _byFinger = true;
        SetEndpoints(_dragStart, _dragEnd, SelectionChangeReason.User);
        _byFinger = false;
        _dragging = false;
        _touchTap = false; // The finger that held lifts without clearing what it selected.
        ShowHandles();
        OpenEditBar();
        return true;
    }

    /// <summary>Sets whether the area makes way for one around it; see <see cref="Joins"/>.</summary>
    internal void SetJoins(bool joins) => _joins = joins;

    private void CopyFromAction() => Effective.Copy();

    // ---- The pointer ----

    bool IPointerTracker.TracksPointer => true;

    bool IPointerTracker.PreventsPan(PointerType pointer) => _pressedFor is { _dragging: true };

    void IPointerTracker.PointerPressed(Point position)
    {
    }

    void IPointerTracker.PointerPressed(in PointerEvent pointerEvent)
    {
        // Text made selectable inside an area is part of that area, which takes the press.
        SelectionArea area = Effective;
        _pressedFor = area;
        area.Press(pointerEvent);
    }

    void IPointerTracker.PointerMoved(Point position) => _pressedFor?.Drag(position);

    bool IPointerTracker.PointerReleased(Point position)
    {
        SelectionArea? area = _pressedFor;
        _pressedFor = null;
        if (area is not null)
            area._byFinger = false;
        if (area is not null && area._touchTap)
        {
            // A finger that lifted as a tap, not a scroll: the selection goes, as a click's would.
            area._touchTap = false;
            if (area._node.Host is { } host && area.Locate(position, out Node participant, out int offset) &&
                area.PositionOf(participant, offset, out SelectionEndpoint at))
            {
                area._node.Focus(FocusOrigin.Pointer);
                area.SetEndpoints(at, at, SelectionChangeReason.User);
            }

            return false;
        }

        return area is not null && area.Release();
    }

    void IPointerTracker.PointerCancelled()
    {
        if (_pressedFor is { } area)
            area._touchTap = area._byFinger = false;
        _pressedFor?.Release();
        _pressedFor = null;
    }

    private void Press(in PointerEvent pointerEvent)
    {
        if (_node.Host is not { } host)
            return;

        // A press on a control inside the area (a link, a button) is a click, and an excluded block takes none.
        for (Node? n = host.PointerTarget; n is not null && n != _node; n = n.Parent)
        {
            if (TakesPresses(n) || n.SelectionMarker is NodeSelection { Excluded: true })
                return;
        }

        _touchTap = false;
        if (TouchScroll.Pans(pointerEvent.PointerType))
        {
            // A finger landing (or a pen's tip, which pans as a finger does) may be a scroll, so it changes nothing; it lifts as a tap (PointerReleased) or is taken
            // by a scroll (PointerCancelled). A second tap selects the word, which the finger then does not drag.
            if (pointerEvent.ClickCount < 2)
                _touchTap = true;
            else
                SelectWordAt(host, pointerEvent.Position);
            return;
        }

        if (!Locate(pointerEvent.Position, out Node participant, out int offset) || !PositionOf(participant, offset, out SelectionEndpoint at))
            return;
        _node.Focus(FocusOrigin.Pointer);
        _granularity = Math.Clamp(pointerEvent.ClickCount, 1, 3);
        _dragging = true;
        _dragMoved = false;
        if (_granularity == 1)
        {
            // Shift extends from the anchor, which holds its place in a list's item however far the list has scrolled.
            bool extend = (pointerEvent.Modifiers & KeyModifiers.Shift) != 0;
            SelectionEndpoint anchor = !extend ? at : _focus.Node is not null ? _anchor : AreaStart();
            SetEndpoints(anchor, at, SelectionChangeReason.User);
            _dragStart = _dragEnd = _anchor;
            return;
        }

        (int start, int end) = GranuleAt(participant, offset);
        _dragStart = at.WithOffset(start);
        _dragEnd = at.WithOffset(end);
        SetEndpoints(_dragStart, _dragEnd, SelectionChangeReason.User);
    }

    private void Drag(Point position)
    {
        if (!_dragging)
            return;
        ExtendTo((_edge ??= new EdgeScroller(_node, ExtendTo)).Track(position, _dragStart.Node));
    }

    private bool Release()
    {
        bool moved = _dragging && _dragMoved;
        _dragging = false;
        _dragStart = _dragEnd = default;
        StopEdgeScrolling();
        return moved; // A drag that selected clicks nothing around the area.
    }

    /// <summary>Extends the selection to the position under a point, by the unit the press chose.</summary>
    private void ExtendTo(Point position)
    {
        if (_dragStart.Node is null || !Locate(position, out Node participant, out int offset) ||
            !PositionOf(participant, offset, out SelectionEndpoint at))
        {
            return;
        }

        SelectionEndpoint focus = _focus;
        if (_granularity == 1)
        {
            if (_draggedHandle is not null && at.Equals(_dragStart))
                return; // A handle keeps the selection from closing up: it stops at the other end.
            SetEndpoints(_dragStart, at, SelectionChangeReason.User);
        }
        else
        {
            (int start, int end) = GranuleAt(participant, offset);
            if (Compare(at, _dragStart) < 0)
            {
                SetEndpoints(_dragEnd, at.WithOffset(start), SelectionChangeReason.User);
            }
            else
            {
                SelectionEndpoint to = at.WithOffset(end);
                SetEndpoints(_dragStart, Compare(to, _dragEnd) >= 0 ? to : _dragEnd, SelectionChangeReason.User);
            }
        }

        _dragMoved |= !_focus.Equals(focus);
    }

    /// <summary>The word or the paragraph (by the click count) around a position in a participant.</summary>
    private (int Start, int End) GranuleAt(Node node, int offset)
    {
        if (node is TextNode text)
            return _granularity == 2 ? SelectableText.WordAt(text, offset) : SelectableText.ParagraphAt(text, offset);
        ISelectionParticipant participant = ParticipantOf(node)!;
        (int start, int end) = _granularity == 2 ? participant.WordAt(offset) : participant.ParagraphAt(offset);
        int length = LengthOf(node);
        start = Math.Clamp(start, 0, length);
        return (start, Math.Clamp(end, start, length));
    }

    /// <summary>
    /// The position under a point, in window coordinates: in the participant under it, else in the participant nearest
    /// it (the one it is level with, then the nearest across), looking into containers from the deepest one under the
    /// point that the area takes part in.
    /// </summary>
    private bool Locate(Point window, out Node participant, out int offset)
    {
        participant = null!;
        offset = 0;
        Node? hit = _node.Host?.HitTest(window);
        Node? candidate = null, topBlocked = null;
        bool inside = false;
        for (Node? n = hit; n is not null; n = n.Parent)
        {
            if (n == _node)
            {
                inside = true;
                if (candidate is null && IsParticipant(n))
                    candidate = n;
                break;
            }

            if (IsBlocked(n))
            {
                topBlocked = n;
                candidate = null; // Text inside a button or an excluded block is not the area's.
            }
            else if (candidate is null && IsParticipant(n))
            {
                candidate = n;
            }
        }

        if (candidate is null)
        {
            Node start = inside ? topBlocked?.Parent ?? hit! : _node;
            candidate = Descend(start, window);
            if (candidate is null && start != _node)
                candidate = Descend(_node, window);
            if (candidate is null)
                return false;
        }

        participant = candidate;
        offset = HitTestIn(candidate, PointerTracking.ToLocal(candidate, window));
        return true;
    }

    /// <summary>Goes down from a node to the participant nearest a point, choosing at each level the nearest child that holds one.</summary>
    private Node? Descend(Node node, Point window)
    {
        for (int depth = 0; depth < 512; depth++)
        {
            if (IsParticipant(node) && (node == _node || !IsBlocked(node)))
                return node;
            Point origin = node.BoundsInWindow.Origin;
            Node? best = null;
            float bestY = float.PositiveInfinity, bestX = float.PositiveInfinity;
            Nearest(node, origin, window, ref best, ref bestY, ref bestX);
            if (best is null)
                return null;
            node = best;
        }

        return null;
    }

    /// <summary>The child of a container (looking through fragments) nearest a point that holds a participant.</summary>
    private static void Nearest(Node container, Point origin, Point window, ref Node? best, ref float bestY, ref float bestX)
    {
        ReadOnlySpan<Node> children = container.Children;
        for (int i = 0; i < children.Length; i++)
        {
            Node child = children[i];
            if (IsBlocked(child))
                continue;
            Point at = new(origin.X + child.Position.X, origin.Y + child.Position.Y);
            if (child.IsFragment)
            {
                Nearest(child, at, window, ref best, ref bestY, ref bestX);
                continue;
            }

            float top = at.Y, bottom = at.Y + child.Size.Height, left = at.X, right = at.X + child.Size.Width;
            float dy = window.Y < top ? top - window.Y : window.Y > bottom ? window.Y - bottom : 0;
            float dx = window.X < left ? left - window.X : window.X > right ? window.X - right : 0;
            if (dy > bestY || (dy == bestY && dx >= bestX) || FirstParticipant(child, forward: true) is null)
                continue;
            best = child;
            bestY = dy;
            bestX = dx;
        }
    }

    /// <summary>The position in a participant nearest a point in its own coordinates.</summary>
    private static int HitTestIn(Node participant, Point local)
    {
        if (participant is TextNode text)
            return SelectableText.HitTest(text, local);
        return Math.Clamp(ParticipantOf(participant)!.HitTest(local), 0, LengthOf(participant));
    }

    // ---- Scrolling while the pointer is held beyond an edge ----

    private void StopEdgeScrolling() => _edge?.Stop();

    /// <summary>Whether a container is being scrolled because the pointer is held beyond its edge, for tests.</summary>
    internal bool IsEdgeScrolling => _edge?.IsScrolling ?? false;

    // ---- Keys ----

    private void OnKeyDown(KeyEventArgs args)
    {
        if (args.Handled || args.Kind != KeyEventKind.Down || Effective != this)
            return; // Text made selectable inside an area leaves its keys to that area, further up.
        TextKeyBindings keys = TextKeyBindings.For(args.EditingConvention);
        if (!keys.TryMatch(args.Event, out TextKeyBinding binding))
            return;
        switch (binding.Command)
        {
            case TextCommand.SelectAll:
                SelectAll(SelectionChangeReason.User);
                break;
            case TextCommand.Copy:
                Copy();
                break;
            case TextCommand.MoveLeft or TextCommand.MoveRight when binding.ExtendsSelection:
                Extend(SelectionMovement.Character, binding.Command == TextCommand.MoveRight);
                break;
            case TextCommand.MoveWordLeft or TextCommand.MoveWordStartLeft or TextCommand.MoveWordRight or TextCommand.MoveWordEndRight when binding.ExtendsSelection:
            {
                bool right = binding.Command is TextCommand.MoveWordRight or TextCommand.MoveWordEndRight;
                Extend(keys.Convention == TextEditingConvention.Mac ? SelectionMovement.WordEnd : SelectionMovement.Word, right);
                break;
            }

            case TextCommand.MoveUp or TextCommand.MoveDown when binding.ExtendsSelection:
                ExtendByLine(binding.Command == TextCommand.MoveDown);
                break;
            case TextCommand.MoveLineStart or TextCommand.MoveParagraphStart when binding.ExtendsSelection:
                ExtendInParagraph(forward: false);
                break;
            case TextCommand.MoveLineEnd or TextCommand.MoveParagraphEnd when binding.ExtendsSelection:
                ExtendInParagraph(forward: true);
                break;
            case TextCommand.MoveDocumentStart when binding.ExtendsSelection:
                ExtendToEdge(forward: false);
                break;
            case TextCommand.MoveDocumentEnd when binding.ExtendsSelection:
                ExtendToEdge(forward: true);
                break;
            default:
                return;
        }

        args.Handled = true;
    }


    /// <summary>
    /// Moves the selection's focus by a movement in the direction of an arrow, crossing into the next participant at an
    /// edge. Crossing into a list item that is not built moves to its start (or end) and scrolls the list to it; an
    /// end in an item that is not built is scrolled to first, and the next press moves on from it.
    /// </summary>
    private void Extend(SelectionMovement movement, bool right)
    {
        SelectionEndpoint focus = _focus.Node is not null ? _focus : AreaStart();
        if (focus.Node is null)
            return;
        SelectionEndpoint anchor = _focus.Node is not null ? _anchor : focus;
        if (!ResolveLive(focus, out Node node, out int offset))
        {
            Reveal(focus);
            return;
        }

        bool forward = right != node.IsRightToLeft;
        int moved = MoveIn(node, offset, movement, forward);
        SelectionEndpoint next;
        if (moved != offset || !NextPosition(node, forward, out next))
        {
            if (!PositionOf(node, moved, out next))
                return;
        }

        SetEndpoints(anchor, next, SelectionChangeReason.User);
        Reveal(next);
    }

    /// <summary>
    /// Moves the selection's focus a line down or up, staying below (or above) where it is: to the next line of its
    /// text, else to the nearest line of the participant after (or before) it, else to the end (or the start) of the
    /// one it is in.
    /// </summary>
    private void ExtendByLine(bool down)
    {
        SelectionEndpoint focus = _focus.Node is not null ? _focus : AreaStart();
        if (focus.Node is null)
            return;
        SelectionEndpoint anchor = _focus.Node is not null ? _anchor : focus;
        if (!ResolveLive(focus, out Node node, out int offset))
        {
            Reveal(focus);
            return;
        }

        SelectionEndpoint next;
        Rect caret = CaretOf(node, offset);
        float y = down ? caret.Bottom + (caret.Height / 2) : caret.Y - (caret.Height / 2);
        if (node is TextNode && y > 0 && y < node.Size.Height)
        {
            if (!PositionOf(node, HitTestIn(node, new Point(caret.X, y)), out next))
                return;
        }
        else if (NextPosition(node, down, out next))
        {
            // The line of the next participant nearest this one, at the place across the caret is at.
            if (ResolveLive(next, out Node other, out _))
            {
                float x = node.BoundsInWindow.X + caret.X - other.BoundsInWindow.X;
                if (!PositionOf(other, HitTestIn(other, new Point(x, down ? 0 : other.Size.Height)), out next))
                    return;
            }
        }
        else if (!PositionOf(node, down ? LengthOf(node) : 0, out next))
        {
            return;
        }

        SetEndpoints(anchor, next, SelectionChangeReason.User);
        Reveal(next);
    }

    private static Rect CaretOf(Node node, int offset) =>
        node is TextNode text ? SelectableText.CaretRect(text, offset) : new Rect(0, 0, node.Size.Width, node.Size.Height);

    private void ExtendInParagraph(bool forward)
    {
        SelectionEndpoint focus = _focus.Node is not null ? _focus : AreaStart();
        if (focus.Node is null)
            return;
        SelectionEndpoint anchor = _focus.Node is not null ? _anchor : focus;
        if (!ResolveLive(focus, out Node node, out int offset))
        {
            Reveal(focus);
            return;
        }

        if (!PositionOf(node, MoveIn(node, offset, SelectionMovement.Paragraph, forward), out SelectionEndpoint next))
            return;
        SetEndpoints(anchor, next, SelectionChangeReason.User);
        Reveal(next);
    }

    private void ExtendToEdge(bool forward)
    {
        if (FirstUnit(_node, forward: !forward) is not { } edge) // The last unit going forward, the first going back.
            return;
        SelectionEndpoint anchor = _focus.Node is not null ? _anchor : AreaStart();
        SelectionEndpoint next = EdgeOf(edge, forward: !forward);
        SetEndpoints(anchor, next, SelectionChangeReason.User);
        Reveal(next);
    }

    private static int MoveIn(Node participant, int position, SelectionMovement movement, bool forward)
    {
        int length = LengthOf(participant);
        int moved = participant is TextNode text
            ? SelectableText.Move(text, position, movement, forward)
            : ParticipantOf(participant)!.Move(position, movement, forward);
        return Math.Clamp(moved, 0, length);
    }

    /// <summary>
    /// Scrolls the containers around a position vertically so that it is in view, as a moving caret is kept; a position
    /// in a list item that is not built scrolls the list to the item.
    /// </summary>
    private void Reveal(in SelectionEndpoint at)
    {
        if (ResolveLive(at, out Node participant, out int offset))
        {
            RevealLive(participant, offset);
            return;
        }

        // The first list on the way down whose item is not built is scrolled to it.
        if (!at.InList || !Contains(at.Node!))
            return;
        var list = (ListNode)at.Node!;
        for (int level = 0; level < at.Depth; level++)
        {
            int index = at.IndexAt(level);
            if ((uint)index >= (uint)list.Count)
                return;
            if (list.LiveItemNode(index) is not { } item)
            {
                list.ScrollToIndex(index, ScrollAlignment.Nearest);
                return;
            }

            if (level + 1 >= at.Depth || UnitAt(item, at.SlotAt(level)) is not ListNode nested)
                return;
            list = nested;
        }
    }

    private static void RevealLive(Node node, int offset)
    {
        Rect local = CaretOf(node, offset);
        Point origin = node.BoundsInWindow.Origin;
        float top = origin.Y + local.Y, bottom = top + local.Height;
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (n is not Scroller scroller || (scroller.Axes & ScrollAxes.Vertical) == 0)
                continue;
            Rect box = scroller.BoundsInWindow;
            float delta = top < box.Y ? top - box.Y : bottom > box.Bottom ? MathF.Min(bottom - box.Bottom, top - box.Y) : 0;
            if (delta == 0)
                continue;
            float before = scroller.CurrentOffsetUntracked.Y;
            scroller.ScrollBy(0, delta);
            float moved = scroller.CurrentOffsetUntracked.Y - before;
            top -= moved;
            bottom -= moved;
        }
    }

    /// <summary>The text cursor over the area's participants only, not over its gaps, controls or excluded parts.</summary>
    private sealed class TextCursor : CursorCondition
    {
        public static readonly TextCursor Instance = new();

        public override bool Applies(Node source, Node owner)
        {
            bool participant = false;
            for (Node? n = source; n is not null; n = n.Parent)
            {
                if (IsParticipant(n))
                    participant = true;
                if (n == owner)
                    return participant;
                if (TakesPresses(n) || n.SelectionMarker is NodeSelection { Excluded: true })
                    return false;
            }

            return false;
        }
    }
}
