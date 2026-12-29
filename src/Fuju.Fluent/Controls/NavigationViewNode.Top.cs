using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

// The bar at the top: the items that fit as tabs, the rest in a menu, and the footer's at the end.
public sealed partial class NavigationViewNode
{
    private Node BuildTopBar(bool showBackButton, Action? onBack, Func<bool>? isBackEnabled, Node? paneHeader, Node? autoSuggestBox)
    {
        var bar = new RowLayout();
        bar.Gap(4).Padding(4, 0).AlignItems(Align.Center).MinHeight(NavigationViewStyles.TopBarHeight);

        if (showBackButton)
            bar.Add(CreateBackButton(onBack, isBackEnabled));

        if (paneHeader is not null)
            bar.Add(UI.Stack(paneHeader).Padding(4, 0).AlignSelf(Align.Center));

        // The selected item stays in the bar, as WinUI's does.
        bar.Add(UI.OverflowRow(
                () => ReadTabs(0),
                static node => node,
                BuildTab,
                CreateMoreButton,
                overflowOrder: node => Highlighted() == node ? int.MaxValue : 0,
                isSeparator: static node => node.GetKind() == NavKind.Separator)
            .Gap(4)
            .Role(SemanticRole.TabList)
            .Grow());

        if (autoSuggestBox is not null)
            bar.Add(UI.Stack(autoSuggestBox).MinWidth(180).MaxWidth(260).Padding(start: 8, end: 4).AlignSelf(Align.Center));

        if (_source.Has(1))
        {
            bar.Add(UI.Row(UI.For(() => ReadTabs(1), static node => node, BuildTab))
                .Gap(4).AlignItems(Align.Center).Role(SemanticRole.TabList));
        }

        return UI.SelectionIndicator(bar, VisualItem, Orientation.Horizontal)
            .Role(SemanticRole.Navigation)
            .Semantics(s => s.Name(PaneAccessibleName));
    }

    private List<NavNode> ReadTabs(int section)
    {
        _ = _structure.Value;
        return _levels[section].Nodes;
    }

    /// <summary>The button for the items that do not fit; the last stop of the arrow keys before the footer's.</summary>
    private Node CreateMoreButton(OverflowRowNode<NavNode> row)
    {
        StackLayout button = UI.Stack(UI.Icon(Glyphs.More).Width(16).Height(16))
            .AlignItems(Align.Center)
            .Width(40) // Source: NavigationView_themeresources.xaml, TopNavigationViewOverflowButtonWidth.
            .Height(NavigationViewStyles.ItemHeight)
            .Style(NavigationViewStyles.PaneButton)
            .Semantics(static s => s.Name(ControlStrings.Current.More))
            .ToolTip(static () => UI.Text(static () => ControlStrings.Current.More));
        button.MenuFlyout(() => ToMenuEntries(row.GetOverflowedItems()));
        _focus.Add(button, static () => false);
        return button;
    }

    // At the top the items are tabs, as WinUI's are (UI Automation's TabItem in a top pane): a row of them, one of which
    // is selected and shows its page; one with children opens a menu of them.
    private Node BuildTab(NavNode node)
    {
        node.Show(_source);
        if (node.IsFixed)
            return node.Host = BuildTabEntry(node);
        Signal<byte> kind = FollowKind(node);
        return UI.Dynamic(() =>
        {
            _ = kind.Value;
            _ = node.Expandable!.Value; // With others under it, it opens a menu.
            return node.Host = Reactive.Untracked(() => BuildTabEntry(node));
        });
    }

    private Node BuildTabEntry(NavNode node)
    {
        NavigationEntry entry = node.Shown!.Peek();
        Node made = entry switch
        {
            NavigationViewItem item => BuildTabItem(node, item),
            NavigationViewItemHeader => UI.Stack(UI.Dynamic(() => HeaderTitle(node, static _ => { })
                    .TextStyle(FluentTextStyles.Caption)
                    .Foreground(NavigationViewStyles.HeaderForeground)))
                .Padding(8, 0),
            _ => UI.Stack(FluentUI.Separator(Orientation.Vertical).Height(20)).Padding(4, 0),
        };
        if (entry is not NavigationViewItem)
            node.Row = null;
        entry.ApplyItemContainer(made);
        return made;
    }

    private Node BuildTabItem(NavNode node, NavigationViewItem item)
    {
        StackLayout tab = UI.Stack(node.IsFixed
                ? BuildTabContent(node, item)
                : UI.Dynamic(() => ContentOf(node, BuildTabContent)))
            .AlignItems(Align.Stretch)
            .Height(NavigationViewStyles.ItemHeight);
        node.Row = tab;
        MakeItem(node, tab, () => _select(node.Key));
        tab.Role(SemanticRole.Tab);
        if (item == _settings)
            tab.ToolTip((Func<string>)(() => LabelOf(node)));
        if (node.Expandable!.Peek())
            tab.MenuFlyout(() => ToMenuEntries(node));
        return tab;
    }

    private Node BuildTabContent(NavNode node, NavigationViewItem item)
    {
        var row = new RowLayout();
        if (item == _settings)
            return UI.Row(UI.Icon(item.IconContent!).Width(16).Height(16)).AlignItems(Align.Center).Padding(10, 0);

        if (item.RowContent is { } own)
        {
            row.Add(own.ToNode());
            row.AlignItems(Align.Center);
        }
        else
        {
            if (item.IconContent is { } icon)
                row.Add(UI.Icon(icon).Width(16).Height(16));
            row.Add(item.LabelContent.ToNode(static t => t.MaxLines(1)));
            if (BuildBadge(item) is { } badge)
                row.Add(badge.AlignSelf(Align.Center));
            row.AlignItems(Align.Baseline); // The icon and chevron centred on the label's letters; the badge centred in the item.
        }

        if (node.Expandable!.Peek())
            row.Add(UI.Icon(Glyphs.ChevronDown).Width(12).Height(12));
        return row.Gap(8).Padding(12, 0);
    }

    private MenuEntry[] ToMenuEntries(NavNode parent)
    {
        Load(parent);
        return ToMenuEntries([.. parent.Children!.Nodes]);
    }

    /// <summary>The items as entries of a menu; those under an item are read as its submenu opens.</summary>
    private MenuEntry[] ToMenuEntries(NavNode[] nodes)
    {
        var entries = new MenuEntry[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            NavNode node = nodes[i];
            entries[i] = node.Create() switch
            {
                NavigationViewItem item when _source.HasChildren(node) =>
                    UI.MenuFlyoutSubItem(item.LabelContent, () => ToMenuEntries(node), item.IconContent, item.IsEnabled),
                NavigationViewItem item => UI.MenuFlyoutItem(item.LabelContent, () => _select(node.Key), item.IconContent, isEnabled: item.IsEnabled),
                NavigationViewItemHeader header => UI.MenuFlyoutHeader(header.TitleContent),
                _ => UI.MenuFlyoutSeparator(),
            };
        }

        return entries;
    }
}
