using Fuju.Graphics;

namespace Fuju;

/// <summary>Overlay layers: trees drawn inside the window above its content (a dialog and its smoke, toasts).</summary>
/// <remarks>
/// <para>
/// An overlay is a tree of its own, mounted in the window and laid out over the whole of its content, painted after the
/// content in the same scene and hit before it. Overlays are stacked in the order they were shown. A <i>modal</i> overlay
/// takes every pointer event that reaches the window, whether it hits one of its nodes or not, so nothing below it can be
/// hovered, pressed or scrolled; <c>Tab</c> traversal and window-wide shortcuts are limited to the topmost modal overlay;
/// and focus that was outside it when it was shown comes back there when it goes (through the focus history, as when any
/// subtree holding focus is removed). A non-modal overlay is hit only where its nodes are, not where its root is
/// transparent, so a toast's layer lets presses beside the toast through.
/// </para>
/// <para>
/// An application that shows no overlay pays for none of this: the host reaches it through the abstract
/// <see cref="WindowLayers"/>, whose one implementation only the overlay controls create.
/// </para>
/// </remarks>
public sealed partial class WindowHost
{
    /// <summary>
    /// The roots of the window's overlays (a dialog with its smoke, the toasts), bottom first, for tools that look at
    /// everything the window shows (<c>UITest</c>, accessibility).
    /// </summary>
    public ReadOnlySpan<Node> OverlayRoots => _extensions is { } ext ? ext.OverlayRoots : default;

    /// <summary>
    /// Shows a tree over the window's content, as a dialog or a toast is: mounts it in the window, lays it out over the
    /// whole content in the next frame and paints it above everything shown before.
    /// </summary>
    /// <param name="root">The overlay's root. It must have no parent; it takes the window's layout direction unless it sets its own.</param>
    /// <param name="modal">Whether it blocks the input to everything below it and keeps focus inside it.</param>
    public void ShowOverlay(Node root, bool modal) => Overlays.Show(root, modal);

    /// <summary>Removes an overlay: unmounts its tree; focus inside it goes back to where it was before.</summary>
    public void RemoveOverlay(Node root) => Overlays.Remove(root);

    /// <summary>
    /// Makes an overlay that is going away (playing its exit) passive: still painted, but no longer hit, modal or holding
    /// focus, which goes back to where it was before it was shown.
    /// </summary>
    public void SetOverlayPassive(Node root) => Overlays.SetPassive(root);

    /// <summary>The window's overlays, created on first use.</summary>
    internal OverlayLayers Overlays => (OverlayLayers)(EnsureExtensions().Layers ??= new OverlayLayers(this));

    /// <summary>The window's overlays, if it ever showed one.</summary>
    internal WindowLayers? Layers => _extensions?.ActiveLayers;

    /// <summary>
    /// The root that <c>Tab</c> traversal and window-wide shortcuts search when focus is in no containing scope: the
    /// topmost modal overlay, if one is shown, else the content.
    /// </summary>
    internal Node? FocusRoot => _extensions?.ModalRoot ?? _root;

    /// <summary>The top-level window this one belongs to: itself, or for a popup the window its chain of owners starts at.</summary>
    public WindowHost TopLevel
    {
        get
        {
            WindowHost host = this;
            while (host.Owner is { } owner)
                host = owner;
            return host;
        }
    }

    /// <summary>
    /// A subtree that may hold focus, hover or capture is about to be removed while it has no parent (an overlay's root):
    /// what pointed into it moves out, and focus goes back through the history.
    /// </summary>
    internal void OnRootRemoving(Node root)
    {
        Input.OnSubtreeRemoving(root, null);
        if (root.IsAncestorOrSelf(_hovered))
            ClearInteraction(ref _hovered, hovered: true);
        if (root.IsAncestorOrSelf(_captured))
            ClearInteraction(ref _captured, hovered: false);
        if (_trackerNode is { } tracking && root.IsAncestorOrSelf(tracking))
            CancelTracker();
        if (_pointerBar is { } bar && root.IsAncestorOrSelf(bar))
            _pointerBar = null;
    }

    private static void ClearInteraction(ref Node? field, bool hovered)
    {
        for (Node? node = field; node is not null; node = node.Parent)
        {
            if (node.InteractionState is { } interaction)
            {
                if (hovered)
                    interaction.IsHovered = false;
                else
                    interaction.IsPressed = false;
            }
        }

        field = null;
    }
}

/// <summary>What a window host asks of its overlays; implemented by <see cref="OverlayLayers"/>.</summary>
internal abstract class WindowLayers
{
    /// <summary>How many overlays are shown.</summary>
    public abstract int Count { get; }

    /// <summary>The topmost modal overlay's root, if any.</summary>
    public abstract Node? ModalRoot { get; }

    /// <summary>The overlays' roots, bottom first.</summary>
    public virtual ReadOnlySpan<Node> RootsSpan => default;

    /// <summary>Lays out the overlays that need it over the window's content.</summary>
    public abstract void Layout(LayoutPass pass, Size size);

    /// <summary>Paints the overlays, bottom first, after the window's content.</summary>
    public abstract void Paint(PaintContext context);

    /// <summary>
    /// Hit tests the overlays, topmost first: whether one of them takes the point, and the node hit (which is
    /// <see langword="null"/> where a modal overlay takes a point none of its nodes covers).
    /// </summary>
    public abstract bool TryHitTest(Point point, out Node? hit);

    /// <summary>The window is closing: every overlay goes.</summary>
    public abstract void CloseAll();
}

/// <summary>A window's overlays: see the remarks on <see cref="WindowHost"/>'s overlay part.</summary>
internal sealed class OverlayLayers(WindowHost host) : WindowLayers
{
    private readonly List<Node> _roots = [];
    private readonly List<bool> _modal = [];
    private readonly List<bool> _passive = [];

    public override int Count => _roots.Count;

    public override Node? ModalRoot
    {
        get
        {
            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                if (_modal[i] && !_passive[i])
                    return _roots[i];
            }

            return null;
        }
    }

    /// <summary>The overlays' roots, bottom first, for tests.</summary>
    public List<Node> Roots => _roots;

    public override ReadOnlySpan<Node> RootsSpan => System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_roots);

    /// <summary>
    /// Shows a tree over the window's content: mounts it in the window, lays it out over the whole content in the next
    /// frame and paints it above everything shown before.
    /// </summary>
    /// <param name="root">The overlay's root. It must have no parent; it takes the window's layout direction unless it sets its own.</param>
    /// <param name="modal">Whether it blocks the input to everything below it.</param>
    public void Show(Node root, bool modal)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (root.Parent is not null || root.IsMounted)
            throw new InvalidOperationException("An overlay's root must not be in a tree.");
        _roots.Add(root);
        _modal.Add(modal);
        _passive.Add(false);
        root.Mount(host);
        host.InvalidatePaint();
        host.ScheduleLayout(root);
        host.ActiveSemantics?.OnOverlaysChanged();
    }

    /// <summary>Removes an overlay: unmounts its tree; focus inside it goes back to where it was before.</summary>
    public void Remove(Node root)
    {
        int index = _roots.IndexOf(root);
        if (index < 0)
            return;
        host.OnRootRemoving(root);
        _roots.RemoveAt(index);
        _modal.RemoveAt(index);
        _passive.RemoveAt(index);
        root.Unmount();
        host.InvalidatePaint();
        host.ActiveSemantics?.OnOverlaysChanged();
    }

    /// <summary>
    /// Makes an overlay that is going away (playing its exit) passive: still painted, but no longer hit, modal or holding
    /// focus, which goes back to where it was before it was shown.
    /// </summary>
    public void SetPassive(Node root)
    {
        int index = _roots.IndexOf(root);
        if (index < 0 || _passive[index])
            return;
        _passive[index] = true;
        host.OnRootRemoving(root);
        host.ActiveSemantics?.OnOverlaysChanged();
    }

    public override void Layout(LayoutPass pass, Size size)
    {
        var constraints = Constraints.Tight(size);
        for (int i = 0; i < _roots.Count; i++)
        {
            Node root = _roots[i];
            if (!root.NeedsLayout && root.LastConstraints == constraints)
                continue;
            pass.Run(root, constraints);
            root.SetPosition(default);
        }
    }

    public override void Paint(PaintContext context)
    {
        for (int i = 0; i < _roots.Count; i++)
            _roots[i].PaintTree(context);
    }

    public override bool TryHitTest(Point point, out Node? hit)
    {
        for (int i = _roots.Count - 1; i >= 0; i--)
        {
            if (_passive[i])
                continue;
            Node root = _roots[i];
            Node? found = root.HitTest(point.X, point.Y);
            if (found is not null && (found != root || _modal[i]))
            {
                hit = found;
                return true;
            }

            if (_modal[i])
            {
                hit = null;
                return true;
            }
        }

        hit = null;
        return false;
    }

    public override void CloseAll()
    {
        for (int i = _roots.Count - 1; i >= 0; i--)
        {
            if (i < _roots.Count)
                Remove(_roots[i]);
        }
    }
}
