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

    /// <summary>Names the node by another node's text: a text field by the label next to it. A name set with <c>.AccessibleName</c> wins.</summary>
    public static T LabelledBy<T>(this T node, Node label)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(label);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.LabelledBy = label;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Describes the node by another node's text (a hint below a field).</summary>
    public static T DescribedBy<T>(this T node, Node description)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(description);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.DescribedBy = description;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Says that the node controls another: a tab its panel, a button the region it shows.</summary>
    public static T Controls<T>(this T node, Node controlled)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(controlled);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Controls = controlled;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Says that the node owns another that sits elsewhere in the tree (a menu button the menu in its popup).</summary>
    public static T Owns<T>(this T node, Node owned)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(owned);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.Owns = owned;
        node.OnSemanticsDataChanged();
        return node;
    }

    /// <summary>Says that the node is the popup of another: a menu of the button that opened it.</summary>
    public static T PopupFor<T>(this T node, Node owner)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!SemanticTree.IsSupported)
            return node; // Without accessibility, nothing is kept: the switch is trimmed to a constant.
        node.SemanticsData.PopupFor = owner;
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
    /// Adds an action assistive technologies offer for the node under a name, besides its click ("Delete",
    /// "Reply"): what a context menu or a swipe would do for a pointer user.
    /// </summary>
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
}
