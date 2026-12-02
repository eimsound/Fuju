using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

public sealed partial class TextEditorNode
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
        if (!_handlesShown)
            return;
        _handlesShown = false;
        _draggedHandle = null;
        if (Host is { } host)
            SelectionHandleLayer.Find(host)?.Detach(this);
    }

    /// <summary>
    /// Where the point of a handle goes, in window coordinates: below the line at that end of the selection. False when
    /// that end is out of sight: scrolled out of the box, or out of a container around it that clips.
    /// </summary>
    private bool TryGetHandleTip(bool start, out Point tip)
    {
        tip = default;
        if (!_handlesShown || !IsFocused || !_editor.HasSelection || Host is null)
            return false;
        Rect caret = _editor.Layout.CaretRect(start ? _editor.SelectionStart : _editor.SelectionEnd, upstream: !start, _scrollY);
        Size viewport = _viewport.Size;
        float x = (float)caret.X - _scrollX;
        if (x < -0.5f || x > viewport.Width + 0.5f || caret.Bottom <= 0 || caret.Y >= viewport.Height)
            return false;

        Edges padding = ResolvedPadding;
        Rect box = BoundsInWindow;
        float scale = ScaleToWindow();
        tip = new Point(box.X + ((ViewportLeft(padding, IsRightToLeft) + x) * scale), box.Y + ((TextTop(padding) + (float)caret.Bottom) * scale));
        float lineMiddle = tip.Y - ((float)caret.Height * scale / 2);
        for (Node? node = Parent; node is not null; node = node.Parent)
        {
            if (!node.ClipsContent)
                continue;
            Rect clip = node.BoundsInWindow;
            if (tip.X < clip.X - 0.5f || tip.X > clip.Right + 0.5f || lineMiddle < clip.Y || lineMiddle > clip.Bottom)
                return false;
        }

        return true;
    }

    private void BeginHandleDrag(SelectionHandle handle, Point position)
    {
        _draggedHandle = handle;
        _editMenu?.Close();

        // The finger holds the handle below the line; the point it moves is the line's middle, as far above the finger.
        Rect caret = _editor.Layout.CaretRect(handle.IsStart ? _editor.SelectionStart : _editor.SelectionEnd, !handle.IsStart, _scrollY);
        float lineMiddle = TextTop(ResolvedPadding) + (float)(caret.Y + (caret.Height / 2));
        _handleGrabY = PointerTracking.ToLocal(this, position).Y - lineMiddle;
    }

    private void DragHandle(SelectionHandle handle, Point position)
    {
        if (_draggedHandle != handle)
            return;
        Point local = ToView(new Point(position.X, position.Y - (_handleGrabY * ScaleToWindow())));
        int index = _editor.HitTest(local, out _, _scrollY);
        int start = _editor.SelectionStart, end = _editor.SelectionEnd;

        // A handle never passes the other one: the selection keeps at least one character.
        if (handle.IsStart)
            _editor.Select(end, Math.Min(index, TextBoundaries.PreviousGrapheme(_editor.Document, _editor.Breaker, end)));
        else
            _editor.Select(start, Math.Max(index, TextBoundaries.NextGrapheme(_editor.Document, _editor.Breaker, start)));
    }

    private void EndHandleDrag(SelectionHandle handle)
    {
        if (_draggedHandle != handle)
            return;
        _draggedHandle = null;

        // The edit menu comes back below the handle where the selection ends, as after the long press.
        if (!TryGetHandleTip(start: false, out Point tip))
            return;
        _editMenu ??= CreateEditMenu();
        _editMenu.OpenAt(new Point(tip.X, tip.Y + SelectionHandle.DropSize));
    }

    private float ScaleToWindow() => Size.Height > 0 ? BoundsInWindow.Height / Size.Height : 1f;

    /// <summary>
    /// The window's selection handles: an overlay above everything in the window (a handle hangs below its line, over
    /// whatever follows the box), placed after every layout at the ends of the selection of the text box that shows
    /// them, so they follow its scrolling and its containers'. One text box shows them at a time.
    /// </summary>
    private sealed class SelectionHandleLayer : WindowExtension
    {
        private static readonly WindowExtensionSlot<SelectionHandleLayer> s_slot = new();

        private readonly WindowHost _host;
        private readonly LayerRoot _root;
        private readonly SelectionHandle _start = new(isStart: true);
        private readonly SelectionHandle _end = new(isStart: false);
        private TextEditorNode? _editor;

        private SelectionHandleLayer(WindowHost host)
        {
            _host = host;
            _root = new LayerRoot(_start, _end);
        }

        public static SelectionHandleLayer Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static h => new SelectionHandleLayer(h));

        public static SelectionHandleLayer? Find(WindowHost host) => host.GetExtension(s_slot);

        public (Node Start, Node End)? ShownFor(TextEditorNode editor) =>
            _editor == editor && _start.IsVisible && _end.IsVisible ? (_start, _end) : null;

        public void Attach(TextEditorNode editor)
        {
            if (_editor is { } previous && previous != editor)
                previous.HideHandles();
            bool shown = _editor is not null;
            _editor = editor;
            _start.Owner = _end.Owner = editor;
            if (!shown)
                _host.ShowOverlay(_root, modal: false);
            Place(editor);
        }

        public void Detach(TextEditorNode editor)
        {
            if (_editor != editor)
                return;
            _editor = null;
            _start.Owner = _end.Owner = null;
            _start.IsVisible = _end.IsVisible = false;
            _host.RemoveOverlay(_root);
        }

        public override void OnAfterLayout()
        {
            if (_editor is not { } editor)
                return;
            if (editor.Host != _host)
                editor.HideHandles();
            else
                Place(editor);
        }

        private void Place(TextEditorNode editor)
        {
            Place(_start, editor);
            Place(_end, editor);
        }

        private static void Place(SelectionHandle handle, TextEditorNode editor)
        {
            bool shown = editor.TryGetHandleTip(handle.IsStart, out Point tip);
            if (handle.IsVisible != shown)
                handle.IsVisible = shown;
            if (shown)
                handle.SetPosition(new Point(tip.X - handle.TipX, tip.Y));
        }
    }

    /// <summary>The handles' overlay: the whole window, hit only where a handle is.</summary>
    private sealed class LayerRoot : Node
    {
        public LayerRoot(SelectionHandle start, SelectionHandle end)
        {
            AddChild(start);
            AddChild(end);
        }

        /// <inheritdoc/>
        protected internal override bool HitsContent(float x, float y) => false;

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            foreach (Node child in Children)
                child.Measure(pass, Constraints.Tight(new Size(SelectionHandle.TargetWidth, SelectionHandle.TargetHeight)));
            return constraints.Constrain(new Size(constraints.MaxWidth, constraints.MaxHeight));
        }
    }

    /// <summary>A selection handle: a teardrop below one end of a touch-made selection, dragged to move that end.</summary>
    internal sealed class SelectionHandle : Node, IPointerTracker, IActsForFocusedNode
    {
        // The drawn teardrop, and the node around it, larger to be easy to take with a finger.
        internal const float DropSize = 22;
        internal const float TargetWidth = 44;
        internal const float TargetHeight = 40;

        public SelectionHandle(bool isStart)
        {
            IsStart = isStart;
            NodeInput.Of(this).Focusability = Focusability.NotFocusable;
            IsVisible = false;
        }

        /// <summary>The text box whose selection it shows.</summary>
        public TextEditorNode? Owner { get; set; }

        /// <summary>Whether it is the start's handle, whose point is at its top right; the end's is at its top left.</summary>
        public bool IsStart { get; }

        /// <summary>Where the point is, across the node.</summary>
        public float TipX => IsStart ? ((TargetWidth + DropSize) / 2) : ((TargetWidth - DropSize) / 2);

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(TargetWidth, TargetHeight));

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            Color color = Host!.PaintEnvironment.Theme.Get(ThemeColors.SelectionBackground).WithAlpha(1);
            float r = DropSize / 2;
            var drop = new Rect((TargetWidth - DropSize) / 2, 0, DropSize, DropSize);
            context.FillQuad(drop, color, default, default, IsStart ? new CornerRadii(r, 0, r, r) : new CornerRadii(0, r, r, r));
        }

        bool IPointerTracker.TracksPointer => true;

        bool IPointerTracker.PreventsTouchScroll => true;

        void IPointerTracker.PointerPressed(Point position) => Owner?.BeginHandleDrag(this, position);

        void IPointerTracker.PointerMoved(Point position) => Owner?.DragHandle(this, position);

        bool IPointerTracker.PointerReleased(Point position)
        {
            Owner?.DragHandle(this, position); // Where the finger lifted, if it moved since the last move.
            Owner?.EndHandleDrag(this);
            return true;
        }

        void IPointerTracker.PointerCancelled() => Owner?.EndHandleDrag(this);
    }
}
