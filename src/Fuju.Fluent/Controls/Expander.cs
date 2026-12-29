using Fuju.Accessibility;
using Fuju.Controls;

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
        return BuildExpander(Text(header).Grow(), null, content, isExpanded, setExpanded);
    }

    /// <summary>An <see cref="Expander(string, Func{Node}, Func{bool}?, Action{bool}?)"/> whose header text follows a function, such as a translated string.</summary>
    /// <param name="header">The header's text; tracked.</param>
    /// <param name="content">Creates the content, the first time it is expanded; it is kept while collapsed.</param>
    /// <param name="isExpanded">Whether it is expanded, if the application keeps it; tracked. Otherwise the expander keeps it, collapsed at first.</param>
    /// <param name="setExpanded">Writes the new state when the user toggles it.</param>
    public static ColumnLayout Expander(Func<string> header, Func<Node> content, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        return BuildExpander(Text(header).Grow(), null, content, isExpanded, setExpanded);
    }

    /// <summary>
    /// An <see cref="Expander(string, Func{Node}, Func{bool}?, Action{bool}?)"/> with any content in its header (WinUI's
    /// <c>Header</c> is an object): an icon, two lines of text, a badge, a switch.
    /// </summary>
    /// <param name="header">The header's content, given the width before the chevron and centred in the header's height.</param>
    /// <param name="content">Creates the content, the first time it is expanded; it is kept while collapsed.</param>
    /// <param name="isExpanded">Whether it is expanded, if the application keeps it; tracked. Otherwise the expander keeps it, collapsed at first.</param>
    /// <param name="setExpanded">Writes the new state when the user toggles it.</param>
    /// <param name="accessibleName">
    /// What assistive technologies call the header; tracked. Otherwise its name is the text in <paramref name="header"/>:
    /// give one when there is none (an icon alone) or it does not read as a name.
    /// </param>
    /// <remarks>
    /// Text in the header takes the header's colour in each state. The header has no padding above and below: content
    /// taller than its 48 px brings its own. A control in the header (a switch, a button) takes its own clicks and keys,
    /// which do not toggle the expander, and is an accessible element of its own that adds nothing to the header's name.
    /// </remarks>
    public static ColumnLayout Expander(Node header, Func<Node> content, Func<bool>? isExpanded = null, Action<bool>? setExpanded = null, Func<string>? accessibleName = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        return BuildExpander(Column(header).AlignItems(Align.Stretch).Grow(), accessibleName, content, isExpanded, setExpanded);
    }

    private static ColumnLayout BuildExpander(Node header, Func<string>? name, Func<Node> content, Func<bool>? isExpanded, Action<bool>? setExpanded)
    {
        ArgumentNullException.ThrowIfNull(content);
        Signal<bool>? own = isExpanded is null ? new Signal<bool>(false) : null;
        Func<bool> read = isExpanded ?? (() => own!.Value);
        Action<bool> write = setExpanded is not null
            ? (own is null ? setExpanded : v => { own.Value = v; setExpanded(v); })
            : (own is not null ? v => own.Value = v : static _ => { });

        StackLayout chevron = Stack().AlignItems(Align.Center).Width(32).Height(32).Style(ExpanderStyles.Chevron);
        RowLayout headerRow = Row(header, Stack(chevron).Padding(start: 20, end: 8))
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
        if (name is not null)
            headerRow.AccessibleName(name);
        chevron.InteractionStateFrom(headerRow);
        chevron.Add(new ExpanderChevronNode(12, 12, read, headerRow)); // ExpanderChevronGlyphSize

        CollapsibleNode body = Collapsible(read, () => ExpanderContent(content), ExpanderStyles.ExpandMotion, ExpanderStyles.CollapseMotion);
        ColumnLayout expander = Column(headerRow, body).MinWidth(96).AlignItems(Align.Stretch);
        expander.SemanticStandIn = headerRow;
        return expander;
    }

    private static StackLayout ExpanderContent(Func<Node> create)
    {
        Node content = create() ?? throw new InvalidOperationException("The expander's content was null.");
        StackLayout card = Stack(content).Padding(16).Style(ExpanderStyles.Content);
        card.BorderWidths = new Insets(1, 0, 1, 1);
        return card;
    }
}
