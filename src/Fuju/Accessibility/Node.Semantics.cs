using Fuju.Accessibility;

namespace Fuju;

// A node's part in the semantic tree: the application's accessibility data, the element the tree made for the
// node while an assistive technology is attached, and what built-in node types expose of themselves.
public abstract partial class Node
{
    /// <summary>
    /// Tells assistive technologies that something this node exposes changed in a way the semantic tree cannot see:
    /// a value a describer reads that is not tracked state. Tracked state, text, visibility, the enabled state,
    /// layout and focus are followed without it. Does nothing while no assistive technology is attached.
    /// </summary>
    /// <remarks>The node's <see cref="SemanticItems"/>, if it has any, are listed and described again as well.</remarks>
    public void InvalidateSemantics() => _host?.ActiveSemantics?.OnInvalidated(this);

    /// <summary>
    /// The elements this node draws itself, which are not nodes (a chart's data points, a map's markers), or
    /// <see langword="null"/>: by default those attached with <c>.SemanticItems(...)</c>. A node type that draws such parts
    /// overrides it; see <see cref="Accessibility.SemanticItems"/>.
    /// </summary>
    protected internal virtual SemanticItems? SemanticItems => _extras?.Semantics?.Items;

    /// <summary>What the application set with the accessibility modifiers, if anything.</summary>
    internal NodeSemantics? SemanticsDataOrNull => _extras?.Semantics;

    /// <summary>What the application set with the accessibility modifiers, allocated on first use.</summary>
    internal NodeSemantics SemanticsData => Extras.Semantics ??= new NodeSemantics();

    /// <summary>The application changed the node's accessibility data.</summary>
    internal void OnSemanticsDataChanged() => _host?.ActiveSemantics?.OnSemanticsDataChanged(this);

    /// <summary>The element of the semantic tree made for this node, while an assistive technology is attached and the node is exposed.</summary>
    internal SemanticRecord? SemanticRecord
    {
        get => _extras?.SemanticRecord;
        set
        {
            if (value is not null)
                Extras.SemanticRecord = value;
            else if (_extras is not null)
                _extras.SemanticRecord = null;
        }
    }

    /// <summary>
    /// The node inside this one whose accessibility element stands for this node, for a control that is not an element
    /// itself: a number box's field, an expander's header, a tab view's tab list. While this node has no element of its
    /// own, the stand-in's element reports this node's <see cref="TestIdentifier"/> as its automation identifier, unless
    /// the stand-in has an identifier of its own; once this node is an element (given a name or a role, say), the
    /// identifier is its own element's. <see langword="null"/> if none.
    /// </summary>
    public Node? SemanticStandIn
    {
        get => _extras?.SemanticStandIn;
        set
        {
            Node? old = _extras?.SemanticStandIn;
            if (old == value)
                return;
            if (old?._extras is { } oldExtras && oldExtras.StandsInFor == this)
                oldExtras.StandsInFor = null;
            Extras.SemanticStandIn = value;
            if (value is not null)
                value.Extras.StandsInFor = this;
            if (_host?.ActiveSemantics is { } tree)
            {
                tree.OnPropertiesChangedIfElement(old);
                tree.OnPropertiesChangedIfElement(value);
            }
        }
    }

    /// <summary>The node whose <see cref="SemanticStandIn"/> this node is, if any.</summary>
    internal Node? StandsInFor => _extras?.StandsInFor;

    /// <summary>Whether the node is exposed on its own by what it is, without modifiers: text, images with names, scroll containers, text fields.</summary>
    /// <remarks>Overridden by built-in node types (in their <c>*.Semantics.cs</c> files); the default is not.</remarks>
    protected internal virtual SemanticRole SemanticRoleHint => SemanticRole.None;

    /// <summary>Describes what the built-in node type exposes; the behaviour and the application's modifiers describe after it.</summary>
    protected internal virtual void DescribeSemantics(SemanticsBuilder semantics)
    {
    }

    /// <summary>Carries out an assistive technology's request that the built-in node type handles itself; whether it did.</summary>
    protected internal virtual bool PerformSemanticAction(in SemanticActionRequest request) => false;

    /// <summary>The text the node shows, for a node whose role hint is <see cref="SemanticRole.Label"/> (a text node's content).</summary>
    internal virtual string? SemanticLabelText => null;

    /// <summary>A node outside the node's children whose content is exposed as the node's (a popup's root, for its popup node).</summary>
    internal virtual Node? SemanticContentRoot => null;

    /// <summary>
    /// The text this node draws whose lines are exposed to assistive technologies (a text field's, a selectable text's,
    /// an editor's), or <see langword="null"/>: by default the one attached with <c>.SemanticText(...)</c>. A node type
    /// that draws text a user reads and moves through line by line overrides it; see <see cref="Accessibility.SemanticText"/>.
    /// </summary>
    protected internal virtual SemanticText? SemanticText => _extras?.Semantics?.Text;

    /// <summary>Whether the node is marked exiting or hidden, so that the semantic tree leaves it out.</summary>
    internal bool IsSemanticallyOut => (_flags & (NodeFlags.Hidden | NodeFlags.Exiting)) != 0 || _extras?.Semantics is { Hidden: true };
}
