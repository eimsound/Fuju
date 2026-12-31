using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Theming;

namespace Fuju.Fluent;

// The pane at the side: a lazy list of the entries, as many rows as are near view, and the footer's under it.
public sealed partial class NavigationViewNode
{
    private const float IndentPerLevel = 28;
    private const float RowPadding = 12;

    private readonly Signal<bool> _showsNested = new(true); // Whether the pane is wide enough for the entries under others.
    private readonly List<NavNode>[] _rows = [[], []];
    private readonly TypeAhead _typeAhead = new();
    private ListNode<NavNode, NavNode>? _list;
    private PaneList? _listHost;
    private NavNode? _focused; // The item whose row had focus last.
    private bool _movesFocus;

    // What the next layout brings into view.
    private NavNode? _sought;
    private ScrollAlignment _soughtAlignment;
    private bool _soughtFocus;

    private Node BuildLeftPane(bool showBackButton, Action? onBack, Func<bool>? isBackEnabled, Node? paneHeader, Node? autoSuggestBox)
    {
        var headerWrap = new WrapLayout();
        headerWrap.Spacing = 4;
        headerWrap.LineSpacing = 4;
        headerWrap.ItemAlignment = Align.Center;
        headerWrap.Padding(4, 4);
        bool hasOwnHeader = showBackButton || paneHeader is not null;
        headerWrap.Visible(() => hasOwnHeader || IsPaneToggleButtonVisible);
        headerWrap.MinHeight(44); // A button's height and the padding, whether or not the row has one, so that closing the pane moves no item.

        if (showBackButton)
            headerWrap.Add(CreateBackButton(onBack, isBackEnabled));
        _paneToggleButton = CreateHamburgerButton();
        headerWrap.Add(_paneToggleButton);

        if (paneHeader is not null)
        {
            headerWrap.Add(UI.Row(paneHeader)
                .AlignItems(Align.Center)
                .MinHeight(36) // A button's height: centred in the row when no button holds it open.
                .Padding(start: 8)
                .AlignSelf(Align.Center)
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => !IsPaneCompact));
        }

        var pane = new ColumnLayout();
        pane.AlignItems(Align.Stretch);
        pane.Add(headerWrap);

        if (autoSuggestBox is not null)
        {
            pane.Add(UI.Stack(autoSuggestBox)
                .AlignItems(Align.Stretch)
                .Padding(12, 4, 12, 8)
                .Clip()
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => !IsPaneCompact));
        }

        // Ours: only the rows near view are made. WinUI makes every item's (its StackLayouts have virtualization disabled,
        // microsoft-ui-xaml issue 2095), which looks the same.
        ListNode<NavNode, NavNode> list = UI.List(() => ReadRows(0), static node => node, BuildPaneRow);
        _list = list;
        list.EstimatedItemExtent = NavigationViewStyles.ItemHeight + 4;
        list.FooterNode = UI.Spacer().Height(8);
        list.ScrollBars(() => _isPaneOpen.Value && _split!.PaneLength >= OpenPaneLength - 1f);
        list.Focusable(false).Role(_source.IsTree(0) ? SemanticRole.Tree : SemanticRole.ListBox);
        _listHost = new PaneList(this, list);
        pane.Add(_listHost.Grow());

        if (_source.Has(1))
        {
            pane.Add(FluentUI.Separator());
            var footer = new ColumnLayout();
            footer.AlignItems(Align.Stretch).Padding(0, 4).Role(_source.IsTree(1) ? SemanticRole.Tree : SemanticRole.ListBox);
            footer.Add(UI.For(() => ReadRows(1), static node => node, BuildPaneRow));
            pane.Add(footer);
        }

        return pane;
    }

    /// <summary>The entries of a section in the order their rows follow each other; tracked.</summary>
    private List<NavNode> ReadRows(int section)
    {
        _ = _structure.Value;
        bool nested = _showsNested.Value;
        var rows = new List<NavNode>();
        Append(_levels[section], rows, nested);
        _rows[section] = rows;
        PlaceReveals();
        return rows;
    }

    private void Append(NavLevel level, List<NavNode> rows, bool nested)
    {
        foreach (NavNode node in level.Nodes)
        {
            rows.Add(node);
            NavReveal? reveal = RevealOf(node);
            bool moves = reveal is not null;
            if (!nested || node.Children is not { } children || !(node.IsExpanded || moves))
                continue;
            int start = rows.Count;
            Append(children, rows, nested);
            if (!moves)
                continue;

            // While they slide, no more of them than the pane can show: what a row does not show yet has no height, and a
            // list makes rows until they fill it.
            int most = 2 + (int)(Reactive.Untracked(() => _list?.ViewportSize.Height ?? 0) / NavReveal.LeastRow);
            if (rows.Count - start > most)
                rows.RemoveRange(start + most, rows.Count - start - most);
            reveal!.Rows.Clear();
            for (int i = start; i < rows.Count; i++)
                reveal.Rows.Add(rows[i]);
        }
    }

    // The left pane's items are a list box of options, or a tree of items when some of them have children (the ARIA
    // Authoring Practices' navigation tree view): one item of the list is the current page, selected, and choosing an
    // item selects it, as in a list box; an item with children also expands, which an option cannot. The pane around
    // them is the navigation landmark. WinUI exposes its items as UI Automation list items with SelectionItem, and
    // ExpandCollapse on those with children.
    private Node BuildPaneRow(NavNode node)
    {
        var row = new NavRow(this, node);
        node.Host = row;
        node.Row = null;
        node.Show(_source);
        if (node.IsFixed)
        {
            row.Fill(BuildPaneEntry(node));
        }
        else
        {
            Signal<byte> kind = FollowKind(node);
            row.Fill(UI.Dynamic(() =>
            {
                _ = kind.Value;
                return Reactive.Untracked(() => BuildPaneEntry(node));
            }));
        }

        if (node.Depth > 0)
            row.Opacity(() => PaneLabelOpacity);
        return row;
    }

    /// <summary>What an entry is, for its container to be made again when that changes.</summary>
    private Signal<byte> FollowKind(NavNode node)
    {
        var kind = new Signal<byte>((byte)node.Kind);
        Binding<NavigationEntry>.Start(this, () => node.Shown!.Value, (_, _) =>
        {
            if (kind.Peek() != (byte)node.Kind)
                node.Level.Recount();
            kind.Value = (byte)node.Kind;
        });
        return kind;
    }

    /// <summary>An item's content, made again when the entry is or when the item gains or loses all those under it; tracked.</summary>
    private static Node? ContentOf(NavNode node, Func<NavNode, NavigationViewItem, Node> build)
    {
        _ = node.Expandable!.Value;
        return node.Shown!.Value is NavigationViewItem item ? Reactive.Untracked(() => build(node, item)) : null;
    }

    private Node BuildPaneEntry(NavNode node)
    {
        NavigationEntry entry = node.Shown!.Peek();
        Node made = entry switch
        {
            NavigationViewItem item => BuildPaneItem(node, item),
            NavigationViewItemHeader => BuildPaneHeader(node),
            _ => FluentUI.Separator().Padding(8, 4),
        };
        if (entry is not NavigationViewItem)
            node.Row = null;
        entry.ApplyItemContainer(made);
        return made;
    }

    /// <summary>A header closes with the pane: the first leaves no room, the others turn into a separator.</summary>
    private Node BuildPaneHeader(NavNode node)
    {
        bool IsFirst()
        {
            _ = _structure.Value;
            return node.Depth == 0 && node.Index == 0;
        }

        return UI.Stack(
                UI.Dynamic(() => HeaderTitle(node, static t => t.MaxLines(1))
                    .TextStyle(FluentTextStyles.BodyStrong)
                    .Foreground(NavigationViewStyles.HeaderForeground)
                    .Padding(12, 12, 12, 4)
                    .Heading(2)
                    .Opacity(() => PaneHeaderOpacity)
                    .Visible(() => IsFirst() || PaneOpenFraction > 0.35f)),
                FluentUI.Separator()
                    .Padding(8, 0)
                    .AlignSelf(Align.Stretch, Align.Center)
                    .Opacity(() => PaneSeparatorOpacity)
                    .Visible(() => !IsFirst() && PaneOpenFraction < 0.35f))
            .AlignItems(Align.Stretch)
            .Height(() => IsFirst() ? 36f * PaneOpenFraction : 17f + (19f * PaneOpenFraction))
            .Clip()
            .Visible(() => !IsFirst() || PaneOpenFraction > 0.001f);
    }

    /// <summary>A header's title: its text, or its content in a node of its own, whose padding stays its own.</summary>
    private static Node HeaderTitle(NavNode node, Action<TextNode> text)
    {
        ContentSlot title = (node.Shown!.Value as NavigationViewItemHeader)?.TitleContent ?? "";
        if (title.IsText)
            return title.ToNode(text);
        StackLayout content = UI.Stack(title.ToNode()).AlignItems(Align.Start);
        return content.Semantics(s => s.Name(title.Name));
    }

    /// <summary>
    /// An item's row: the part that takes the pointer, the focus and the selection, which stays while the item's content
    /// changes.
    /// </summary>
    private Node BuildPaneItem(NavNode node, NavigationViewItem item)
    {
        StackLayout row = UI.Stack().AlignItems(Align.Stretch).MinHeight(NavigationViewStyles.ItemHeight);
        node.Row = row;
        row.Add(node.IsFixed ? BuildPaneItemContent(node, item) : UI.Dynamic(() => ContentOf(node, BuildPaneItemContent)));
        MakeItem(node, row, () => ActivatePaneItem(node));
        bool tree = _source.IsTree(node.Level.Section);
        row.Role(tree ? SemanticRole.TreeItem : SemanticRole.ListBoxOption);
        row.Semantics(s =>
        {
            if (tree)
                s.Level(node.Depth + 1);
            if (node.Expandable!.Value)
            {
                _ = _structure.Value;
                s.Expanded(node.IsExpanded).Actions(node.IsExpanded ? SemanticActions.Collapse : SemanticActions.Expand);
            }
        });
        row.ToolTip((Func<string>)(() => LabelOf(node)));
        row.OnFocusChanged(focused => OnRowFocusChanged(node, focused));
        return row;
    }

    /// <summary>What makes a node an item in either form: its look, its selection, its place in the focus group and among its siblings, and its name.</summary>
    private void MakeItem(NavNode node, StackLayout row, Action activate)
    {
        bool IsHighlighted() => Highlighted() == node;

        row.Style(() => IsHighlighted() ? NavigationViewStyles.SelectedItem : NavigationViewStyles.Item)
            .Selectable(IsHighlighted, activate, enterSelects: true)
            .Semantics(s =>
            {
                _ = _structure.Value;
                if (LabelOf(node) is { Length: > 0 } label)
                    s.Name(label);
                int size = node.Level.Count;
                s.PositionInSet(node.Position, size);
            });
        if (!node.IsFixed || node.Expandable!.Peek())
            row.Clickable(activate); // Choosing the current page again opens or closes it.
        if (_split is not null)
            row.OnControlKeyDown(e => OnRowKey(node, e), first: true); // Before Space chooses the item: it may be part of a name being typed.
        _focus.Add(row, IsHighlighted, section: node.Level.Section);
        if (!node.IsFixed)
            row.Enabled(() => (node.Shown!.Value as NavigationViewItem)?.IsEnabled?.Invoke() ?? true);
        else if ((node.Shown!.Peek() as NavigationViewItem)?.IsEnabled is { } isEnabled)
            row.Enabled(isEnabled);
    }

    /// <summary>The label's text or name; tracked.</summary>
    private static string LabelOf(NavNode node) => (node.Shown!.Value as NavigationViewItem)?.Label ?? "";

    private Node BuildPaneItemContent(NavNode node, NavigationViewItem item)
    {
        bool expandable = node.Expandable!.Peek();
        float indent = RowPadding + (IndentPerLevel * node.Depth);
        var row = new RowLayout();
        if (item.RowContent is { } own)
        {
            var content = new NavRowContent(() => OpenPaneLength - 8 - indent - RowPadding - (expandable ? 24 : 0));
            content.Fill(own.ToNode());
            if (item.IconContent is { } strip)
            {
                // The icon is what the compact strip shows of the item.
                content.Opacity(() => PaneLabelOpacity).Visible(() => !IsPaneCompact);
                row.Add(UI.Stack(
                        content,
                        UI.Icon(strip).Width(16).Height(16).AlignSelf(Align.Start, Align.Center)
                            .Opacity(() => 1 - PaneLabelOpacity)
                            .Visible(() => PaneLabelOpacity < 1))
                    .AlignItems(Align.Stretch).MinHeight(NavigationViewStyles.ItemHeight).Grow());
            }
            else
            {
                row.Add(content.MinHeight(NavigationViewStyles.ItemHeight).Grow());
            }

            row.AlignItems(Align.Center);
        }
        else
        {
            if (item.IconContent is { } icon)
                row.Add(UI.Icon(icon).Width(16).Height(16));
            else if (node.Depth == 0)
                row.Add(UI.Spacer().Width(16).Height(16));

            Node label = item.LabelContent.ToNode(static t => t.MaxLines(1));
            if (!item.LabelContent.IsText)
                label = UI.Stack(label);
            label.Opacity(() => PaneLabelOpacity).Visible(() => !IsPaneCompact);
            bool hasBadge = item.Badge is not null || item.BadgeContent is not null;
            if (hasBadge || expandable)
                label.Grow();
            else
                label.MaxWidth(() => MathF.Max(40f, OpenPaneLength - 60f - (IndentPerLevel * node.Depth)));
            row.Add(label);

            if (BuildBadge(item) is { } badge)
                row.Add(badge.AlignSelf(Align.Center).Opacity(() => PaneLabelOpacity).Visible(() => !IsPaneCompact));
            row.AlignItems(Align.Baseline); // The icon centred on the label's letters; the badge and the chevron centred in the item.
        }

        if (expandable)
        {
            row.Add(FluentUI.ExpanderChevron(() =>
                {
                    _ = _structure.Value;
                    return node.IsExpanded;
                }, node.Row)
                .AlignSelf(Align.Center)
                .Opacity(() => PaneLabelOpacity)
                .Visible(() => !IsPaneCompact));
        }

        return row.Gap(12).Padding(start: indent, top: 0, end: RowPadding, bottom: 0).MinHeight(NavigationViewStyles.ItemHeight);
    }

    private static Node? BuildBadge(NavigationViewItem item)
    {
        if (item.BadgeContent is { } content)
            return UI.Stack(content.ToNode());
        if (item.Badge is not { } badge)
            return null;
        var host = new SlotHost();
        host.Take(badge);
        return host;
    }

    private void ActivatePaneItem(NavNode node)
    {
        if (node.Expandable!.Peek())
        {
            if (IsOverlayTier(_tierSignal.Peek()) && !_isPaneOpen.Peek())
                IsPaneOpen = true;
            SetExpanded(node, !node.IsExpanded);
            _select(node.Key);
            return;
        }

        _select(node.Key);
        if (Reactive.Untracked(() => IsOverlayOpen))
            IsPaneOpen = false;
    }

    // ---- Keyboard ----

    // The rows have focus themselves, so that each is what assistive technologies and the focus visual are on, and the
    // group makes each section one Tab stop. The keys go by the entries rather than by the group's rows, since most of a
    // long list has none.
    private void OnRowKey(NavNode node, KeyEventArgs e)
    {
        if (e.Handled || e.Target != node.Row || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        NavNode from = _soughtFocus && _sought is { } sought ? sought : node; // A key before the layout that brings the last one's row.
        bool rtl = ResolvedDirection == LayoutDirection.RightToLeft;
        NavNode? to = null;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowDown:
                to = Next(from, backward: false);
                break;
            case NamedKey.ArrowUp:
                to = Next(from, backward: true);
                break;
            case NamedKey.Home:
                to = End(from.Level.Section, last: false);
                break;
            case NamedKey.End:
                to = End(from.Level.Section, last: true);
                break;
            case NamedKey.ArrowLeft or NamedKey.ArrowRight:
                e.Handled = GoAcross(from, inwards: e.Key.Named == (rtl ? NamedKey.ArrowLeft : NamedKey.ArrowRight));
                return;
            default:
                e.Handled = OnCharacter(from, e.Key);
                return;
        }

        e.Handled = true;
        if (to is not null)
            FocusItem(to);
    }

    /// <summary>Inwards opens an item with others under it, or goes on to the first of them; outwards closes it, or goes to the one it is under.</summary>
    private bool GoAcross(NavNode node, bool inwards)
    {
        bool opens = Reactive.Untracked(() => _source.HasChildren(node)) && _showsNested.Peek();
        if (inwards && opens)
        {
            if (!node.IsExpanded)
                SetExpanded(node, true);
            else if (Next(node, backward: false) is { } child)
                FocusItem(child);
            return true;
        }

        if (!inwards && opens && node.IsExpanded)
        {
            SetExpanded(node, false);
            return true;
        }

        if (inwards || node.Parent is not { } parent || !CanTakeFocus(parent))
            return false;
        FocusItem(parent);
        return true;
    }

    private bool OnCharacter(NavNode from, Key key)
    {
        TimeSpan now = WindowHost?.Clock.Now ?? TimeSpan.Zero;
        bool searching = _typeAhead.IsSearching(now);
        if (!key.IsCharacter && key != Key.Space)
            return false;
        if (key.CodePoint < ' ' || (key == Key.Space && !searching))
            return false;
        List<NavNode> rows = _rows[from.Level.Section];
        int found = _typeAhead.Find(key.CodePoint, now, rows.Count, rows.IndexOf(from),
            i => Reactive.Untracked(rows[i].GetText) is { } text && CanTakeFocus(rows[i]) ? text : null);
        if (found >= 0)
            FocusItem(rows[found]);
        return found >= 0 || searching;
    }

    /// <summary>The next item that can have focus, through both sections and round their ends.</summary>
    private NavNode? Next(NavNode from, bool backward)
    {
        List<NavNode> items = _rows[0], footer = _rows[1];
        int count = items.Count + footer.Count;
        int at = from.Level.Section == 0 ? items.IndexOf(from) : items.Count + footer.IndexOf(from);
        for (int n = 1; n < count; n++)
        {
            int i = (at + (backward ? count - n : n)) % count;
            NavNode node = i < items.Count ? items[i] : footer[i - items.Count];
            if (CanTakeFocus(node))
                return node;
        }

        return null;
    }

    private NavNode? End(int section, bool last)
    {
        List<NavNode> rows = _rows[section];
        for (int n = 0; n < rows.Count; n++)
        {
            NavNode node = rows[last ? rows.Count - 1 - n : n];
            if (CanTakeFocus(node))
                return node;
        }

        return null;
    }

    private bool CanTakeFocus(NavNode node)
    {
        if (node.GetKind() != NavKind.Item || _reveals.Exists(r => !r.Opening && r.Holds(node)))
            return false;
        return node.Row is { IsMounted: true } row ? row.IsEffectivelyEnabled && row.IsEffectivelyVisible : node.WouldBeEnabled();
    }

    /// <summary>Gives an item focus, now or, if it has no row yet, at the next layout, scrolled into view.</summary>
    private void FocusItem(NavNode node)
    {
        if (node.Row is { IsMounted: true } row)
        {
            _sought = null;
            _soughtFocus = false;
            Focus(row, preventScroll: false);
        }
        else
        {
            Reveal(node, ScrollAlignment.Nearest, focus: true);
        }
    }

    private void Focus(Node row, bool preventScroll)
    {
        _movesFocus = true;
        row.Focus(FocusOrigin.Keyboard, preventScroll);
        _movesFocus = false;
    }

    private void Reveal(NavNode node, ScrollAlignment alignment, bool focus)
    {
        for (int i = _reveals.Count - 1; i >= 0; i--)
        {
            if (_reveals[i].Holds(node) && !_reveals[i].Rows.Contains(node))
                FinishReveal(_reveals[i]); // Only the first rows are there until it ends.
        }

        _sought = node;
        _soughtAlignment = alignment;
        _soughtFocus = focus;
        _listHost!.Again();
    }

    private void OnRowFocusChanged(NavNode node, bool focused)
    {
        if (!focused)
            return;
        _focused = node;

        // Tab stops at the first row there is while the selected item has none: go on to that.
        if (_movesFocus || node.Row is not { IsFocusVisible: true } || Reactive.Untracked(Highlighted) is not { IsBuilt: false } selected
            || selected.Level.Section != node.Level.Section || FirstBuilt(node.Level.Section) != node || !_rows[node.Level.Section].Contains(selected))
            return;
        Reveal(selected, ScrollAlignment.Nearest, focus: true);
    }

    private NavNode? FirstBuilt(int section)
    {
        foreach (NavNode node in _rows[section])
        {
            if (node.IsBuilt && CanTakeFocus(node))
                return node;
        }

        return null;
    }

    private static bool HasFocus(NavNode node) => node.Row is { IsMounted: true, IsFocused: true };

    /// <summary>Before a level takes its new entries: focus on an item that goes moves to the one that takes its place, or the one it was under.</summary>
    internal void Leaving(NavLevel level, List<NavNode> next, int stamp)
    {
        if (_focused is not { } focused || !HasFocus(focused))
            return;
        NavNode? gone = focused;
        while (gone is not null && gone.Level != level)
            gone = gone.Parent;
        if (gone is null || gone.Stamp == stamp)
            return;
        for (int n = 0; n < next.Count; n++)
        {
            int i = gone.Index + n;
            NavNode node = next[i < next.Count ? i : next.Count - 1 - n];
            if (CanTakeFocus(node))
            {
                FocusItem(node);
                return;
            }
        }

        if (level.Owner is { } owner)
            FocusItem(owner);
    }

    /// <summary>The list, and what it brings into view as it is laid out: by then it has the rows that go with the state.</summary>
    private sealed class PaneList : Layout
    {
        private readonly NavigationViewNode _view;
        private readonly ListNode<NavNode, NavNode> _list;

        public PaneList(NavigationViewNode view, ListNode<NavNode, NavNode> list)
        {
            _view = view;
            _list = list;
            AddChild(list);
        }

        public void Again() => InvalidateLayout();

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            NavNode? sought = _view._sought;
            bool focus = _view._soughtFocus;
            _view._sought = null;
            _view._soughtFocus = false;
            if (sought is not null && _list.IndexOf(sought) is >= 0 and int index)
                _list.ScrollToIndex(index, _view._soughtAlignment);
            Size size = children[0].Measure(constraints);
            children[0].Place(0, 0);
            if (focus && sought!.Row is { IsMounted: true } row)
                _view.Focus(row, preventScroll: true);
            return size;
        }
    }

    private sealed class SlotHost : Layout
    {
        public void Take(Node child)
        {
            if (child.Parent is SlotHost previous && previous != this)
                previous.Release(child);
            if (child.Parent != this)
                AddChild(child);
        }

        private void Release(Node child)
        {
            int index = IndexOfChild(child);
            if (index >= 0)
                RemoveChildAt(index);
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            if (children.Count == 0)
                return constraints.Constrain(default);
            Size size = children[0].Measure(constraints);
            children[0].Place(0, 0);
            return constraints.Constrain(size);
        }
    }
}
