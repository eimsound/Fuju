namespace Fuju.Accessibility;

/// <summary>
/// One element of a window's semantic tree as assistive technologies see it, read at one moment: what
/// <see cref="WindowHost.ReadAccessibility"/> returns, for tests of an application's accessibility (Fuju.Testing's
/// <c>UITest.Accessibility</c>) and for adapters that do not use AccessKit. A snapshot: it does not change when the
/// tree does.
/// </summary>
public sealed class AccessibleElement
{
    private static readonly AccessibleElement[] s_none = [];

    internal AccessibleElement(SemanticRecord record, Rect bounds, AccessibleElement? parent)
    {
        SemanticProperties p = record.Properties;
        Id = record.Id;
        Node = record.Node;
        Parent = parent;
        Role = record.Kind == SemanticRecordKind.TextRun ? SemanticRole.TextRun : p.Role;
        Name = p.Name ?? SemanticTree.RelationText(p.LabelledBy);
        Description = p.Description ?? SemanticTree.RelationText(p.DescribedBy);
        Value = p.Value;
        Placeholder = p.Placeholder;
        RoleDescription = p.RoleDescription;
        StateDescription = p.StateDescription;
        Toggled = p.Toggled switch { SemanticProperties.True => true, SemanticProperties.False => false, _ => null };
        IsMixed = p.Toggled == SemanticProperties.Mixed;
        Selected = p.Selected == SemanticProperties.Unset ? null : p.Selected == SemanticProperties.True;
        Expanded = p.Expanded == SemanticProperties.Unset ? null : p.Expanded == SemanticProperties.True;
        IsDisabled = (p.Flags & SemanticFlags.Disabled) != 0;
        IsReadOnly = (p.Flags & SemanticFlags.ReadOnly) != 0;
        IsRequired = (p.Flags & SemanticFlags.Required) != 0;
        IsInvalid = (p.Flags & SemanticFlags.Invalid) != 0;
        IsHidden = (p.Flags & SemanticFlags.Hidden) != 0;
        Number = p.Number;
        Minimum = p.Minimum;
        Maximum = p.Maximum;
        Level = p.Level;
        PositionInSet = p.PositionInSet;
        SizeOfSet = p.SizeOfSet;
        IsMultiselectable = (p.Flags & SemanticFlags.Multiselectable) != 0;
        RowIndex = p.RowIndex;
        ColumnIndex = p.ColumnIndex;
        RowCount = p.RowCount;
        ColumnCount = p.ColumnCount;
        Live = p.Live;
        Actions = p.Actions;
        Bounds = bounds;
        TestId = p.AuthorId;
        Children = s_none;
        _labelledBy = p.LabelledBy;
        _describedBy = p.DescribedBy;
        _controls = p.Controls;
    }

    private readonly Node? _labelledBy;
    private readonly Node? _describedBy;
    private readonly Node? _controls;

    /// <summary>The element's identifier, as assistive technologies know it (AccessKit's node identifier).</summary>
    public ulong Id { get; }

    /// <summary>The node the element stands for; <see langword="null"/> for the window and for elements the tree makes (text runs, announcements).</summary>
    public Node? Node { get; }

    /// <summary>The element above, or <see langword="null"/> for the window.</summary>
    public AccessibleElement? Parent { get; }

    /// <summary>The role.</summary>
    public SemanticRole Role { get; }

    /// <summary>
    /// The name an assistive technology reads, as AccessKit computes it for the systems: the text of the element named by
    /// <c>.LabelledBy</c> (see <see cref="LabelledBy"/>) when there is one, else the element's own name (the text of a
    /// button, check box or other control that takes its name from its content, or <c>.AccessibleName</c>). A label's
    /// own text is its <see cref="Value"/>.
    /// </summary>
    public string? Name { get; private set; }

    /// <summary>
    /// The description: the text of the element named by <c>.DescribedBy</c> (see <see cref="DescribedBy"/>) when there is
    /// one, else the element's own (<c>.AccessibleDescription</c>).
    /// </summary>
    public string? Description { get; private set; }

    /// <summary>The element that names this one (<c>.LabelledBy</c>), or <see langword="null"/>.</summary>
    public AccessibleElement? LabelledBy { get; private set; }

    /// <summary>The element that describes this one (<c>.DescribedBy</c>), or <see langword="null"/>.</summary>
    public AccessibleElement? DescribedBy { get; private set; }

    /// <summary>
    /// The element whose content or presence this one controls (<c>.Controls</c>): the open popup of a control that
    /// opens one, the scroll view a scroll bar scrolls, or <see langword="null"/>.
    /// </summary>
    public AccessibleElement? Controls { get; private set; }

    /// <summary>The value as text (a label's text, a field's text).</summary>
    public string? Value { get; }

    /// <summary>A field's hint.</summary>
    public string? Placeholder { get; }

    /// <summary>The role's name in place of the platform's ("toggle switch").</summary>
    public string? RoleDescription { get; }

    /// <summary>The state's description ("Paused").</summary>
    public string? StateDescription { get; }

    /// <summary>Whether it is checked; <see langword="null"/> if it is not checkable, or mixed (see <see cref="IsMixed"/>).</summary>
    public bool? Toggled { get; }

    /// <summary>Whether it is checkable and mixed (indeterminate).</summary>
    public bool IsMixed { get; }

    /// <summary>Whether it is selected; <see langword="null"/> if it is not selectable.</summary>
    public bool? Selected { get; }

    /// <summary>Whether it is expanded; <see langword="null"/> if it does not expand.</summary>
    public bool? Expanded { get; }

    /// <summary>Whether it is disabled.</summary>
    public bool IsDisabled { get; }

    /// <summary>Whether its value is read-only.</summary>
    public bool IsReadOnly { get; }

    /// <summary>Whether it must be filled in.</summary>
    public bool IsRequired { get; }

    /// <summary>Whether its value is marked invalid (a text box with an error, <c>.Validation(Validation.Error(...))</c>).</summary>
    public bool IsInvalid { get; }

    /// <summary>Whether it is hidden from assistive technologies: an unnamed image or icon. (Nodes under <c>.AccessibilityHidden</c> are not in the tree at all.)</summary>
    public bool IsHidden { get; }

    /// <summary>The numeric value of a range, or <see cref="double.NaN"/>.</summary>
    public double Number { get; }

    /// <summary>The smallest value of a range, or <see cref="double.NaN"/>.</summary>
    public double Minimum { get; }

    /// <summary>The largest value of a range, or <see cref="double.NaN"/>.</summary>
    public double Maximum { get; }

    /// <summary>A heading's level or a tree item's depth (from 1), or 0.</summary>
    public int Level { get; }

    /// <summary>Its position in its set (from 1), or 0.</summary>
    public int PositionInSet { get; }

    /// <summary>The size of its set, or 0.</summary>
    public int SizeOfSet { get; }

    /// <summary>Whether a list box, grid or tree takes several selected items at once.</summary>
    public bool IsMultiselectable { get; }

    /// <summary>
    /// A row's or cell's row among all the rows of its table, grid or calendar (from 0, the header row's being 0 where
    /// there is one, whether or not the other rows are elements), or -1.
    /// </summary>
    public int RowIndex { get; }

    /// <summary>A cell's column (from 0), or -1.</summary>
    public int ColumnIndex { get; }

    /// <summary>A table's or grid's number of rows, the header row and the rows that are not elements included, or -1.</summary>
    public int RowCount { get; }

    /// <summary>A table's or grid's number of columns, or -1.</summary>
    public int ColumnCount { get; }

    /// <summary>Whether its changes are announced.</summary>
    public LiveRegion Live { get; }

    /// <summary>What assistive technologies can ask of it.</summary>
    public SemanticActions Actions { get; }

    /// <summary>Where it is, in logical pixels of the window's content, as painted.</summary>
    public Rect Bounds { get; }

    /// <summary>The node's test identifier (<c>.TestId</c>), which assistive technologies see as UI Automation's AutomationId and macOS's accessibility identifier.</summary>
    public string? TestId { get; }

    /// <summary>The elements below, in order.</summary>
    public IReadOnlyList<AccessibleElement> Children { get; private set; }

    internal void SetChildren(AccessibleElement[] children) => Children = children;

    /// <summary>Every element at or below this one, depth first.</summary>
    public IEnumerable<AccessibleElement> DescendantsAndSelf()
    {
        yield return this;
        foreach (AccessibleElement child in Children)
        {
            foreach (AccessibleElement element in child.DescendantsAndSelf())
                yield return element;
        }
    }

    /// <summary>Builds the snapshot of a tree, with the names and descriptions its relations give resolved.</summary>
    internal static AccessibleElement ReadTree(SemanticRecord root)
    {
        AccessibleElement tree = Read(root, null, 1, 0, 0);
        Dictionary<Node, AccessibleElement>? byNode = null;
        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            if (element._labelledBy is null && element._describedBy is null && element._controls is null)
                continue;
            byNode ??= IndexByNode(tree);
            if (element._labelledBy is { } label && Resolve(byNode, label) is { } labelElement)
            {
                element.LabelledBy = labelElement;
                if (TextOf(labelElement) is { Length: > 0 } text)
                    element.Name = text;
            }

            if (element._controls is { } controlled)
                element.Controls = Resolve(byNode, controlled);

            if (element._describedBy is { } description && Resolve(byNode, description) is { } descriptionElement)
            {
                element.DescribedBy = descriptionElement;
                if (TextOf(descriptionElement) is { Length: > 0 } text)
                    element.Description = text;
            }
        }

        foreach (AccessibleElement element in tree.DescendantsAndSelf())
            element.Description = SemanticTree.ExposedDescription(element.Description, element.Name);
        return tree;
    }

    private static Dictionary<Node, AccessibleElement> IndexByNode(AccessibleElement tree)
    {
        var byNode = new Dictionary<Node, AccessibleElement>(ReferenceEqualityComparer.Instance);
        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            if (element.Node is { } node)
                byNode.TryAdd(node, element);
        }

        return byNode;
    }

    /// <summary>The element of a node, or of the nearest node inside it that has one (a label's text inside a container).</summary>
    private static AccessibleElement? Resolve(Dictionary<Node, AccessibleElement> byNode, Node node)
    {
        if (byNode.TryGetValue(node, out AccessibleElement? element))
            return element;
        foreach (Node child in node.Children)
        {
            if (Resolve(byNode, child) is { } inner)
                return inner;
        }

        return null;
    }

    /// <summary>The text an element gives a relation: its name or value, else its descendants' joined by spaces.</summary>
    private static string? TextOf(AccessibleElement element)
    {
        string? own = element.Name ?? element.Value;
        if (!string.IsNullOrEmpty(own))
            return own;
        string? joined = null;
        foreach (AccessibleElement child in element.Children)
        {
            if (TextOf(child) is { Length: > 0 } text)
                joined = joined is null ? text : joined + " " + text;
        }

        return joined;
    }

    /// <summary>Builds the snapshot of a record and everything below it.</summary>
    internal static AccessibleElement Read(SemanticRecord record, AccessibleElement? parent, float scale, float x, float y)
    {
        // The record's transform composed onto its parent's.
        float s = scale * record.Scale;
        float ox = x + scale * record.X, oy = y + scale * record.Y;
        var element = new AccessibleElement(record, new Rect(ox, oy, record.Width * s, record.Height * s), parent);
        if (record.ChildCount > 0)
        {
            var children = new AccessibleElement[record.ChildCount];
            for (int i = 0; i < children.Length; i++)
                children[i] = Read(record.Children[i], element, s, ox, oy);
            element.SetChildren(children);
        }

        return element;
    }
}
