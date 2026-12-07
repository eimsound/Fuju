using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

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
    /// (wrapping), and <c>Control</c>+<c>F4</c> asks to close the selected tab.
    /// </para>
    /// <para>
    /// This form takes a fixed set of tabs; for tabs the application removes, reorders and adds, use the keyed form
    /// (<see cref="TabView{T, TKey}"/>). Not reproduced in either form: tearing tabs out, icons, the other width modes, and
    /// middle-click closing.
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
public sealed class TabViewNode : Layout
{
    /// <summary>The tabs' height (<c>TabViewItemMinHeight</c>).</summary>
    public const float TabHeight = 32;

    /// <summary>The space above the tabs (<c>TabViewHeaderPadding</c>).</summary>
    public const float StripTop = 8;

    /// <summary>How far a scroll button scrolls (WinUI's <c>c_scrollAmount</c>).</summary>
    public const float ScrollStep = 50;

    private readonly Func<int> _selected;
    private readonly Action<int> _select;
    private readonly TabViewItem[] _tabs;
    private readonly RowLayout[] _headers;
    private readonly RowLayout _row;
    private readonly ScrollViewNode _scroll;
    private readonly StackLayout _back;
    private readonly StackLayout _forward;
    private readonly StackLayout _content;
    private readonly Signal<bool> _focusInside = new(false);

    internal TabViewNode(Func<int> selectedIndex, Action<int> select, TabViewItem[] tabs)
    {
        _selected = selectedIndex;
        _select = select;
        _tabs = tabs;
        _headers = new RowLayout[tabs.Length];
        _row = new RowLayout();
        _row.Role(SemanticRole.TabList);
        SemanticStandIn = _row; // The tab list reports the tab view's test identifier.
        for (int i = 0; i < tabs.Length; i++)
        {
            RowLayout header = Header(i);
            _headers[i] = header;
            _row.Add(header);
        }

        _scroll = UI.ScrollView(_row, ScrollAxes.Horizontal).ScrollBars(false);
        _scroll.Focusable(false);
        _back = ScrollButton(-1);
        _forward = ScrollButton(1);
        _content = new StackLayout();
        _content.Style(TabViewStyles.Content).AlignItems(Align.Stretch).Role(SemanticRole.TabPanel);
        // Keyed by index, so that selecting another tab destroys this content and creates that one.
        // Rebuilt when the selection changes; the content's own reads are not the block's.
        _content.Add(UI.Dynamic(() =>
        {
            int selected = Selected;
            return selected < 0 ? null : Reactive.Untracked(_tabs[selected].Content);
        }));
        AddChild(_back);
        AddChild(_scroll);
        AddChild(_forward);
        AddChild(_content);
        this.OnControlKeyDown(OnKey);

        // The separators and the bottom line are painted here: they follow the selection, the headers' hover and the
        // strip's scrolling.
        Binding<int>.Start(this, () => Selected, static (n, _) => ((TabViewNode)n).InvalidatePaint());
        Binding<Point>.Start(this, () => _scroll.ScrollOffset, static (n, _) => ((TabViewNode)n).InvalidatePaint());
    }

    /// <summary>The selected index, clamped to the tabs; tracked.</summary>
    public int Selected
    {
        get
        {
            int i = _selected();
            return _tabs.Length == 0 ? -1 : Math.Clamp(i, 0, _tabs.Length - 1);
        }
    }

    /// <summary>The tab headers, for tests and styling.</summary>
    public ReadOnlySpan<RowLayout> Headers => _headers;

    /// <summary>The strip's scrolling container.</summary>
    public ScrollViewNode Strip => _scroll;

    /// <summary>The scroll buttons, shown while the strip overflows.</summary>
    public (Node Back, Node Forward) ScrollButtons => (_back, _forward);

    private int SelectedUntracked => Reactive.Untracked(() => Selected);

    private RowLayout Header(int index)
    {
        TabViewItem tab = _tabs[index];
        TextNode text = UI.Text(tab.Header).FontSize(12).FontWeight(() => Selected == index ? 600 : 400).MaxLines(1);
        RowLayout header = UI.Row(text.Grow()).AlignItems(Align.Center).MinHeight(TabHeight);
        header.Padding(start: 8, top: 3, end: tab.OnClose is null ? 8 : 4, bottom: 3)
            .Style(TabViewStyles.Header)
            .Style(() => Selected == index ? TabViewStyles.SelectedHeader : TabViewStyles.UnselectedHeader)
            .Selectable(() => Selected == index, () => _select(index), enterSelects: true)
            .Role(SemanticRole.Tab)
            .TabStop(() => !_focusInside.Value && Selected == index)
            .OnFocusChanged(focused => _focusInside.Value = focused || IsFocusInStrip());
        header.BorderWidths = new Insets(1, 1, 1, 0);
        if (tab.OnClose is { } close)
        {
            StackLayout button = UI.Stack(UI.Icon(Glyphs.Clear).Width(12).Height(12)).AlignItems(Align.Center).Width(32).Height(24)
                .Style(TabViewStyles.CloseButton).Clickable(close).Focusable(false).Semantics(static s => s.Name(ControlStrings.Current.CloseTab));
            button.Padding(0);
            header.Add(UI.Stack(button).Padding(start: 4));
        }

        var probe = new HoverProbe(this);
        header.Add(probe);
        probe.InteractionStateFrom(header);
        return header;
    }

    private StackLayout ScrollButton(int direction)
    {
        // WinUI's scroll buttons draw CaretLeftSolid8 and CaretRightSolid8 (U+EDD9, U+EDDA) at TabViewItemScrollButonFontSize 8;
        // the official 12 px carets fill half their box where those fill most of their em, so they are drawn 14 px wide
        // to take the same space (as the scroll bar's).
        Node glyph = UI.Icon(direction < 0 ? Glyphs.CaretStart : Glyphs.CaretEnd).Width(14).Height(14);
        StackLayout button = UI.Stack(glyph).AlignItems(Align.Center).Width(32).Height(24)
            .Style(TabViewStyles.ScrollButton)
            .Repeating(() => _scroll.ScrollBy(direction * ScrollStep, 0, animate: true), 50, 100)
            .Focusable(false)
            .Semantics(direction < 0
                ? static s => s.Name(ControlStrings.Current.ScrollTabListBackward) // Source: TabView Resources.resw, TabViewScrollDecreaseButtonTooltip.
                : static s => s.Name(ControlStrings.Current.ScrollTabListForward)) // Source: TabView Resources.resw, TabViewScrollIncreaseButtonTooltip.
            .Visible(() => _scroll.MaxScrollOffset.X > 0.5f);
        return button;
    }

    private bool IsFocusInStrip() => WindowHost?.FocusedNode is { } focused && _row.IsAncestorOrSelf(focused);

    /// <summary>Whether a tab's separator shows: not beside the selected tab, nor at a tab under the pointer.</summary>
    internal bool ShowsSeparator(int index) => ShowsSeparator(_headers, index, Selected);

    internal static bool ShowsSeparator(ReadOnlySpan<Node> headers, int index, int selected)
    {
        if (index == selected || index + 1 == selected)
            return false;
        bool hovered = headers[index].GetInteraction() is { IsHovered: true } ||
                       (index + 1 < headers.Length && headers[index + 1].GetInteraction() is { IsHovered: true });
        return !hovered;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : 600;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : 300;

        // TabWidthMode.Equal: the strip's width shared out, between 100 and 240 px; the 4 px header and footer of the
        // strip's list take their share.
        int count = Math.Max(1, _tabs.Length);
        float tabWidth = Math.Clamp(children.Grid.RoundDown((width - 8) / count), 100, 240); // On the grid, so that the tabs still fit.
        for (int i = 0; i < _headers.Length; i++)
            _headers[i].FixedWidth = tabWidth;
        bool overflow = (tabWidth * _tabs.Length) + 8 > width;
        float buttons = overflow ? 43 : 0; // Each button's container: 32 plus 8 and 3 of padding.
        float stripWidth = MathF.Max(0, width - (2 * buttons));
        float strip = StripTop + TabHeight;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            if (node == _scroll)
            {
                child.Measure(Constraints.Tight(new Size(stripWidth, TabHeight)));
                child.Place(buttons + 4, StripTop);
            }
            else if (node == _back || node == _forward)
            {
                child.Measure(new Constraints(0, 32, 0, 24));
                float x = node == _back ? 8 : width - 8 - 32;
                child.Place(x, strip - 3 - 24);
            }
            else
            {
                child.Measure(Constraints.Tight(new Size(width, MathF.Max(0, height - strip))));
                child.Place(0, strip);
            }
        }

        return constraints.Constrain(new Size(width, height));
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context) =>
        PaintStrip(context, context.Theme, Bounds.Size.Width,
            new Rect(_scroll.Bounds.Origin.X, _scroll.Bounds.Origin.Y, _scroll.Bounds.Size.Width, _scroll.Bounds.Size.Height),
            _row.Bounds.Origin.X, _row.Children, Selected);

    /// <inheritdoc/>
    protected override void PaintChildren(PaintContext context)
    {
        base.PaintChildren(context);
        PaintStripOverlay(context, context.Theme, Bounds.Size.Width,
            new Rect(_scroll.Bounds.Origin.X, _scroll.Bounds.Origin.Y, _scroll.Bounds.Size.Width, _scroll.Bounds.Size.Height),
            _row.Bounds.Origin.X, _row.Children, Selected, IsRightToLeft);
    }

    /// <summary>
    /// Paints the strip's bottom border line, opening under the selected tab.
    /// </summary>
    internal static void PaintStrip(PaintContext context, Theme theme, float totalWidth, Rect viewport, float rowX,
        ReadOnlySpan<Node> headers, int selected)
    {
        Color line = theme.Get(TabViewStyles.Line);
        float y = StripTop + TabHeight - 1;
        if (selected < 0 || selected >= headers.Length)
        {
            context.FillRect(new Rect(0, y, totalWidth, 1), line);
            return;
        }

        Node tab = headers[selected];
        float left = Math.Clamp(viewport.X + rowX + tab.Bounds.Origin.X, viewport.X, viewport.Right);
        float right = Math.Clamp(viewport.X + rowX + tab.Bounds.Origin.X + tab.Bounds.Size.Width, viewport.X, viewport.Right);
        context.FillRect(new Rect(0, y, left, 1), line);
        context.FillRect(new Rect(right, y, totalWidth - right, 1), line);
    }

    /// <summary>
    /// Paints the tab strip's separators and the selected tab's concave ears and outward-flared background above the
    /// header strip so opaque adjacent headers (such as in high contrast or hover) do not cover them.
    /// </summary>
    internal static void PaintStripOverlay(PaintContext context, Theme theme, float totalWidth, Rect viewport, float rowX,
        ReadOnlySpan<Node> headers, int selected, bool rightToLeft)
    {
        Color separator = theme.Get(TabViewStyles.Separator);
        bool clipped = context.PushClip(viewport, default);
        for (int i = 0; i < headers.Length; i++)
        {
            // A 1 x 16 px separator at the tab's end edge.
            if (clipped && ShowsSeparator(headers, i, selected))
            {
                Node header = headers[i];
                float x = viewport.X + rowX + header.Bounds.Origin.X;
                context.FillRect(new Rect(rightToLeft ? x : x + header.Bounds.Size.Width - 1, viewport.Y + 8, 1, 16), separator);
            }
        }

        if (clipped)
            context.PopClip();

        if (selected < 0 || selected >= headers.Length)
            return;
        Color line = theme.Get(TabViewStyles.Line);
        Color flare = theme.Get(TabViewStyles.SelectedBackground);
        float y = StripTop + TabHeight - 1;
        Node tab = headers[selected];
        float left = viewport.X + rowX + tab.Bounds.Origin.X;
        float right = left + tab.Bounds.Size.Width;
        if (left >= viewport.X && left <= viewport.Right && left - EarSize >= 0)
        {
            context.FillPath(s_leftFlare, new Point(left - EarSize, y + 1 - EarSize), 1, flare);
            context.FillPath(s_leftEar, new Point(left - EarSize, y + 1 - EarSize), 1, line);
        }

        if (right >= viewport.X && right <= viewport.Right && right + EarSize <= totalWidth)
        {
            context.FillPath(s_rightFlare, new Point(right, y + 1 - EarSize), 1, flare);
            context.FillPath(s_rightEar, new Point(right, y + 1 - EarSize), 1, line);
        }
    }

    // Source: microsoft-ui-xaml TabView.xaml, LeftRadiusRenderArc and RightRadiusRenderArc (4 x 4, bottom-aligned with
    // the item, filled with TabViewBorderBrush, 4 px outside the selected item on either side).
    private const float EarSize = 4;
    private static readonly VectorPath s_leftEar = VectorPath.Parse("M4 0C4 1.19469 3.47624 2.26706 2.64582 3H0C1.65685 3 3 1.65685 3 0H4Z");
    private static readonly VectorPath s_rightEar = VectorPath.Parse("M0 0C0 1.19469 0.523755 2.26706 1.35418 3H4C2.34315 3 1 1.65685 1 0H0Z");

    // Source: microsoft-ui-xaml TabViewItem.cpp, UpdateTabGeometry: the selected item's background (SelectedBackgroundPath,
    // TabViewItemHeaderBackgroundSelected) is the tab's rounded top widened by 4 px either side in its bottom 4 px, each
    // side curving out concavely ("a 4,4 0 0 0 4,-4" and "a 4,4 0 0 0 4,4", centred 4 px outside the item and 4 px above
    // its bottom). The header fills the tab itself; these are the two corner pieces outside it, just inside the ears.
    private static readonly VectorPath s_leftFlare = VectorPath.Parse("M0 4A4 4 0 0 0 4 0V4Z");
    private static readonly VectorPath s_rightFlare = VectorPath.Parse("M0 0A4 4 0 0 0 4 4H0Z");

    private void OnKey(KeyEventArgs e)
    {
        KeyModifiers mods = e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.Shift);
        int count = _tabs.Length;
        if (count == 0)
            return;
        int selected = SelectedUntracked;
        if (e.Key == Key.Tab && (mods & ~KeyModifiers.Shift) == KeyModifiers.Control)
        {
            _select(((selected + ((mods & KeyModifiers.Shift) != 0 ? count - 1 : 1)) % count + count) % count);
            e.Handled = true;
            return;
        }

        if (e.Key.Named == NamedKey.F4 && mods == KeyModifiers.Control)
        {
            _tabs[selected].OnClose?.Invoke();
            e.Handled = true;
            return;
        }

        int focused = e.Target is RowLayout header ? Array.IndexOf(_headers, header) : -1;
        if (focused < 0 || mods != KeyModifiers.None)
            return;
        bool rtl = IsRightToLeft;
        int next = e.Key.Named switch
        {
            NamedKey.ArrowRight => focused + (rtl ? -1 : 1),
            NamedKey.ArrowLeft => focused + (rtl ? 1 : -1),
            NamedKey.Home => 0,
            NamedKey.End => count - 1,
            _ => int.MinValue,
        };
        if (next == int.MinValue)
            return;
        e.Handled = true;
        _headers[((next % count) + count) % count].Focus(); // Focus only: selection does not follow it.
    }

    /// <summary>Follows a header's hover, so that the separators beside it are painted again.</summary>
    private sealed class HoverProbe(TabViewNode tabs) : Node
    {
        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => default;

        /// <inheritdoc/>
        protected override void OnStateSourceChanged() => tabs.InvalidatePaint();
    }
}
