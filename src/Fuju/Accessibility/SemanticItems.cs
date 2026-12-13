namespace Fuju.Accessibility;

/// <summary>
/// Elements of the semantic tree that are not nodes: the parts a node draws itself and that a user explores one by one,
/// such as a chart's data points and series, a map's markers, a diagram's shapes. The node lists them by key, describes
/// each as a node is described, says where each is, and carries out what assistive technologies ask of them; the
/// semantic tree makes an element for each, below the node's element and after its nodes' elements.
/// </summary>
/// <remarks>
/// <para>
/// <b>Attaching.</b> A node type returns its items from <see cref="Node.SemanticItems"/>; an application attaches them to
/// any node with <c>.SemanticItems(items)</c>. The node becomes an element of its own.
/// </para>
/// <para>
/// <b>Keys.</b> An item is known by a key the node chooses: not 0, the same for the same item from one description to the
/// next (a data point's index in its series, combined with the series), so that assistive technologies keep their place
/// on it when the items change around it. An item that comes back after it was gone is a new element.
/// </para>
/// <para>
/// <b>Kept current.</b> <see cref="Describe"/> and <see cref="GetBounds"/> are tracked as a node's describers are: state
/// they read describes the item again when it changes. <see cref="GetChildren"/> runs when the node's element is looked
/// at again: after <see cref="Invalidate"/>, <see cref="Node.InvalidateSemantics"/>, or a change of the node's own
/// accessibility data. The node's layout describes every item again, since their bounds follow it. Nothing runs while no
/// assistive technology is attached.
/// </para>
/// <para>
/// <b>Many items.</b> Items are elements like any other, each sent to the system. A node with very many (the points of a
/// long series) lists those near the view, or groups the rest (a series of a thousand points as ten ranges), and gives
/// each listed item its place in the whole (<see cref="SemanticsBuilder.PositionInSet"/>,
/// <see cref="SemanticsBuilder.Cell"/>), as a virtualised list does.
/// </para>
/// <para>
/// <b>Focus.</b> While the node has the keyboard focus, the item <see cref="FocusedItem"/> names has it for assistive
/// technologies, so that moving through a chart's points with the arrow keys reads each point. The node calls
/// <see cref="Invalidate"/> (or <see cref="Node.InvalidateSemantics"/>) when it changes. An item that can be given focus
/// offers <see cref="SemanticActions.Focus"/>, and its <see cref="Perform"/> makes it the focused item and focuses the node.
/// </para>
/// </remarks>
public abstract class SemanticItems
{
    private Node? _owner;

    /// <summary>The node the items belong to, once the semantic tree asked for them.</summary>
    protected Node? Owner => _owner;

    /// <summary>
    /// Lists the keys of the items directly under <paramref name="parent"/>, in reading order: under the node itself for
    /// 0, under an item for its key (a series' points under the series).
    /// </summary>
    /// <param name="parent">0 for the node, or the key of an item.</param>
    /// <param name="keys">The list to add the keys to; it is empty when called.</param>
    protected internal abstract void GetChildren(ulong parent, List<ulong> keys);

    /// <summary>Describes one item: its role, name, value and the rest, as a node is described.</summary>
    /// <param name="key">The item.</param>
    /// <param name="semantics">The builder; its <see cref="SemanticsBuilder.Node"/> is the node the items belong to.</param>
    protected internal abstract void Describe(ulong key, SemanticsBuilder semantics);

    /// <summary>Where one item is, in the node's own coordinates (its top-left corner at 0, 0), as last laid out and drawn.</summary>
    protected internal abstract Rect GetBounds(ulong key);

    /// <summary>
    /// Carries out an assistive technology's request for an item, as the pointer and the keyboard do; whether it was
    /// handled. The default handles nothing; an unhandled <see cref="SemanticAction.Focus"/> focuses the node and an
    /// unhandled <see cref="SemanticAction.ScrollIntoView"/> brings the node into view.
    /// </summary>
    protected internal virtual bool Perform(ulong key, in SemanticActionRequest request) => false;

    /// <summary>The item that has the focus for assistive technologies while the node has the keyboard focus, or 0 for the node itself.</summary>
    public virtual ulong FocusedItem => 0;

    /// <summary>
    /// Tells the semantic tree that the items changed in a way it cannot see: items added, removed or moved, a value they
    /// read that is not tracked state, or <see cref="FocusedItem"/>. Does nothing while no assistive technology is attached.
    /// </summary>
    public void Invalidate()
    {
        if (_owner is { } owner)
            owner.Host?.ActiveSemantics?.OnItemsChanged(owner);
    }

    /// <summary>Binds the items to the node they belong to.</summary>
    internal void Attach(Node owner) => _owner = owner;
}
