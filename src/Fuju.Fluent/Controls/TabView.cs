namespace Fuju.Fluent;

/// <summary>One tab of <see cref="FluentUI.TabView(TabViewItem[])"/>: its header, how to create its content, and whether it can be closed.</summary>
public sealed class TabViewItem
{
    internal TabViewItem(string header, Func<Node> content, Action? onClose)
    {
        Header = header;
        Content = content;
        OnClose = onClose;
    }

    /// <summary>The header's text.</summary>
    public string Header { get; }

    /// <summary>Creates the content when the tab is selected; it is destroyed when another is.</summary>
    public Func<Node> Content { get; }

    /// <summary>Called when the user asks to close the tab (its close button, or <c>Control</c>+<c>F4</c> while it is selected); <see langword="null"/> for a tab without a close button.</summary>
    public Action? OnClose { get; }
}

public static partial class FluentUI
{
    /// <summary>A tab of <see cref="TabView(TabViewItem[])"/>.</summary>
    /// <param name="header">The header's text.</param>
    /// <param name="content">Creates the content when the tab is selected.</param>
    /// <param name="onClose">
    /// Called when the user asks to close the tab, which shows a close button. As in WinUI, the tab is not removed: the
    /// application removes it from what it builds the tabs from.
    /// </param>
    public static TabViewItem TabViewItem(string header, Func<Node> content, Action? onClose = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(content);
        return new TabViewItem(header, content, onClose);
    }

    /// <summary>Tabs that keep their own selection, the first selected at first.</summary>
    /// <param name="tabs">The tabs.</param>
    /// <remarks><inheritdoc cref="TabView(Func{int}, Action{int}, TabViewItem[])" path="/remarks"/></remarks>
    public static TabViewNode TabView(params TabViewItem[] tabs)
    {
        var selected = new Signal<int>(0);
        return TabView(() => selected.Value, i => selected.Value = i, tabs);
    }

    /// <summary>
    /// WinUI's <c>TabView</c> in its simple form: a strip of tab headers above the selected tab's content.
    /// </summary>
    /// <param name="selectedIndex">The selected tab's index; tracked.</param>
    /// <param name="select">Selects a tab.</param>
    /// <param name="tabs">The tabs.</param>
    /// <remarks>
    /// <para>
    /// The strip is 40 px high (8 px above 32 px tabs). Every tab gets the same width, the strip's width shared out
    /// between 100 and 240 px (WinUI's <c>TabWidthMode.Equal</c>); past that the strip scrolls, with 32 x 24 scroll
    /// buttons at its ends that scroll 50 px at a press and every 100 ms after 50 ms while held. Unselected tabs are
    /// transparent with a 1 px separator at their end (hidden beside the selected or hovered tab), the subtle layer
    /// fills under the pointer and pressed; the selected tab is filled like the content below it, rounded 8 px at its
    /// top, with a 1 px border on its top and sides and semibold 12 px text, and two 4 px concave "ears" where its sides
    /// meet the strip's bottom line (WinUI's <c>LeftRadiusRenderArc</c> and <c>RightRadiusRenderArc</c>).
    /// </para>
    /// <para>
    /// The strip is one <c>Tab</c> stop: the selected tab. The left and right arrows move focus between tabs (wrapping,
    /// mirrored in right-to-left layout), <c>Home</c> and <c>End</c> to the first and last; <c>Enter</c> or
    /// <c>Space</c> selects the focused tab; selection does not follow focus. Anywhere in the tabs,
    /// <c>Control</c>+<c>Tab</c> and <c>Control</c>+<c>Shift</c>+<c>Tab</c> select the next and previous tab
    /// (wrapping), and <c>Control</c>+<c>F4</c> asks to close the selected tab, as the middle mouse button does the tab
    /// under it. The selected tab is kept scrolled into view.
    /// </para>
    /// <para>
    /// This form takes a fixed set of tabs; for tabs the application removes, reorders, adds and drags to other windows,
    /// use the keyed form (<see cref="TabView{T, TKey}"/>).
    /// </para>
    /// <para>
    /// Accessibility: the strip's role is tab (Selection pattern, one required); each header is a tab item (SelectionItem
    /// pattern, name from the header); a close button is a button named "Close Tab". The strip stands for the tab view
    /// (<see cref="Node.SemanticStandIn"/>): it reports the tab view's <c>.TestId</c>.
    /// </para>
    /// </remarks>
    public static TabViewNode TabView(Func<int> selectedIndex, Action<int> select, params TabViewItem[] tabs)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(tabs);
        return new TabViewNode(selectedIndex, select, tabs);
    }
}

/// <summary>The tabs made by <see cref="FluentUI.TabView(Func{int}, Action{int}, TabViewItem[])"/>: the strip and the selected tab's content.</summary>
public sealed class TabViewNode : TabViewBase
{
    /// <summary>The tabs' height (<c>TabViewItemMinHeight</c>).</summary>
    public const float TabHeight = 32;

    /// <summary>The space above the tabs (<c>TabViewHeaderPadding</c>).</summary>
    public const float StripTop = 8;

    /// <summary>How far a scroll button scrolls (WinUI's <c>c_scrollAmount</c>).</summary>
    public const float ScrollStep = 50;

    private readonly Func<int> _selected;
    private readonly RowLayout[] _headers;

    internal TabViewNode(Func<int> selectedIndex, Action<int> select, TabViewItem[] tabs)
    {
        _selected = selectedIndex;
        _headers = new RowLayout[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var tab = new TabHeader(tabs[i], () => select(index));
            BuildHeader(tab, () => Selected == index, tab.Select);
            Tabs.Add(tab);
            _headers[i] = tab.Header;
        }

        ArrangeHeaders();

        // Rebuilt when the selection changes; the content's own reads are not the block's.
        Start(() =>
        {
            int selected = Selected;
            return selected < 0 ? null : Reactive.Untracked(tabs[selected].Content);
        });
    }

    /// <summary>The selected index, clamped to the tabs; tracked.</summary>
    public int Selected
    {
        get
        {
            int i = _selected();
            return Tabs.Count == 0 ? -1 : Math.Clamp(i, 0, Tabs.Count - 1);
        }
    }

    /// <summary>The tab headers, for tests and styling.</summary>
    public ReadOnlySpan<RowLayout> Headers => _headers;

    internal override int CurrentIndex => Selected;
}
