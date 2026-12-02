namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Makes the node's subtree a selection area: one selection across all the text in it. The user drags across
    /// texts, double-clicks a word, triple-clicks a paragraph (dragging on by words or paragraphs), extends with
    /// <c>Shift</c> and a click or the movement keys, selects all and copies with the system's keys. With
    /// <see langword="false"/>, the subtree is left out of every area around it instead.
    /// </summary>
    /// <param name="node">The container; on the root, the whole page.</param>
    /// <param name="enabled">Whether the subtree is an area (<see langword="true"/>) or is left out of the one around it.</param>
    /// <remarks>
    /// <para>
    /// Every text in the subtree takes part without <c>.Selectable()</c>, and so does a node with a participant attached
    /// (<c>.SelectionParticipant(...)</c>); the order is the tree's. Left out: text inside a control that takes presses
    /// (a button, a link, a check box, a menu item, a tab, a list row with a click handler, anything dragged), inside a
    /// text box (its own selection) and inside a nested <c>.SelectionArea()</c>, which is an area of its own the outer
    /// selection passes over (a nested <c>.SelectionArea(SelectionAreaMode.Joined)</c> is part of this one instead). A press on a link or a button inside the area clicks it and selects nothing; links in the
    /// text stay <c>Tab</c> stops.
    /// </para>
    /// <para>
    /// The node takes focus from a press on its text and shows the text cursor over the text, but it is not a
    /// <c>Tab</c> stop unless <c>.TabStop(true)</c> makes it one. Dragging beyond the edge of a scrolling container
    /// scrolls it while the pointer is held there. Copying puts a line break between participants; a container can
    /// supply the content of its part instead (<c>.SelectionContent(...)</c>). <see cref="Fuju.SelectionArea.Of"/> reads
    /// and changes the selection from code. The area has an accessible "Copy" action.
    /// </para>
    /// </remarks>
    public static T SelectionArea<T>(this T node, bool enabled = true)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        NodeSelection marker = NodeSelection.Of(node);
        if (!enabled)
        {
            marker.Excluded = true;
            return node;
        }

        SetArea(node, marker, joins: false);
        return node;
    }

    /// <summary>
    /// Makes the node's subtree a selection area in a given mode: <see cref="SelectionAreaMode.Independent"/> as
    /// <c>.SelectionArea()</c> does, or <see cref="SelectionAreaMode.Joined"/> for content that is selectable wherever
    /// it is put, as a component's is: an area of its own where no area is around it, and part of the area around it
    /// where there is one.
    /// </summary>
    /// <param name="node">The container.</param>
    /// <param name="mode">Whether the area stands alone or joins the one around it.</param>
    /// <remarks>
    /// A joined area inside another area is not an area: its text and participants are members of the outer one, in
    /// the tree's order, so a drag runs from the text before it through it and out again, and select all and copy take
    /// it with the rest. Its <c>.SelectionContent(...)</c> provider supplies its part of the copy there as it does on
    /// its own. Joined areas nest: the outermost is the area. It is what <c>.Selectable()</c> is for one text.
    /// </remarks>
    /// <example><c>Column(blocks).SelectionArea(SelectionAreaMode.Joined)</c></example>
    public static T SelectionArea<T>(this T node, SelectionAreaMode mode)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        SetArea(node, NodeSelection.Of(node), joins: mode == SelectionAreaMode.Joined);
        return node;
    }

    private static void SetArea(Node node, NodeSelection marker, bool joins)
    {
        if (marker.Area is { } area)
        {
            area.SetJoins(joins); // A selectable text that is made an area keeps its one.
            return;
        }

        area = new Fuju.SelectionArea(node, joins);
        marker.Area = area;
        area.Install();
    }

    /// <summary>
    /// Makes the node take part in the selection of the area around it with content of its own: an image, a formula, a
    /// chart. The participant answers where a point falls, where a range is, what a range copies as, and draws its own
    /// highlight when told its part.
    /// </summary>
    /// <param name="node">The node; points and rectangles are in its coordinates.</param>
    /// <param name="participant">The content.</param>
    /// <remarks>Its place in the selection is the node's place in the tree. Nothing inside the node is searched for other participants.</remarks>
    public static T SelectionParticipant<T>(this T node, ISelectionParticipant participant)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(participant);
        NodeSelection.Of(node).Participant = participant;
        return node;
    }

    /// <summary>
    /// Supplies the copied content of the part of a selection that lies inside the node, in place of its participants'
    /// text joined by line breaks: a Markdown block gives its source, a table its rows as tab-separated lines.
    /// </summary>
    /// <param name="node">The container.</param>
    /// <param name="provider">
    /// Given the part (whether all of it is selected, otherwise the first and the last selected participants with their
    /// positions) and the content being built, appends to it (and may set other formats) and returns
    /// <see langword="true"/>; or returns <see langword="false"/> to let its participants be copied as usual.
    /// </param>
    /// <remarks>
    /// The outermost container that answers wins: one inside it is not asked. A line break separates what it writes
    /// from the participants before it, as between two participants.
    /// </remarks>
    public static T SelectionContent<T>(this T node, Func<SelectionPart, SelectionContent, bool> provider)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(provider);
        NodeSelection.Of(node).Provider = provider;
        return node;
    }
    /// <summary>
    /// Gives the text an item of the list copies as when all of it is selected, straight from the item's data, so that
    /// copying a selection through items that are not on screen does not build them.
    /// </summary>
    /// <param name="list">The list, inside a selection area.</param>
    /// <param name="text">
    /// The item's text as its template would copy it: its texts (and participants) in order, a line break between two.
    /// It must return what the built item would; the copy does not check.
    /// </param>
    /// <remarks>
    /// Every item that is wholly selected is copied through it, on screen or not, so that what is copied does not depend
    /// on where the list is scrolled. An item where the selection starts or ends part-way is built from the template and
    /// cut at the selection's positions. Without it, wholly selected items out of view are built from the template too,
    /// read and dropped.
    /// </remarks>
    public static ListNode<T, TKey> SelectionText<T, TKey>(this ListNode<T, TKey> list, Func<T, string> text)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(text);
        list.SetSelectionText(text);
        return list;
    }

    /// <summary>
    /// Gives what an item of the list copies as when all of it is selected, its text and other formats, straight from
    /// the item's data: <c>.SelectionText(...)</c> for an item whose built form supplies formats besides plain text
    /// (a <c>.SelectionContent(...)</c> provider in its template), so that the copy has them for items out of view too.
    /// </summary>
    /// <param name="list">The list, inside a selection area.</param>
    /// <param name="content">
    /// Writes the item into what is being copied: its text with <see cref="SelectionContent.Append"/> (the area puts
    /// the line break before it), other formats with <see cref="SelectionContent.Set"/>, adding to what
    /// <see cref="SelectionContent.Get"/> returns, since the content holds every item copied before it. It must write
    /// what the built item would; the copy does not check.
    /// </param>
    /// <remarks>It replaces a <c>.SelectionText(...)</c> set before, and is used for the same items; see there.</remarks>
    /// <example>
    /// <c>List(...).SelectionItemContent((m, content) =&gt; { content.Append(m.Body); content.Set("text/html", content.Get("text/html") + m.Html); })</c>
    /// </example>
    public static ListNode<T, TKey> SelectionItemContent<T, TKey>(this ListNode<T, TKey> list, Action<T, SelectionContent> content)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(content);
        list.SetSelectionContent(content);
        return list;
    }
}

/// <summary>How a selection area (<c>.SelectionArea(mode)</c>) stands to an area around it.</summary>
public enum SelectionAreaMode : byte
{
    /// <summary>An area of its own wherever it is: the selection of an area around it passes over it.</summary>
    Independent,

    /// <summary>An area of its own where none is around it; inside another area, part of that area.</summary>
    Joined,
}
