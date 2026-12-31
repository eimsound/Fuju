using Fuju.Graphics;
using Fuju.Styling;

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
    /// <param name="root">The overlay's root. It must have no parent.</param>
    /// <param name="modal">Whether it blocks the input to everything below it and keeps focus inside it.</param>
    /// <param name="origin">
    /// The node the overlay is shown from (the button that opened a dialog), or <see langword="null"/> for the window. The
    /// overlay inherits what that node has as if it were placed below it: its theme, with every <c>.Theme(...)</c> above
    /// it, its language, its layout direction and the values provided above it (<see cref="ContextKey{T}"/>); what the
    /// overlay's own nodes set still applies over them. A theme, language or direction changed at or above the origin later
    /// reaches the overlay too, and every node of it paints again. If the origin leaves the tree first, the overlay keeps the theme it last had there and otherwise
    /// inherits from the window. Without an origin the overlay inherits from the window.
    /// </param>
    /// <exception cref="InvalidOperationException">The root is in a tree, or the origin is not in this window or is inside the root.</exception>
    public void ShowOverlay(Node root, bool modal, Node? origin) => Overlays.Show(root, modal, origin);

    /// <summary>Shows a tree over the window's content that inherits from the window; see <see cref="ShowOverlay(Node, bool, Node?)"/>.</summary>
    /// <param name="root">The overlay's root. It must have no parent.</param>
    /// <param name="modal">Whether it blocks the input to everything below it and keeps focus inside it.</param>
    public void ShowOverlay(Node root, bool modal) => Overlays.Show(root, modal, null);

    /// <summary>
    /// Removes an overlay: unmounts its tree; focus inside it goes back to where it was before. A root with an exit
    /// (<c>.Exit(...)</c>) stays painted, passive as <see cref="SetOverlayPassive"/> makes it, until the exit ends.
    /// </summary>
    public void RemoveOverlay(Node root) => Overlays.Dismiss(root);

    /// <summary>
    /// Makes an overlay that is going away (playing its exit) passive: still painted, but no longer hit, modal or holding
    /// focus, which goes back to where it was before it was shown.
    /// </summary>
    public void SetOverlayPassive(Node root) => Overlays.SetPassive(root);

    /// <summary>
    /// What <paramref name="subtree"/> passes on changed (its theme, or with <paramref name="text"/> its text settings or
    /// language): the overlays shown from inside it and the popups anchored in the window inherit it again.
    /// </summary>
    internal void OnSubtreeInheritedChanged(Node subtree, bool text)
    {
        if (_extensions is not { } ext)
            return;
        ext.ActiveLayers?.OnOriginChanged(subtree, text);
        ext.OnPopupsThemeChanged();
    }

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

    /// <summary>
    /// A subtree is about to move to another place in the window without being unmounted: a press or a drag in it ends,
    /// and what is hovered is found again once the frame is laid out. Focus stays.
    /// </summary>
    internal void OnSubtreeMoving(Node subtree)
    {
        if (subtree.IsAncestorOrSelf(_captured) || subtree.IsAncestorOrSelf(_trackerNode))
            CancelPress();
        if (subtree.IsAncestorOrSelf(_hovered))
            ClearInteraction(ref _hovered, hovered: true);
        if (_pointerBar is { } bar && subtree.IsAncestorOrSelf(bar))
        {
            bar.SetPointerOver(false);
            _pointerBar = null;
        }

        ContentMoved();
    }

    private static void ClearInteraction(ref Node? field, bool hovered)
    {
        Node? from = field;
        field = null;
        for (Node? node = from; node is not null; node = node.Parent)
        {
            if (node.InteractionState is { } interaction)
            {
                if (hovered)
                    interaction.SetHovered(node, false);
                else
                    interaction.IsPressed = false;
            }
        }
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

    /// <summary>An <c>Esc</c> that nothing in the window handled: whether an overlay goes on it.</summary>
    public virtual bool OnEscape() => false;

    /// <summary>The window is closing: every overlay goes.</summary>
    public abstract void CloseAll();

    /// <summary>
    /// What <paramref name="subtree"/> passes on changed (its theme, or with <paramref name="text"/> its text settings or
    /// language): an overlay shown from inside it inherits it again.
    /// </summary>
    public virtual void OnOriginChanged(Node subtree, bool text)
    {
    }
}

/// <summary>A window's overlays: see the remarks on <see cref="WindowHost"/>'s overlay part.</summary>
internal sealed class OverlayLayers(WindowHost host) : WindowLayers
{
    private readonly List<Node> _roots = [];
    private readonly List<bool> _modal = [];
    private readonly List<bool> _passive = [];
    private int _origins; // How many overlays were shown from a node.
    private Action<Node>? _exited;

    /// <summary>What an <c>Esc</c> left by the window does, once an area has been full screen in it.</summary>
    public Func<bool>? Escape { get; set; }

    public override bool OnEscape() => Escape is { } escape && escape();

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
    /// <param name="root">The overlay's root. It must have no parent.</param>
    /// <param name="modal">Whether it blocks the input to everything below it.</param>
    /// <param name="origin">The node it inherits from, or null for the window.</param>
    public void Show(Node root, bool modal, Node? origin = null) => Insert(root, modal, origin, _roots.Count);

    /// <summary>
    /// Shows a modal overlay just above the tree its origin is in, below what is shown over that tree already (a dialog,
    /// the toasts), but above the other overlays shown this way from it.
    /// </summary>
    public void ShowAtOrigin(Node root, Node origin)
    {
        Node tree = origin;
        while (tree.Parent is { } parent)
            tree = parent;
        int index = _roots.IndexOf(tree) + 1; // The page is in no overlay: at the bottom.
        while (index < _roots.Count && _roots[index].InheritsTextFromOrigin)
            index++;
        Insert(root, modal: true, origin, index);
    }

    private void Insert(Node root, bool modal, Node? origin, int index)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (root.IsExiting)
            Remove(root); // Shown again while its exit plays.
        if (root.Parent is not null || root.IsMounted)
            throw new InvalidOperationException("An overlay's root must not be in a tree.");
        if (origin is not null)
        {
            if (!origin.IsMounted || origin.Host != host)
                throw new InvalidOperationException("An overlay's origin must be in the window the overlay is shown in.");
            if (root.IsAncestorOrSelf(origin))
                throw new InvalidOperationException("An overlay cannot be shown from inside itself.");
            root.SetOrigin(origin);
            _origins++;
        }

        _roots.Insert(index, root);
        _modal.Insert(index, modal);
        _passive.Insert(index, false);
        root.Mount(host);
        host.InvalidatePaint();
        host.ScheduleLayout(root);
        host.ActiveSemantics?.OnOverlaysChanged();
    }

    /// <summary>Makes an overlay shown already inherit from another node (selection handles that move to another field).</summary>
    public void SetOrigin(Node root, Node? origin)
    {
        if (!_roots.Contains(root) || ReferenceEquals(root.LiveOrigin, origin))
            return;
        if (origin is not null && (!origin.IsMounted || origin.Host != host || root.IsAncestorOrSelf(origin)))
            throw new InvalidOperationException("An overlay's origin must be in its window and outside it.");
        bool had = root.SetOrigin(origin);
        _origins += (origin is not null ? 1 : 0) - (had ? 1 : 0);
        root.InvalidateInheritedText();
        root.InvalidateLayoutFromOutside();
        root.InvalidatePaint();
    }

    /// <summary>Removes an overlay after the exit its root has, if any.</summary>
    public void Dismiss(Node root)
    {
        if (root.IsExiting || !_roots.Contains(root))
            return;
        if (root.StyleDataOrNull is { Exit: not null })
        {
            SetPassive(root);
            if (root.TryBeginRootExit(_exited ??= Remove))
                return;
        }

        Remove(root);
    }

    /// <summary>Removes an overlay at once: unmounts its tree; focus inside it goes back to where it was before.</summary>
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
        if (root.SetOrigin(null))
            _origins--;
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
        PaintEnvironment environment = host.PaintEnvironment;
        for (int i = 0; i < _roots.Count; i++)
        {
            Node root = _roots[i];
            Theming.Theme theme = _origins > 0 ? root.RootTheme() : environment.Theme;
            if (ReferenceEquals(theme, environment.Theme))
            {
                root.PaintTree(context);
                continue;
            }

            // Shown from a node: painted with the theme there.
            PaintEnvironment.Saved saved = environment.Save();
            environment.Theme = theme;
            root.PaintTree(context);
            environment.Restore(saved);
        }
    }

    public override void OnOriginChanged(Node subtree, bool text)
    {
        if (_origins == 0)
            return;
        bool changed = false;
        for (int i = 0; i < _roots.Count; i++)
        {
            Node root = _roots[i];
            if (root.LiveOrigin is not { } origin || !subtree.IsAncestorOrSelf(origin))
                continue;
            if (text)
            {
                root.InvalidateInheritedText();
                root.InvalidateLayoutFromOutside();
            }

            // What the overlay inherits arrives from outside it, where no node of its own sees it change (in a page, the
            // node whose theme changed compares what it passes down): every node of it paints again, nodes between styled
            // ones too, and in a full frame, since a frame patched in place would enter the root with what it inherited before.
            root.InvalidatePaint();
            root.MarkDescendantsPaintDirty();
            changed = true;
        }

        if (changed)
            host.InvalidatePaint();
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
