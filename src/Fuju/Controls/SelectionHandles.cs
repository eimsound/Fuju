using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

/// <summary>What shows selection handles: a text box, or a selection area (selectable text).</summary>
internal interface ISelectionHandleOwner
{
    /// <summary>The node the selection is in; a tap outside it lets the selection go.</summary>
    Node HandleOwnerNode { get; }

    /// <summary>
    /// Where the point of a handle goes, in window coordinates: below the line at that end of the selection. False when
    /// that end is out of sight: scrolled away, or out of a container around it that clips.
    /// </summary>
    bool TryGetHandleTip(bool start, out Point tip);

    /// <summary>A finger took a handle at a window position.</summary>
    void BeginHandleDrag(SelectionHandle handle, Point position);

    /// <summary>The finger holding a handle moved.</summary>
    void DragHandle(SelectionHandle handle, Point position);

    /// <summary>The finger let the handle go, or the system took the touch.</summary>
    void EndHandleDrag(SelectionHandle handle);

    /// <summary>The handles go (another owner shows them, the owner left the window).</summary>
    void HideHandles();

    /// <summary>A tap landed outside the owner, its handles and its edit bar: the selection goes, as on a phone.</summary>
    void TappedElsewhere();
}

/// <summary>
/// The window's selection handles: an overlay above everything in the window (a handle hangs below its line, over
/// whatever follows the text), placed after every layout at the ends of the selection of the owner that shows them, so
/// they follow its scrolling and its containers'. One owner shows them at a time.
/// </summary>
internal sealed class SelectionHandleLayer : WindowExtension
{
    private static readonly WindowExtensionSlot<SelectionHandleLayer> s_slot = new();

    private readonly WindowHost _host;
    private readonly LayerRoot _root;
    private readonly SelectionHandle _start = new(isStart: true);
    private readonly SelectionHandle _end = new(isStart: false);
    private ISelectionHandleOwner? _owner;

    private SelectionHandleLayer(WindowHost host)
    {
        _host = host;
        _root = new LayerRoot(_start, _end);
    }

    public static SelectionHandleLayer Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static h => new SelectionHandleLayer(h));

    public static SelectionHandleLayer? Find(WindowHost host) => host.GetExtension(s_slot);

    /// <summary>The handles, while an owner shows both; for tests.</summary>
    public (Node Start, Node End)? ShownFor(ISelectionHandleOwner owner) =>
        _owner == owner && _start.IsVisible && _end.IsVisible ? (_start, _end) : null;

    public void Attach(ISelectionHandleOwner owner)
    {
        if (_owner is { } previous && previous != owner)
            previous.HideHandles();
        bool shown = _owner is not null;
        _owner = owner;
        _start.Owner = _end.Owner = owner;
        // In the theme of the text they select.
        Node? origin = owner.HandleOwnerNode is { IsMounted: true } node && node.Host == _host ? node : null;
        if (!shown)
            _host.ShowOverlay(_root, modal: false, origin);
        else
            _host.Overlays.SetOrigin(_root, origin);
        Place(owner);
    }

    public void Detach(ISelectionHandleOwner owner)
    {
        if (_owner != owner)
            return;
        _owner = null;
        _start.Owner = _end.Owner = null;
        _start.IsVisible = _end.IsVisible = false;
        _host.RemoveOverlay(_root);
    }

    /// <summary>
    /// A finger's tap (a touch that lifted where it landed, no scroll) on <paramref name="target"/>: outside the owner it
    /// lets the selection go. A tap on the owner is its own to handle; one on the edit bar lands in the bar's popup.
    /// </summary>
    public void OnTap(Node? target)
    {
        if (_owner is not { } owner)
            return;
        Node node = owner.HandleOwnerNode;
        for (Node? n = target; n is not null; n = n.Parent)
        {
            if (n == node || n == _root)
                return;
        }

        owner.TappedElsewhere();
    }

    public override void OnAfterLayout()
    {
        if (_owner is not { } owner)
            return;
        if (owner.HandleOwnerNode.Host != _host)
            owner.HideHandles();
        else
            Place(owner);
    }

    private void Place(ISelectionHandleOwner owner)
    {
        Place(_start, owner);
        Place(_end, owner);
    }

    private static void Place(SelectionHandle handle, ISelectionHandleOwner owner)
    {
        bool shown = owner.TryGetHandleTip(handle.IsStart, out Point tip);
        if (handle.IsVisible != shown)
            handle.IsVisible = shown;
        if (shown)
            handle.SetPosition(new Point(tip.X - handle.TipX, tip.Y));
    }

    /// <summary>
    /// The point of a handle below a caret: <paramref name="caret"/>, in <paramref name="node"/>'s coordinates, at its
    /// bottom, in the window's. False when a container around the node that clips hides the caret's line.
    /// </summary>
    public static bool TipBelow(Node node, Rect caret, out Point tip)
    {
        Rect box = node.BoundsInWindow;
        float scale = node.Size.Height > 0 ? box.Height / node.Size.Height : 1f;
        tip = new Point(box.X + (caret.X * scale), box.Y + (caret.Bottom * scale));
        float lineMiddle = tip.Y - (caret.Height * scale / 2);
        for (Node? n = node.Parent; n is not null; n = n.Parent)
        {
            if (!n.ClipsContent)
                continue;
            Rect clip = n.BoundsInWindow;
            if (tip.X < clip.X - 0.5f || tip.X > clip.Right + 0.5f || lineMiddle < clip.Y || lineMiddle > clip.Bottom)
                return false;
        }

        return true;
    }
}

/// <summary>The handles' overlay: the whole window, hit only where a handle is.</summary>
internal sealed class LayerRoot : Node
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

    /// <summary>The text box or selection area whose selection it shows.</summary>
    public ISelectionHandleOwner? Owner { get; set; }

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

    bool IPointerTracker.PreventsPan(PointerType pointer) => true;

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
