using Fuju.Animation;
using Fuju.Input;

namespace Fuju.Fluent;

// The entries as the view holds them: read from the source, found by key, opened and closed, selected.
public sealed partial class NavigationViewNode
{
    private readonly Scope _scope = new(Scope.Current);
    private readonly Dictionary<object, NavNode> _nodes = [];
    private readonly HashSet<object> _expandedKeys = [];
    private readonly NavLevel[] _levels = [new(null, 0), new(null, 1)];

    // Changes with every level read and every item opened or closed: one signal, so that a long source needs none per item.
    private readonly Signal<int> _structure = new(0);
    private int _reads;
    private readonly List<NavReveal> _reveals = []; // The levels opening and closing, one under another after it.
    private Func<object, IEnumerable<object>>? _pathOf;
    private object? _firstSelected; // The item selected at the start, until it was brought into view.

    /// <summary>Whether an item with a key is open, showing those under it, as far as the pane has room for them; tracked.</summary>
    /// <typeparam name="TKey">The type of the view's keys: <see cref="string"/> for one made from arrays.</typeparam>
    /// <param name="key">The item's key.</param>
    /// <returns>Whether it is open; <see langword="false"/> also when no item has the key.</returns>
    public bool IsItemExpanded<TKey>(TKey key)
        where TKey : notnull
    {
        _ = _structure.Value;
        return Find(key) is { IsExpanded: true };
    }

    /// <summary>
    /// Opens or closes an item with others under it, as a click on it does but without selecting it. Of the application's
    /// own items the view remembers it by key, also for an item that comes later or comes back.
    /// </summary>
    /// <typeparam name="TKey">The type of the view's keys: <see cref="string"/> for one made from arrays.</typeparam>
    /// <param name="key">The item's key.</param>
    /// <param name="expanded">Whether it is to be open.</param>
    public void SetItemExpanded<TKey>(TKey key, bool expanded)
        where TKey : notnull
    {
        if (Find(key) is { } node)
        {
            if (Reactive.Untracked(() => _source.HasChildren(node)))
                SetExpanded(node, expanded);
        }
        else if (expanded)
        {
            _expandedKeys.Add(key);
        }
        else
        {
            _expandedKeys.Remove(key);
        }
    }

    /// <summary>
    /// Scrolls the pane so that an item with a key is in view, at the next layout, opening the items it is under. Its row
    /// need not have been made. Does nothing in top mode, whose bar does not scroll, and for an item the pane has not.
    /// </summary>
    /// <typeparam name="TKey">The type of the view's keys: <see cref="string"/> for one made from arrays.</typeparam>
    /// <param name="key">The item's key.</param>
    /// <param name="alignment">Where to put it; <see cref="ScrollAlignment.Nearest"/> scrolls only if it is out of view.</param>
    public void BringItemIntoView<TKey>(TKey key, ScrollAlignment alignment = ScrollAlignment.Nearest)
        where TKey : notnull
    {
        if (PaneMode == NavigationPaneMode.Top)
            return;
        if (Find(key) is null && !_source.TryLoad(_levels[0], key, this) && _pathOf is { } pathOf)
        {
            foreach (object ancestor in Reactive.Untracked(() => pathOf(key)))
            {
                if (Find(ancestor) is { } above)
                    Load(above);
            }
        }

        if (Find(key) is not { } node)
            return;
        for (NavNode? parent = node.Parent; parent is not null; parent = parent.Parent)
            SetExpanded(parent, true, animate: false);
        Reveal(node, alignment, focus: false);
    }

    /// <summary>
    /// Says where items are whose parents never opened, for a view with a <c>hasChildren</c> function, which reads children
    /// only as their item opens: the selected item then shows on the item it is under, and
    /// <see cref="BringItemIntoView"/> finds it.
    /// </summary>
    /// <typeparam name="TKey">The type of the view's keys.</typeparam>
    /// <param name="path">The keys of the items an item is under, the outermost first; tracked. None for one that is under none.</param>
    public void SetItemPath<TKey>(Func<TKey, IEnumerable<TKey>> path)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(path);
        _pathOf = key => key is TKey own ? path(own).Cast<object>() : [];
        Changed();
    }

    internal NavNode? Find(object key) => _nodes.GetValueOrDefault(key);

    internal void Register(NavNode node)
    {
        _nodes[node.Key] = node;
        node.IsExpanded = _expandedKeys.Contains(node.Key);
    }

    internal void Unregister(NavNode node)
    {
        if (_nodes.GetValueOrDefault(node.Key) == node)
            _nodes.Remove(node.Key);
        for (int i = _reveals.Count - 1; i >= 0; i--)
        {
            if (_reveals[i].Owner == node || _reveals[i].Holds(node))
                FinishReveal(_reveals[i]);
        }

        node.Scope?.Dispose();
        if (node.Children is not { } children)
            return;
        foreach (NavNode child in children.Nodes)
            Unregister(child);
    }

    /// <summary>Reads what is under an item, and again as its source changes.</summary>
    internal void Load(NavNode node)
    {
        if (node.Children is not null)
            return;
        var level = new NavLevel(node, node.Level.Section);
        node.Children = level;
        if (_source.IsFixed)
        {
            _source.Read(level, this);
            return;
        }

        node.Scope = new Scope(_scope);
        node.Scope.Run(() => Follow(level));
    }

    private void Follow(NavLevel level) => Effect.Start(() =>
    {
        _source.Read(level, this);
        _reads++;
        Changed();
    });

    private void Changed() => _structure.Value = _structure.Peek() + 1;

    private void ReadEntries()
    {
        if (_source.IsFixed)
        {
            _source.Read(_levels[0], this);
            _source.Read(_levels[1], this);
        }
        else
        {
            _scope.Run(() =>
            {
                Follow(_levels[0]);
                Follow(_levels[1]);

                // The selected item may be under one that never opened: read down to it, for the indicator to know where it is.
                object? sought = null;
                int soughtIn = -1;
                Effect.Start(() =>
                {
                    _ = _structure.Value;
                    object? key = _selectedKey();
                    if (key is null || Find(key) is not null || (soughtIn == _reads && key.Equals(sought)))
                        return;
                    Reactive.Untracked(() => _source.TryLoad(_levels[0], key, this) || _source.TryLoad(_levels[1], key, this));
                    sought = key;
                    soughtIn = _reads;
                });
            });
        }

        for (NavNode? node = Reactive.Untracked(SelectedNode)?.Parent; node is not null; node = node.Parent)
        {
            node.IsExpanded = true;
            _expandedKeys.Add(node.Key);
        }

        _firstSelected = PaneMode == NavigationPaneMode.Top ? null : Reactive.Untracked(_selectedKey);
    }

    /// <summary>
    /// Ours: WinUI leaves the item selected at the start where it is. It is brought into view once, when the source has it;
    /// a selection the application makes later moves nothing, and <see cref="BringItemIntoView"/> does.
    /// </summary>
    private void ShowFirstSelected()
    {
        if (_firstSelected is not { } first)
            return;
        if (!first.Equals(_selectedKey()))
            _firstSelected = null;
        else if (Highlighted() is { } node)
        {
            _firstSelected = null;
            if (_sought is null)
                Reveal(node, ScrollAlignment.Nearest, focus: false);
        }
    }

    private NavNode? SelectedNode()
    {
        _ = _structure.Value;
        if (_selectedKey() is not { } key)
            return null;
        if (Find(key) is { } found || _pathOf is not { } pathOf)
            return Find(key);
        NavNode? nearest = null;
        foreach (object ancestor in pathOf(key))
            nearest = Find(ancestor) ?? nearest;
        return nearest;
    }

    /// <summary>The item that is shown as selected: the selected one or, while it is not shown, the nearest it is under that is; tracked.</summary>
    private NavNode? Highlighted()
    {
        if (SelectedNode() is not { } node)
            return null;
        if (PaneMode == NavigationPaneMode.Top || (_tierSignal.Value != TierMinimal && !_isPaneOpen.Value))
            return node.Root();
        NavNode visible = node;
        for (NavNode? parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (!parent.IsExpanded)
                visible = parent;
        }

        return visible;
    }

    /// <summary>The row the selection indicator is on, or <see langword="null"/> while it is scrolled out of the pane.</summary>
    private Node? VisualItem()
    {
        if (Highlighted() is not { } node)
            return null;
        if (PaneMode != NavigationPaneMode.Top && !_showsNested.Value)
            node = node.Root(); // Those under it are about to be shown, as the pane opens.
        return node.Row is { IsMounted: true, IsEffectivelyVisible: true } row ? row : null;
    }

    private void SetExpanded(NavNode node, bool expanded, bool animate = true)
    {
        if (node.IsExpanded == expanded)
            return;
        if (expanded)
            Load(node);
        else if (_focused is { } focused && focused != node && node.IsAncestorOrSelf(focused) && HasFocus(focused))
            FocusItem(node);
        node.IsExpanded = expanded;
        if (expanded)
            _expandedKeys.Add(node.Key);
        else
            _expandedKeys.Remove(node.Key);

        if (_split is not null)
        {
            AnimationClock? clock = animate && node.IsBuilt && _showsNested.Peek() && WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion
                ? host.Clock
                : null;
            NavReveal? running = RevealOf(node);
            if (running is not null && clock is null)
            {
                FinishReveal(running);
            }
            else if (running is not null)
            {
                running.Reverse(clock!);
            }
            else if (clock is not null && node.Children is { Nodes.Count: > 0 })
            {
                var reveal = new NavReveal(this, node, expanded);
                int at = _reveals.FindIndex(r => r.Owner.Depth > node.Depth);
                _reveals.Insert(at < 0 ? _reveals.Count : at, reveal);
                reveal.Start(clock);
            }
        }

        Changed();
    }

    private NavReveal? RevealOf(NavNode owner)
    {
        foreach (NavReveal reveal in _reveals)
        {
            if (reveal.Owner == owner)
                return reveal;
        }

        return null;
    }

    private void FinishReveal(NavReveal reveal)
    {
        WindowHost?.Clock.Remove(reveal);
        EndReveal(reveal);
    }

    internal void EndReveal(NavReveal reveal)
    {
        if (!_reveals.Remove(reveal))
            return;
        foreach (NavNode node in reveal.Rows)
            (node.Host as NavRow)?.Again();
        Changed(); // The rest of a long list comes, or what closed goes.
    }

    /// <summary>Whether a level a node is in, or is under, is opening or closing.</summary>
    internal bool IsRevealing(NavNode node)
    {
        foreach (NavReveal reveal in _reveals)
        {
            if (reveal.Holds(node))
                return true;
        }

        return false;
    }

    /// <summary>How much of a row shows of the levels that open and close around it, those inside <paramref name="within"/> only if given.</summary>
    internal float RevealedHeight(NavNode node, NavReveal? within = null)
    {
        float height = node.Height;
        for (int i = _reveals.Count - 1; i >= 0 && _reveals[i] != within; i--)
        {
            if (_reveals[i].Holds(node))
                height = _reveals[i].ShownOf(node, height);
        }

        return height;
    }

    /// <summary>The levels that open and close work out again what shows, the inner ones first, which the outer ones contain.</summary>
    internal void PlaceReveals()
    {
        for (int i = _reveals.Count - 1; i >= 0; i--)
            _reveals[i].Place();
    }
}
