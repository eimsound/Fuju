using Fuju.Input;

namespace Fuju;

/// <summary>
/// Items that are one <c>Tab</c> stop, among which the arrow keys, <c>Home</c> and <c>End</c> move: a sidebar, a strip of
/// tabs, a toolbar, a set of choices. The items join it wherever they are placed (<see cref="Add{T}"/>), also as a
/// <c>For</c>, a <c>Show</c> or a lazy <c>List</c> makes and drops them.
/// </summary>
/// <example>
/// <code>
/// var pages = new FocusGroup { Orientation = Orientation.Vertical, SelectsOnMove = true };
/// Column(For(() =&gt; Pages, p =&gt; p.Id, p =&gt; pages.Add(PageRow(p).Selectable(() =&gt; Current == p.Id, () =&gt; Current = p.Id))))
/// </code>
/// </example>
/// <remarks>
/// <para>
/// <b>Order.</b> The keys follow the items' order in the tree as it is when a key is pressed, whatever order they were
/// added in. An item that is disabled, hidden, leaving or not in a window is skipped. Down and the end-side arrow (right in
/// left-to-right layout, left in right-to-left) go forward, up and the start-side arrow back; <see cref="Orientation"/>
/// leaves one pair to the page. In a lazy <c>List</c> the keys move among the items made so far, which always include the
/// next one; <c>Home</c> and <c>End</c> reach the ends of those.
/// </para>
/// <para>
/// <b>Tab</b> enters the group at its current item: the selected one, for items made <c>.Selectable(...)</c> or added with
/// <c>isCurrent</c>. When none is, it enters at the first item; in a group whose items have no notion of being current (a
/// toolbar's buttons), at the one that had focus last. From any item it leaves the group.
/// </para>
/// <para>
/// <b>Keys</b> are taken at the item itself, before a scrolling container around it would scroll by them, and after the
/// application's own <c>.OnKeyDown(...)</c> on the item. <see cref="MoveFocus"/> and the others move from code.
/// </para>
/// <para>
/// <b>Lifetime.</b> An item leaves the group with the part of the interface that made it (its <c>For</c> item, its
/// <c>Show</c> branch, its component).
/// </para>
/// <para>
/// A key pressed with <c>Alt</c>, <c>Command</c> or the Windows key is not the group's. With <c>Control</c> held a group that
/// <see cref="SelectsOnMove"/> only moves focus, and another leaves the key alone. <c>Shift</c> changes nothing, unless the
/// group <see cref="IgnoresShift"/>.
/// </para>
/// </remarks>
public sealed class FocusGroup
{
    private readonly List<Member> _members = [];
    private int _focusCount;

    /// <summary>Creates an empty group.</summary>
    public FocusGroup()
    {
    }

    /// <summary>The axis whose arrow keys move among the items; <see langword="null"/>, the default, for all four.</summary>
    public Orientation? Orientation { get; init; }

    /// <summary>Whether the arrows go on from the last item to the first and back; <see langword="false"/> by default.</summary>
    public bool Wraps { get; init; }

    /// <summary>Whether <c>Home</c> and <c>End</c> move to the first and the last item; <see langword="true"/> by default.</summary>
    public bool HomeAndEnd { get; init; } = true;

    /// <summary>Whether moving to an item with the keys also selects it, as in a set of radio buttons; <see langword="false"/> by default.</summary>
    public bool SelectsOnMove { get; init; }

    /// <summary>Whether a key pressed with <c>Shift</c> is left alone instead of moving; <see langword="false"/> by default.</summary>
    public bool IgnoresShift { get; init; }

    /// <summary>
    /// The item <c>Tab</c> enters at, for a control that moves among its items itself: the group then takes no keys, and has
    /// focus also while a node inside an item does.
    /// </summary>
    internal Func<Node?>? Entry { get; init; }

    /// <summary>
    /// Adds an item: <paramref name="member"/>, a node that takes focus (clickable, selectable or <c>.Focusable()</c>), gets
    /// the group's <c>Tab</c> stop and keys.
    /// </summary>
    /// <param name="member">The node.</param>
    /// <param name="isCurrent">
    /// Whether it is the item <c>Tab</c> enters at. <see langword="null"/> takes whether it is selected, if it is
    /// <c>.Selectable(...)</c>.
    /// </param>
    /// <param name="select">Selects it when <see cref="SelectsOnMove"/>. <see langword="null"/> takes what <c>.Selectable(...)</c> does.</param>
    /// <param name="section">
    /// The part of the group it is in. Each section is a <c>Tab</c> stop of its own, and <c>Home</c> and <c>End</c> stay in
    /// it, while the arrows go through all of them: a sidebar's items and its footer's. One section, 0, by default.
    /// </param>
    /// <returns><paramref name="member"/>.</returns>
    public T Add<T>(T member, Func<bool>? isCurrent = null, Action? select = null, int section = 0)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(member);
        if (_members.Count == _members.Capacity)
            _members.RemoveAll(static m => m.IsGone);
        var entry = new Member(this, member, isCurrent, select, section);
        _members.Add(entry);
        NodeInput.Of(member).TabStopRule = entry;
        member.OnFocusChanged(entry.OnFocusChanged);
        if (Entry is null)
            NodeInput.AddBehaviorKeyDown(member, HandleKey);
        return member;
    }

    /// <summary>
    /// Moves focus from the focused item to the next one, as an arrow key does but without selecting; for a key the control
    /// gives that meaning.
    /// </summary>
    /// <param name="backward">Whether to move to the previous one.</param>
    /// <returns>Whether focus moved.</returns>
    public bool MoveFocus(bool backward = false) => Focused() is { } from && Move(from, backward, section: null) is not null;

    /// <summary>Moves focus to the first item.</summary>
    /// <returns>Whether an item took focus.</returns>
    public bool FocusFirst() => Step(null, backward: false, section: null) is not null;

    /// <summary>Moves focus to the last item.</summary>
    /// <returns>Whether an item took focus.</returns>
    public bool FocusLast() => Step(null, backward: true, section: null) is not null;

    /// <summary>Moves focus to the item <c>Tab</c> enters the group at.</summary>
    /// <returns>Whether an item took focus.</returns>
    public bool FocusCurrent()
    {
        for (int i = 0; i < _members.Count; i++)
        {
            Member m = _members[i];
            if (m.CanTakeFocus && IsEntry(m))
                return m.Node.Focus();
        }

        return false;
    }

    private Member? Focused()
    {
        for (int i = 0; i < _members.Count; i++)
        {
            if (_members[i].Node.IsFocused)
                return _members[i];
        }

        return null;
    }

    private void HandleKey(KeyEventArgs e)
    {
        KeyModifiers others = IgnoresShift ? KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift : KeyModifiers.Alt | KeyModifiers.Meta;
        if (e.Handled || (e.Modifiers & others) != 0)
            return;
        bool control = (e.Modifiers & KeyModifiers.Control) != 0;
        if (control && !SelectsOnMove)
            return;
        if (e.Target?.InteractionState?.Input?.TabStopRule is not Member from || from.Group != this)
            return;

        bool horizontal = Orientation != Fuju.Orientation.Vertical, vertical = Orientation != Fuju.Orientation.Horizontal;
        bool rtl = from.Node.ResolvedDirection == LayoutDirection.RightToLeft;
        Member? to;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowDown when vertical:
                to = Move(from, backward: false, section: null);
                break;
            case NamedKey.ArrowUp when vertical:
                to = Move(from, backward: true, section: null);
                break;
            case NamedKey.ArrowRight when horizontal:
                to = Move(from, backward: rtl, section: null);
                break;
            case NamedKey.ArrowLeft when horizontal:
                to = Move(from, backward: !rtl, section: null);
                break;
            case NamedKey.Home when HomeAndEnd:
                to = Step(null, backward: false, from.Section);
                break;
            case NamedKey.End when HomeAndEnd:
                to = Step(null, backward: true, from.Section);
                break;
            default:
                return;
        }

        e.Handled = true;
        if (to is not null && SelectsOnMove && !control)
            to.Select();
    }

    private Member? Move(Member from, bool backward, int? section) =>
        Step(from.Node, backward, section) ?? (Wraps ? Step(null, backward, section) : null);

    /// <summary>Focuses the nearest item after a node (before it, going backward), or from the end when there is none.</summary>
    private Member? Step(Node? from, bool backward, int? section)
    {
        while (true)
        {
            Member? nearest = null;
            for (int i = 0; i < _members.Count; i++)
            {
                Member m = _members[i];
                if ((section is { } only && m.Section != only) || !m.CanTakeFocus)
                    continue;
                if (from is not null && IsBefore(from, m.Node) == backward)
                    continue;
                if (m.Node != from && (nearest is null || IsBefore(m.Node, nearest.Node) != backward))
                    nearest = m;
            }

            if (nearest is null)
                return null;
            if (nearest.Node.Focus())
                return nearest;
            from = nearest.Node; // It would not take focus: on to the one after it.
        }
    }

    /// <summary>Whether <c>Tab</c> enters the item's section at it.</summary>
    private bool IsEntry(Member member)
    {
        if (Entry is { } entry)
            return member.Node == entry();
        Member? current = null, first = null, last = null;
        bool hasCurrent = false;
        for (int i = 0; i < _members.Count; i++)
        {
            Member m = _members[i];
            if (m.Section != member.Section || !m.CanTakeFocus)
                continue;
            hasCurrent |= m.KnowsCurrent;
            if (m.IsCurrent && (current is null || IsBefore(m.Node, current.Node)))
                current = m;
            if (m.LastFocused > (last?.LastFocused ?? 0))
                last = m;
            if (current is null && (first is null || IsBefore(m.Node, first.Node)))
                first = m;
        }

        return member == (current ?? (hasCurrent ? null : last) ?? first);
    }

    /// <summary>Whether a node comes before another in the tree.</summary>
    private static bool IsBefore(Node a, Node b)
    {
        if (a == b)
            return false;
        int depthA = Depth(a), depthB = Depth(b);
        Node x = a, y = b;
        for (int i = depthA; i > depthB; i--)
            x = x.Parent!;
        for (int i = depthB; i > depthA; i--)
            y = y.Parent!;
        if (x == y)
            return depthA < depthB; // One is inside the other.
        while (x.Parent != y.Parent)
        {
            x = x.Parent!;
            y = y.Parent!;
        }

        return x.Parent is { } parent && parent.IndexOfChild(x) < parent.IndexOfChild(y);
    }

    private static int Depth(Node node)
    {
        int depth = 0;
        for (Node? n = node.Parent; n is not null; n = n.Parent)
            depth++;
        return depth;
    }

    private sealed class Member(FocusGroup group, Node node, Func<bool>? isCurrent, Action? select, int section) : TabStopRule
    {
        private readonly Scope? _scope = Scope.Current;

        public FocusGroup Group { get; } = group;

        public Node Node { get; } = node;

        public int Section { get; } = section;

        /// <summary>Which of the group's focus changes last gave it focus, counted from 1; 0 for none.</summary>
        public int LastFocused { get; private set; }

        /// <summary>Whether what made it is gone.</summary>
        public bool IsGone => _scope is { IsDisposed: true };

        public bool KnowsCurrent => isCurrent is not null || Node.InteractionState?.Semantics is SelectableBehaviour;

        public bool IsCurrent => isCurrent?.Invoke() ?? (Node.InteractionState?.Semantics is SelectableBehaviour { IsSelected: true });

        public bool CanTakeFocus
        {
            get
            {
                if (!Node.IsMounted || !WindowInput.IsFocusable(Node))
                    return false;
                for (Node? n = Node; n is not null; n = n.Parent)
                {
                    if (!n.IsVisible || !n.IsEnabled || n.IsExiting)
                        return false;
                }

                return true;
            }
        }

        public void Select()
        {
            if (select is not null)
                select();
            else if (Node.InteractionState?.Semantics is SelectableBehaviour item)
                item.Select();
        }

        /// <summary>Out of the group's section with focus, <c>Tab</c> stops at the entry only; in it, at none but the focused one.</summary>
        public override bool IsTabStop
        {
            get
            {
                for (Node? n = Node.WindowHost?.FocusedNode; n is not null; n = Group.Entry is null ? null : n.Parent)
                {
                    if (n.InteractionState?.Input?.TabStopRule is Member focused && focused.Group == Group && focused.Section == Section)
                        return false;
                }

                return Reactive.Untracked(() => Group.IsEntry(this));
            }
        }

        public void OnFocusChanged(bool focused)
        {
            if (focused)
                LastFocused = ++Group._focusCount;
        }
    }
}
