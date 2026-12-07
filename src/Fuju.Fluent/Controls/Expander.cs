using Fuju.Accessibility;
using System.Numerics;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A header that shows and hides content below it: WinUI's <c>Expander</c>, expanding downwards.
    /// </summary>
    /// <param name="header">The header's text.</param>
    /// <param name="content">Creates the content, the first time it is expanded; it is kept while collapsed.</param>
    /// <param name="isExpanded">Whether it is expanded, if the application keeps it; tracked. Otherwise the expander keeps it, collapsed at first.</param>
    /// <param name="setExpanded">Writes the new state when the user toggles it.</param>
    /// <remarks>
    /// <para>
    /// A card: the header at least 48 px high with 16 px before its text and a 32 px chevron button 8 px from the end
    /// (it shows the subtle fills under the pointer and when pressed); the content below in the secondary card fill,
    /// with 16 px padding and no top border. Expanding slides the content down from behind the header over 333 ms
    /// (<c>cubic-bezier(0, 0, 0, 1)</c>); collapsing slides it back over 167 ms (<c>cubic-bezier(1, 1, 0, 1)</c>), then
    /// removes it from the layout, as WinUI does. The chevron flips with the timing of WinUI's
    /// <c>AnimatedChevronUpDownSmallVisualSource</c> and is nudged while the header is pressed (see <c>ExpanderChevronNode</c>).
    /// </para>
    /// <para>
    /// A click on the header, <c>Space</c> released or <c>Enter</c> toggles it. Accessibility: role button (WinUI's
    /// expander header); ExpandCollapse pattern (expanded or collapsed; Expand, Collapse); name from the header. The
    /// header stands for the expander (<see cref="Node.SemanticStandIn"/>): it reports the expander's <c>.TestId</c>.
    /// </para>
    /// </remarks>
    public static ColumnLayout Expander(string header, Func<Node> content, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(content);
        Signal<bool>? own = isExpanded is null ? new Signal<bool>(false) : null;
        Func<bool> read = isExpanded ?? (() => own!.Value);
        Action<bool> write = setExpanded is not null
            ? (own is null ? setExpanded : v => { own.Value = v; setExpanded(v); })
            : (own is not null ? v => own.Value = v : static _ => { });

        StackLayout chevron = Stack().AlignItems(Align.Center).Width(32).Height(32).Style(ExpanderStyles.Chevron);
        RowLayout headerRow = Row(Text(header).Grow(), Stack(chevron).Padding(start: 20, end: 8))
            .AlignItems(Align.Center)
            .Padding(start: 16)
            .MinHeight(48)
            .Style(ExpanderStyles.Header)
            .Style(() => read() ? ExpanderStyles.HeaderExpanded : ExpanderStyles.HeaderCollapsed)
            .Checkable(read, write, keypad: false);
        headerRow.BorderWidths = new Insets(1);
        headerRow.ClicksOnEnter();
        // WinUI: a button with the ExpandCollapse pattern; expanding and collapsing click it.
        headerRow.Role(SemanticRole.Button).Semantics(s => s.NotToggled().Expanded(read()).Actions(read() ? SemanticActions.Collapse : SemanticActions.Expand));
        chevron.InteractionStateFrom(headerRow);
        chevron.Add(new ExpanderChevronNode(12, 12, read, headerRow)); // ExpanderChevronGlyphSize

        var body = new ExpanderBody(content, read);
        ColumnLayout expander = Column(headerRow, body).MinWidth(96).AlignItems(Align.Stretch);
        expander.SemanticStandIn = headerRow;
        return expander;
    }
}

/// <summary>The expander's content area: clips its content and slides it in and out from behind the header.</summary>
internal sealed class ExpanderBody : Layout, IAnimator
{
    private static readonly Motion Expand = Motion.Milliseconds(333, Easing.FastOutSlowIn); // Source: Expander_themeresources.xaml, the expand storyboard (333 ms, 0,0,0,1).
    private static readonly Motion Collapse = Motion.Milliseconds(167, Easing.CubicBezier(1, 1, 0, 1)); // Source: Expander_themeresources.xaml, the collapse storyboard (167 ms, 1,1,0,1).

    private readonly Func<Node> _create;
    private Node? _content;
    private Track _slide; // x: 0 shown, -1 hidden behind the header (as a fraction of the content's height).
    private bool _expanded;
    private AnimationClock? _clock;

    public ExpanderBody(Func<Node> create, Func<bool> isExpanded)
    {
        _create = create;
        ClipsContent = true;
        IsVisible = false;
        _slide.Value = new Vector4(-1, 0, 0, 0);
        Binding<bool>.Start(this, isExpanded, static (n, v) => ((ExpanderBody)n).OnExpanded(v));
    }

    /// <summary>How far the content is shown now, from -1 (behind the header) to 0, for tests.</summary>
    internal float Slide => _slide.Value.X;


    private void OnExpanded(bool expanded)
    {
        if (expanded == _expanded)
            return;
        _expanded = expanded;
        if (expanded && _content is null)
        {
            Node content = _create() ?? throw new InvalidOperationException("The expander's content was null.");
            var card = new StackLayout();
            card.Add(content);
            card.Padding(16).Style(ExpanderStyles.Content);
            card.BorderWidths = new Insets(1, 0, 1, 1);
            _content = card;
            AddChild(card);
        }

        if (expanded)
            IsVisible = true;
        AnimationClock? clock = WindowHost is { IsShowing: true } host && !host.Clock.ReducesMotion ? host.Clock : null;
        Vector4 target = new(expanded ? 0 : -1, 0, 0, 0);
        if (clock is null)
        {
            _slide.Stop();
            _slide.Value = target;
            IsVisible = expanded;
            InvalidateLayout();
            return;
        }

        _slide.StartTween(_slide.Value, target, expanded ? Expand : Collapse);
        _clock = clock;
        clock.Add(this);
        InvalidateLayout();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _slide.Advance(now, reduceMotion);
        if (!running && !_expanded)
            IsVisible = false; // Collapsed: out of the layout once it has slid away.
        InvalidateLayout();
        return running;
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild child = children[0];
        Size size = child.Measure(new Constraints(constraints.MinWidth, constraints.MaxWidth, 0, float.PositiveInfinity));
        float open = Math.Clamp(1f + _slide.Value.X, 0f, 1f);
        child.Place(0, (open - 1f) * size.Height);
        return constraints.Constrain(new Size(size.Width, size.Height * open));
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _slide.Stop();
        _slide.Value = new Vector4(_expanded ? 0 : -1, 0, 0, 0);
        IsVisible = _expanded;
        base.OnUnmount();
    }
}
