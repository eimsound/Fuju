using Fuju.Accessibility;

namespace Fuju;

/// <summary>
/// Accessibility modifiers: what a node is to assistive technologies (screen readers, voice control, switch
/// access). The built-in controls need none of them: their behaviours say what they are.
/// </summary>
/// <remarks>
/// <para>
/// <b>The semantic tree.</b> Each window keeps a tree of the elements assistive technologies see, derived from the
/// node tree: nodes that are controls (clickable, checkable, adjustable, selectable, focusable), text, scroll
/// containers, lists, text fields, named images, and nodes with any modifier below. Plain layout containers are not
/// elements; their content belongs to the nearest element above them. The tree is built only when an assistive
/// technology first asks, and kept current from the same invalidation that drives layout and painting, so an
/// application nobody inspects pays nothing at run time.
/// </para>
/// <para>
/// <b>Names.</b> A button, check box, radio button, switch, link, tab, menu item, list option, heading or cell takes
/// its name from the text inside it, which is then not exposed separately; <c>.AccessibleName(...)</c> overrides it,
/// and <c>.LabelledBy(label)</c> names a node by another's text (a field by the label beside it).
/// </para>
/// </remarks>
public static partial class Modifiers
{
    /// <summary>Sets what the node is to assistive technologies, overriding the role its behaviour or type gives it.</summary>
    public static T Role<T>(this T node, SemanticRole role)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Role = role;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Sets the name a screen reader says for the node ("Save", "Volume"), overriding the text content a button or
    /// check box would take its name from. <see langword="null"/> goes back to the content. A node with a name and
    /// no other role is exposed as a group.
    /// </summary>
    [Modifier]
    public static T AccessibleName<T>(this T node, string? name)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        NodeSemantics data = node.SemanticsData;
        if (data.HasName == name is not null && string.Equals(data.Name, name, StringComparison.Ordinal))
            return node;
        data.HasName = name is not null;
        data.Name = name;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Sets a description: more about the node, read after its name and role.</summary>
    [Modifier]
    public static T AccessibleDescription<T>(this T node, string? description)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        NodeSemantics data = node.SemanticsData;
        if (data.HasDescription == description is not null && string.Equals(data.Description, description, StringComparison.Ordinal))
            return node;
        data.HasDescription = description is not null;
        data.Description = description;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Names the node by other nodes' text, joined in order: a text field by the label next to it. A name set with
    /// <c>.AccessibleName</c> wins.
    /// </summary>
    public static T LabelledBy<T>(this T node, params Node[] labels)
        where T : Node => node.Relate(SemanticRelation.LabelledBy, labels);

    /// <summary>Describes the node by other nodes' text, joined in order (a hint below a field).</summary>
    public static T DescribedBy<T>(this T node, params Node[] descriptions)
        where T : Node => node.Relate(SemanticRelation.DescribedBy, descriptions);

    /// <summary>Says that the node controls others: a tab its panel, a button the region it shows.</summary>
    public static T Controls<T>(this T node, params Node[] controlled)
        where T : Node => node.Relate(SemanticRelation.Controls, controlled);

    /// <summary>Says that other nodes give more about this one: a footnote, a longer explanation, a chart's data table.</summary>
    /// <remarks>Only the web and tests receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public static T Details<T>(this T node, params Node[] details)
        where T : Node => node.Relate(SemanticRelation.Details, details);

    /// <summary>Says that another node shows what is wrong with this one's value (an error below a field); read when the node is invalid.</summary>
    /// <remarks>While the node is invalid, the web receives the relation and every system but Android the message in the description (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public static T ErrorMessage<T>(this T node, Node message)
        where T : Node => node.Relate(SemanticRelation.ErrorMessage, [message]);

    /// <summary>
    /// Says that reading goes on at other nodes after this one, where the order to read in is not the order of the tree
    /// (a column of an article continued elsewhere); a screen reader offers to follow it.
    /// </summary>
    /// <remarks>Only the web and tests receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public static T FlowsTo<T>(this T node, params Node[] next)
        where T : Node => node.Relate(SemanticRelation.FlowsTo, next);

    private static T Relate<T>(this T node, SemanticRelation relation, Node[] targets)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(targets);
        foreach (Node target in targets)
            ArgumentNullException.ThrowIfNull(target, nameof(targets));
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.SetRelation(relation, targets.Length == 0 ? null : targets);
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Says that the node is the current one among related nodes, and of which kind: the page a navigation shows, the step
    /// a wizard is at, today in a calendar. <see langword="null"/> takes it back. A selected item of a list or tab strip
    /// is selected, not current; current is for what has no selection to show it.
    /// </summary>
    /// <remarks>The web and Windows receive it as a state; macOS, Linux and iOS read its kind in the description ("Current page"); Android does not receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    [Modifier]
    public static T AccessibleCurrent<T>(this T node, SemanticCurrent? current)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        NodeSemantics data = node.SemanticsData;
        if (data.Current == current)
            return node;
        data.Current = current;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Hides the node and everything inside it from assistive technologies (<see langword="true"/>), or shows it
    /// again: for decoration, or for content that is exposed another way. The node is still drawn and still reacts.
    /// </summary>
    [Modifier]
    public static T AccessibilityHidden<T>(this T node, bool hidden)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        NodeSemantics data = node.SemanticsData;
        if (data.Hidden == hidden)
            return node;
        data.Hidden = hidden;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Hides the node and everything inside it from assistive technologies; see <see cref="AccessibilityHidden{T}(T, bool)"/>.</summary>
    public static T AccessibilityHidden<T>(this T node)
        where T : Node => node.AccessibilityHidden(true);

    /// <summary>
    /// Makes changes of the node's text announced while the user is somewhere else (a status line, a count of
    /// results). <see cref="Accessibility.LiveRegion.Assertive"/> interrupts; use it for what is urgent.
    /// </summary>
    public static T LiveRegion<T>(this T node, LiveRegion live = Accessibility.LiveRegion.Polite)
        where T : Node
    {
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Live = live;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Makes the node a heading of a level from 1 (the most important) to 6: screen readers list and jump between headings.</summary>
    public static T Heading<T>(this T node, int level = 1)
        where T : Node
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        NodeSemantics data = node.SemanticsData;
        data.Role = SemanticRole.Heading;
        data.HeadingLevel = level;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Describes the node with a function, for what the other modifiers do not cover: a state, a value, a position in
    /// a set. It runs while an assistive technology is attached, after the node's behaviour has described it, and
    /// again whenever state it read changes; see <see cref="SemanticsBuilder"/>.
    /// </summary>
    /// <example><c>.Semantics(s =&gt; s.Role(SemanticRole.Status).Value($"{Unread} unread"))</c></example>
    public static T Semantics<T>(this T node, Action<SemanticsBuilder> describe)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(describe);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Describe += describe;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Attaches a behaviour object that describes the node to assistive technologies and carries out their requests
    /// (<see cref="SemanticAction.Increment"/> on a custom gauge, <see cref="SemanticAction.Expand"/> on a custom
    /// disclosure): for a control the application builds itself, which the other modifiers cannot fully describe.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="ISemanticBehaviour.Describe"/> runs while an assistive technology is attached, after the node's type
    /// and any built-in behaviour (a <c>.Checkable</c>, an <c>.Adjustable</c>) have described it and before the other
    /// accessibility modifiers apply, so <c>.AccessibleName(...)</c> still wins; it is tracked like a binding.
    /// <see cref="ISemanticBehaviour.Perform"/> is tried first for every request, before the node's own handling; return
    /// <see langword="false"/> to leave a request to it. A node has one such object: attaching another replaces it.
    /// </para>
    /// <para>The node becomes an element of the semantic tree. Without accessibility (<c>FujuAccessibility=false</c>) nothing is kept.</para>
    /// </remarks>
    public static T Semantics<T>(this T node, ISemanticBehaviour behaviour)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(behaviour);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Behaviour = behaviour;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Attaches elements that are not nodes to the node: the parts of what it draws that a user explores one by one (the
    /// points of a chart drawn on a canvas, the markers of a map). See <see cref="Accessibility.SemanticItems"/>. A node
    /// has one set of items: attaching another replaces it.
    /// </summary>
    public static T SemanticItems<T>(this T node, SemanticItems items)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Items = items;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Attaches the text the node draws itself, exposed line by line to assistive technologies (an editor's, a
    /// terminal's). See <see cref="Accessibility.SemanticText"/>. Attaching another replaces it.
    /// </summary>
    public static T SemanticText<T>(this T node, SemanticText text)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Text = text;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Adds an action assistive technologies offer for the node under a name, besides its click ("Delete",
    /// "Reply"): what a context menu or a swipe would do for a pointer user.
    /// </summary>
    /// <remarks>Only the web and tests receive custom actions: offer the action another way too (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public static T AccessibleAction<T>(this T node, string name, Action action)
        where T : Node
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(action);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.AddCustomAction(name, action);
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>
    /// Adds an action whose name is read in the node's scope. A change of language or another tracked value
    /// updates the name while keeping the action and its identifier.
    /// </summary>
    /// <remarks>Offer the action another way too, such as a keyboard shortcut or a context menu.</remarks>
    public static T AccessibleAction<T>(this T node, Func<string> name, Action action)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(action);
        if (!SemanticTree.IsSupported)
            return node;
        node.SemanticsData.AddCustomAction(name, action);
        node.OnSemanticsDataChanged();
        return node;
    }
}
