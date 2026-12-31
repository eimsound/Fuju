using Fuju.Animation;

namespace Fuju.Fluent;

/// <summary>What an entry of a navigation view is.</summary>
internal enum NavKind : byte
{
    Unknown,
    Item,
    Header,
    Separator,
}

/// <summary>
/// One entry of a navigation view as long as its source has it, whether or not a row shows it: its place, whether it is
/// open, and the levels under it. The pane's rows and the top bar's tabs are made from these and dropped again.
/// </summary>
internal abstract class NavNode(object key, NavLevel level, int index)
{
    public object Key { get; } = key;

    public NavLevel Level { get; } = level;

    /// <summary>The place among the entries of its level.</summary>
    public int Index = index;

    /// <summary>The last reading of its level that had it.</summary>
    public int Stamp;

    public NavNode? Parent => Level.Owner;

    /// <summary>Whether it shows the level under it; a change is announced through the view's structure.</summary>
    public bool IsExpanded;

    /// <summary>The entries under it, once they were needed.</summary>
    public NavLevel? Children;

    /// <summary>What the bindings of the levels under it belong to.</summary>
    public Scope? Scope;

    /// <summary>What the entry is, as of the last time it was made.</summary>
    public NavKind Kind;

    /// <summary>Its 1-based place among the items of its level, 0 for what is not an item; see <see cref="NavLevel.Count"/>.</summary>
    public int Position;

    /// <summary>The height of its row, or an item's until one was laid out.</summary>
    public float Height = NavigationViewStyles.ItemHeight + 4;

    /// <summary>Its row in the pane, or its place in the top bar, as last made.</summary>
    public Node? Host;

    /// <summary>The part of it that takes focus and the selection: its item's row or tab, as last made.</summary>
    public Node? Row;

    /// <summary>Whether it comes from a fixed array, so that its entry never changes.</summary>
    public abstract bool IsFixed { get; }

    /// <summary>Whether it has a row or a tab.</summary>
    public bool IsBuilt => Host is { IsMounted: true };

    public int Depth => Level.Depth;

    /// <summary>The entry its row shows, kept while there is one.</summary>
    public Signal<NavigationEntry>? Shown;

    /// <summary>Whether the row's item opens, kept while there is one.</summary>
    public Signal<bool>? Expandable;

    /// <summary>Makes the entry; tracked. What it makes belongs to the current scope.</summary>
    public abstract NavigationEntry Create();

    /// <summary>Keeps the entry its row shows up to date, for as long as the current scope.</summary>
    public void Show(NavSource source)
    {
        if (IsFixed)
        {
            Shown = new Signal<NavigationEntry>(Create());
            Expandable = new Signal<bool>(source.HasChildren(this));
            Kind = KindOf(Shown.Peek());
            return;
        }

        // Each entry is made in a scope of its own, for what its function makes (a badge) to go with it. Entering a scope
        // stops tracking, so the reads are an effect's inside it, which asks for the next entry instead of making it.
        Scope? owner = Scope.Current, run = null;
        Signal<NavigationEntry>? shown = null;
        var next = new Signal<int>(0);
        Effect.Start(() =>
        {
            _ = next.Value;
            Scope? before = run;
            run = new Scope(owner);
            bool made = false;
            run.Run(() => Effect.Start(() =>
            {
                if (made)
                {
                    next.Value = next.Peek() + 1;
                    return;
                }

                made = true;
                NavigationEntry entry = Create();
                Kind = KindOf(entry);
                if (shown is null)
                    shown = new Signal<NavigationEntry>(entry);
                else
                    shown.Value = entry;
            }));
            before?.Dispose();
        });
        Shown = shown!;

        Signal<bool>? expandable = null;
        Effect.Start(() =>
        {
            bool has = source.HasChildren(this);
            if (expandable is null)
                expandable = new Signal<bool>(has);
            else
                expandable.Value = has;
        });
        Expandable = expandable!;
    }

    /// <summary>What the entry is. Makes the entry of one that was never shown.</summary>
    public NavKind GetKind()
    {
        if (Kind == NavKind.Unknown)
        {
            using var scope = new Scope(null);
            Kind = KindOf(Reactive.Untracked(() => scope.Run(Create)));
        }

        return Kind;
    }

    /// <summary>What typing finds an item by, or <see langword="null"/>. Makes the entry of one that is not shown.</summary>
    public string? GetText()
    {
        if (IsBuilt)
            return (Shown!.Peek() as NavigationViewItem)?.LabelContent.Name;
        if (IsFixed)
            return (Create() as NavigationViewItem)?.LabelContent.Name;
        using var scope = new Scope(null);
        return scope.Run(() => (Create() as NavigationViewItem)?.LabelContent.Name);
    }

    /// <summary>
    /// Whether the item of an entry without a row would be enabled. One whose application changes its container is made
    /// for the purpose and dropped.
    /// </summary>
    public bool WouldBeEnabled()
    {
        using var scope = new Scope(null);
        return Reactive.Untracked(() => scope.Run(() =>
        {
            if (Create() is not NavigationViewItem item || item.IsEnabled?.Invoke() == false)
                return false;
            if (item.ConfigureContainer is null)
                return true;
            StackLayout container = UI.Stack();
            item.ApplyItemContainer(container);
            return container.IsEnabled && container.IsVisible;
        }));
    }

    /// <summary>Whether an entry is this one or under it.</summary>
    public bool IsAncestorOrSelf(NavNode? node)
    {
        for (; node is not null; node = node.Parent)
        {
            if (node == this)
                return true;
        }

        return false;
    }

    /// <summary>The entry of the outermost level it is under, or itself.</summary>
    public NavNode Root()
    {
        NavNode node = this;
        while (node.Parent is { } parent)
            node = parent;
        return node;
    }

    private static NavKind KindOf(NavigationEntry entry) => entry switch
    {
        NavigationViewItem => NavKind.Item,
        NavigationViewItemHeader => NavKind.Header,
        _ => NavKind.Separator,
    };
}

/// <summary>An entry over an application's value.</summary>
internal sealed class NavNode<T>(object key, NavLevel level, int index, T value, Func<T, NavigationEntry> template, bool isFixed)
    : NavNode(key, level, index)
{
    private T _value = value;
    private Signal<int>? _changed; // Only for what is read by a row or a level: most values of a long source never are.

    public override bool IsFixed => isFixed;

    /// <summary>The value; tracked.</summary>
    public T Value
    {
        get
        {
            if (!isFixed)
                _ = (_changed ??= new Signal<int>(0)).Value;
            return _value;
        }
    }

    /// <summary>Takes another value for the same key.</summary>
    public void Update(T value)
    {
        if (EqualityComparer<T>.Default.Equals(_value, value))
            return;
        _value = value;
        if (!IsBuilt)
            Kind = NavKind.Unknown;
        if (_changed is { } changed)
            changed.Value = changed.Peek() + 1;
    }

    public override NavigationEntry Create() =>
        template(Value) ?? throw new InvalidOperationException("A navigation view's item function returned null.");
}

/// <summary>The entries beside each other: the pane's, the footer's, or those under an item.</summary>
internal sealed class NavLevel(NavNode? owner, int section)
{
    private bool _counted;
    private int _count;

    public NavNode? Owner { get; } = owner;

    /// <summary>0 for the pane's own items and those under them, 1 for the footer's.</summary>
    public int Section { get; } = section;

    public int Depth { get; } = owner is null ? 0 : owner.Depth + 1;

    public List<NavNode> Nodes { get; private set; } = [];

    /// <summary>How many times it was read.</summary>
    public int Stamp { get; private set; }

    /// <summary>The number of items in it, without the headers and separators; it also numbers them.</summary>
    public int Count
    {
        get
        {
            if (_counted)
                return _count;
            _counted = true;
            _count = 0;
            foreach (NavNode node in Nodes)
                node.Position = node.GetKind() == NavKind.Item ? ++_count : 0;
            return _count;
        }
    }

    /// <summary>Starts a reading of the source: the entries that stay have the new stamp.</summary>
    public int Begin() => ++Stamp;

    public void Replace(List<NavNode> nodes)
    {
        Nodes = nodes;
        _counted = false;
        for (int i = 0; i < nodes.Count; i++)
            nodes[i].Index = i;
    }

    /// <summary>Numbers the items again: an entry became or stopped being one.</summary>
    public void Recount() => _counted = false;
}

/// <summary>Where a navigation view's entries come from.</summary>
internal abstract class NavSource
{
    /// <summary>Whether items may have others under them, so that the list is a tree.</summary>
    public abstract bool IsTree(int section);

    /// <summary>Whether everything there is was made at the start.</summary>
    public abstract bool IsFixed { get; }

    /// <summary>Whether a section has any place at all.</summary>
    public abstract bool Has(int section);

    /// <summary>Reads a level's entries, keeping those whose key it had; tracked.</summary>
    public abstract void Read(NavLevel level, NavigationViewNode view);

    /// <summary>Whether an item opens; tracked.</summary>
    public abstract bool HasChildren(NavNode node);

    /// <summary>
    /// Finds an entry under those read so far and reads the levels down to it. Not for a source that says itself which
    /// items have children, whose children are read only as they open.
    /// </summary>
    public abstract bool TryLoad(NavLevel level, object key, NavigationViewNode view);
}

/// <summary>Entries given as arrays.</summary>
internal sealed class NavFixedSource(NavigationEntry[] items, NavigationEntry[] footer, NavigationEntry? settings) : NavSource
{
    private readonly NavigationEntry[] _footer = settings is null ? footer : [.. footer, settings];

    public override bool IsFixed => true;

    public override bool Has(int section) => (section == 0 ? items : _footer).Length > 0;

    public override bool IsTree(int section)
    {
        foreach (NavigationEntry entry in section == 0 ? items : _footer)
        {
            if (entry is NavigationViewItem { Children.Length: > 0 })
                return true;
        }

        return false;
    }

    public override void Read(NavLevel level, NavigationViewNode view)
    {
        NavigationEntry[] entries = level.Owner is null
            ? level.Section == 0 ? items : _footer
            : ((level.Owner as NavNode<NavigationEntry>)!.Value as NavigationViewItem)!.Children!;
        int stamp = level.Begin();
        var nodes = new List<NavNode>(entries.Length);
        foreach (NavigationEntry entry in entries)
        {
            if (entry is null)
                throw new ArgumentNullException(nameof(items), "A navigation entry cannot be null.");
            if (entry is NavigationViewItem { IsKeyed: false })
                throw new ArgumentException("An item of a navigation view's array needs a key.", nameof(items));
            object key = entry is NavigationViewItem item ? item.Key : entry;
            var node = new NavNode<NavigationEntry>(key, level, nodes.Count, entry, static e => e, isFixed: true) { Stamp = stamp };
            nodes.Add(node);
            view.Register(node);
        }

        level.Replace(nodes);
        foreach (NavNode node in nodes)
        {
            if (HasChildren(node))
                view.Load(node);
        }
    }

    public override bool HasChildren(NavNode node) => ((NavNode<NavigationEntry>)node).Value is NavigationViewItem { Children.Length: > 0 };

    public override bool TryLoad(NavLevel level, object key, NavigationViewNode view) => false; // All of it is.
}

/// <summary>Entries made from the application's own items.</summary>
internal sealed class NavSource<T, TKey>(
    Func<IEnumerable<T>> items,
    Func<T, TKey> key,
    Func<T, NavigationEntry> template,
    Func<T, IEnumerable<T>?>? children,
    Func<T, bool>? hasChildren,
    Func<IEnumerable<T>>? footer,
    NavigationEntry? settings,
    object? settingsKey) : NavSource
    where TKey : notnull
{
    private readonly Func<T, NavigationEntry> _create = item => template(item) switch
    {
        NavigationViewItem { Children: not null } => throw new InvalidOperationException(
            "An item made for a navigation view over a source has children of its own; give the view a children function instead."),
        var entry => entry,
    };

    public override bool IsFixed => false;

    public override bool Has(int section) => section == 0 || footer is not null || settings is not null;

    public override bool IsTree(int section) => children is not null;

    public override void Read(NavLevel level, NavigationViewNode view)
    {
        IEnumerable<T>? values = level.Owner is { } owner ? children!(((NavNode<T>)owner).Value) : level.Section == 0 ? items() : footer?.Invoke();
        List<NavNode> before = level.Nodes;
        int stamp = level.Begin();
        var nodes = new List<NavNode>(before.Count);
        if (values is not null)
        {
            foreach (T value in values)
            {
                object k = key(value);
                if (view.Find(k) is NavNode<T> node && node.Level == level)
                {
                    if (node.Stamp == stamp)
                        throw new InvalidOperationException("Two items beside each other in a navigation view have the key " + k + ".");
                    node.Update(value);
                }
                else
                {
                    node = new NavNode<T>(k, level, nodes.Count, value, _create, isFixed: false);
                    view.Register(node);
                }

                node.Stamp = stamp;
                nodes.Add(node);
            }
        }

        if (settings is not null && level.Section == 1 && level.Owner is null)
        {
            NavNode node = before.Count > 0
                ? before[^1]
                : new NavNode<NavigationEntry>(settingsKey!, level, nodes.Count, settings, static e => e, isFixed: true);
            if (before.Count == 0)
                view.Register(node);
            node.Stamp = stamp;
            nodes.Add(node);
        }

        view.Leaving(level, nodes, stamp);
        level.Replace(nodes);
        foreach (NavNode node in before)
        {
            if (node.Stamp != stamp)
                view.Unregister(node);
        }

        foreach (NavNode node in nodes)
        {
            if (node.IsExpanded && node.Children is null)
                view.Load(node);
        }
    }

    public override bool HasChildren(NavNode node)
    {
        if (children is null || node.IsFixed || node is not NavNode<T> own)
            return false;
        T value = own.Value;
        if (hasChildren is not null)
            return hasChildren(value);
        return children(value) is { } values && Any(values);
    }

    public override bool TryLoad(NavLevel level, object key, NavigationViewNode view)
    {
        if (children is null || hasChildren is not null || key is not TKey wanted)
            return false;
        foreach (NavNode node in level.Nodes)
        {
            if (node.IsFixed || node is not NavNode<T> own || !Holds(own.Value, wanted))
                continue;
            view.Load(node);
            if (view.Find(key) is null)
                TryLoad(node.Children!, key, view);
            return view.Find(key) is not null;
        }

        return false;
    }

    /// <summary>Whether an item with a key is somewhere under another.</summary>
    private bool Holds(T parent, TKey wanted)
    {
        if (children!(parent) is not { } values)
            return false;
        foreach (T child in values)
        {
            if (EqualityComparer<TKey>.Default.Equals(key(child), wanted) || Holds(child, wanted))
                return true;
        }

        return false;
    }

    private static bool Any(IEnumerable<T> values)
    {
        foreach (T _ in values)
            return true;
        return false;
    }
}

/// <summary>
/// The entries under an item sliding out from behind what follows them, or back: each row is as high as what of it is
/// uncovered. The rows after them move, as WinUI's do; those that open are in their places at once. Several levels may move
/// at a time, also one inside another.
/// </summary>
internal sealed class NavReveal(NavigationViewNode view, NavNode owner, bool opening) : IAnimator
{
    // Source: NavigationView.cpp, NavigationView::CreateAndAttachHeaderAnimation: an item's offset moves to its new value
    // in 200 ms on this curve.
    private static readonly Motion s_motion = Motion.Milliseconds(200, Easing.CubicBezier(0, 0.35f, 0.15f, 1));

    /// <summary>The least height of a row, a separator's, near enough.</summary>
    public const float LeastRow = 8;

    private readonly Dictionary<NavNode, float> _starts = []; // How much of the block is before each row.
    private Track _track;
    private float _shown;

    public NavNode Owner { get; } = owner;

    public bool Opening { get; private set; } = opening;

    /// <summary>The rows that move: those under the item in view.</summary>
    public List<NavNode> Rows { get; } = [];

    public bool Holds(NavNode node) => node != Owner && Owner.IsAncestorOrSelf(node);

    public void Start(AnimationClock clock)
    {
        _track.SnapTo(new(Opening ? 0 : 1, 0, 0, 0));
        Go(clock);
    }

    /// <summary>Goes back from where it is.</summary>
    public void Reverse(AnimationClock clock)
    {
        Opening = !Opening;
        Go(clock);
    }

    private void Go(AnimationClock clock)
    {
        _track.StartTween(_track.Value, new(Opening ? 1 : 0, 0, 0, 0), s_motion);
        clock.Add(this);
        view.PlaceReveals();
    }

    /// <summary>How much of a row shows.</summary>
    public float ShownOf(NavNode node, float height) => Math.Clamp(_shown - _starts.GetValueOrDefault(node, float.PositiveInfinity), 0, height);

    /// <summary>Works out where each row starts and how much of them shows.</summary>
    public void Place()
    {
        float height = 0;
        _starts.Clear();
        foreach (NavNode node in Rows)
        {
            _starts[node] = height;
            height += view.RevealedHeight(node, within: this);
        }

        _shown = height * _track.Value.X;
        foreach (NavNode node in Rows)
            (node.Host as NavRow)?.Again();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _track.Advance(now, reduceMotion);
        if (running)
            view.PlaceReveals();
        else
            view.EndReveal(this);
        return running;
    }
}

/// <summary>An entry's row in the pane: the pane's margins around it and, while the entries it is among open or close, what shows of it.</summary>
internal sealed class NavRow(NavigationViewNode view, NavNode node) : Layout
{
    private const float Side = 4;

    public void Fill(Node content) => AddChild(content);

    public void Again() => InvalidateLayout();

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : NavigationViewStyles.ExpandedPaneWidth;
        float inner = MathF.Max(0, width - (Side * 2)), height = 0;
        float gap = node.Kind == NavKind.Item ? 2 : 0;
        if (children.Count > 0)
        {
            height = children[0].Measure(new Constraints(inner, inner, 0, float.PositiveInfinity)).Height;
            children[0].Place(Side, gap);
        }

        node.Height = height + (gap * 2);
        bool moves = view.IsRevealing(node);
        ClipsContent = moves;
        return new Size(width, moves ? view.RevealedHeight(node) : node.Height);
    }
}

/// <summary>Content laid out at the width it has in the open pane, whatever the pane's is now, so that it does not change while the pane moves.</summary>
internal sealed class NavRowContent(Func<float> width) : Layout
{
    public void Fill(Node content) => AddChild(content);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        float open = MathF.Max(0, width());
        Size size = children[0].Measure(new Constraints(open, open, 0, constraints.MaxHeight));
        float height = Math.Clamp(size.Height, constraints.MinHeight, constraints.MaxHeight);
        children[0].Place(0, MathF.Max(0, (height - size.Height) / 2));
        Size shown = constraints.Constrain(new Size(open, height));
        ClipsContent = shown.Width < open;
        return shown;
    }
}
