using Fuju.Graphics;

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
        ItemOwner = record.ItemOwner;
        ItemKey = record.ItemKey;
        Parent = parent;
        Role = record.Kind == SemanticRecordKind.TextRun ? SemanticRole.TextRun : p.Role;
        Name = p.Name ?? SemanticTree.RelationText(p, SemanticRelation.LabelledBy);
        Description = p.Description ?? SemanticTree.RelationText(p, SemanticRelation.DescribedBy);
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
        IsBusy = (p.Flags & SemanticFlags.Busy) != 0;
        IsModal = (p.Flags & SemanticFlags.Modal) != 0;
        IsVisited = (p.Flags & SemanticFlags.Visited) != 0;
        IsLiveAtomic = (p.Flags & SemanticFlags.LiveAtomic) != 0;
        Number = p.Number;
        Minimum = p.Minimum;
        Maximum = p.Maximum;
        Step = p.Step;
        Jump = p.Jump;
        KeyboardShortcut = p.KeyboardShortcut;
        Url = p.Url;
        Language = p.Language;
        Orientation = p.Orientation == 0 ? null : (Orientation)(p.Orientation - 1);
        HasPopup = p.HasPopup == 0 ? null : (PopupKind)(p.HasPopup - 1);
        Current = p.Current == 0 ? null : (SemanticCurrent)(p.Current - 1);
        Sort = p.SortDirection == 0 ? null : (SortDirection)(p.SortDirection - 1);
        RowSpan = p.RowSpan;
        ColumnSpan = p.ColumnSpan;
        ScrollX = p.ScrollX;
        ScrollXMax = p.ScrollXMax;
        ScrollY = p.ScrollY;
        ScrollYMax = p.ScrollYMax;
        SelectionAnchor = p.SelectionAnchor;
        SelectionFocus = p.SelectionFocus;
        CustomActions = p.CustomActions.Count == 0 ? [] : p.CustomActions.ToArray();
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
        TextStart = record.Run?.Start ?? -1;
        if (record.Run is { Annotations.Length: > 0 } run)
            _annotations = run.Annotations;
        _relationTargets = p.Relations.Count == 0 ? null : p.Relations.ToArray();
    }

    private readonly SemanticRelationTarget[]? _relationTargets;
    private AccessibleElement[]?[]? _relations; // By relation.

    /// <summary>The element's identifier, as assistive technologies know it (AccessKit's node identifier).</summary>
    public ulong Id { get; }

    /// <summary>The node the element stands for; <see langword="null"/> for the window, for a node's items (see <see cref="ItemOwner"/>) and for elements the tree makes (text runs, announcements).</summary>
    public Node? Node { get; }

    /// <summary>For one of a node's <see cref="SemanticItems"/>: the node; otherwise <see langword="null"/>.</summary>
    public Node? ItemOwner { get; }

    /// <summary>For one of a node's <see cref="SemanticItems"/>: its key; otherwise 0.</summary>
    public ulong ItemKey { get; }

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

    /// <summary>The first element that names this one (<c>.LabelledBy</c>), or <see langword="null"/>; all of them are <see cref="Related"/>'s.</summary>
    public AccessibleElement? LabelledBy => First(SemanticRelation.LabelledBy);

    /// <summary>The first element that describes this one (<c>.DescribedBy</c>), or <see langword="null"/>.</summary>
    public AccessibleElement? DescribedBy => First(SemanticRelation.DescribedBy);

    /// <summary>
    /// The first element whose content or presence this one controls (<c>.Controls</c>): the open popup of a control that
    /// opens one, the scroll view a scroll bar scrolls, or <see langword="null"/>.
    /// </summary>
    public AccessibleElement? Controls => First(SemanticRelation.Controls);

    /// <summary>
    /// The elements this one relates to by a relation, in order: for a target node that is no element, the first element
    /// inside it; targets that are not in the tree are left out.
    /// </summary>
    public IReadOnlyList<AccessibleElement> Related(SemanticRelation relation) =>
        _relations is { } all && all[(int)relation] is { } targets ? targets : s_none;

    private AccessibleElement? First(SemanticRelation relation) => Related(relation) is { Count: > 0 } targets ? targets[0] : null;

    /// <summary>The actions offered under a name besides the standard ones (<see cref="SemanticActions.CustomAction"/>), in order.</summary>
    public IReadOnlyList<SemanticCustomAction> CustomActions { get; }

    /// <summary>The kind of current item it is among related ones, or <see langword="null"/>.</summary>
    public SemanticCurrent? Current { get; }

    /// <summary>How a column or row header's column or row is sorted, or <see langword="null"/>.</summary>
    public SortDirection? Sort { get; }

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

    /// <summary>Whether it is being updated (<see cref="SemanticsBuilder.Busy"/>).</summary>
    public bool IsBusy { get; }

    /// <summary>Whether nothing outside it can be used while it shows (a dialog).</summary>
    public bool IsModal { get; }

    /// <summary>Whether a link was visited.</summary>
    public bool IsVisited { get; }

    /// <summary>Whether a live region is read whole on a change, not only what changed.</summary>
    public bool IsLiveAtomic { get; }

    /// <summary>The keyboard shortcut that activates it, as text, or <see langword="null"/>.</summary>
    public string? KeyboardShortcut { get; }

    /// <summary>The address a link goes to, or <see langword="null"/>.</summary>
    public string? Url { get; }

    /// <summary>
    /// The language a screen reader speaks the element in, as a BCP 47 tag: the one its text is drawn in
    /// (<c>.Language(...)</c>, <see cref="Window.Language"/>), or <see langword="null"/> when none is stated and it is
    /// the user's own.
    /// </summary>
    public string? Language { get; }

    /// <summary>The axis of a slider, scroll bar, list, splitter or tool bar, or <see langword="null"/>.</summary>
    public Orientation? Orientation { get; }

    /// <summary>The kind of popup it opens, or <see langword="null"/>.</summary>
    public PopupKind? HasPopup { get; }

    /// <summary>A range's small step (an arrow key's), or <see cref="double.NaN"/>.</summary>
    public double Step { get; }

    /// <summary>A range's large step (a page key's), or <see cref="double.NaN"/>.</summary>
    public double Jump { get; }

    /// <summary>How many rows a cell spans, or 0.</summary>
    public int RowSpan { get; }

    /// <summary>How many columns a cell spans, or 0.</summary>
    public int ColumnSpan { get; }

    /// <summary>A scroll container's horizontal offset in logical pixels, or <see cref="double.NaN"/> where it does not scroll across.</summary>
    public double ScrollX { get; }

    /// <summary>The largest <see cref="ScrollX"/>, or <see cref="double.NaN"/>.</summary>
    public double ScrollXMax { get; }

    /// <summary>A scroll container's vertical offset in logical pixels, or <see cref="double.NaN"/> where it does not scroll down.</summary>
    public double ScrollY { get; }

    /// <summary>The largest <see cref="ScrollY"/>, or <see cref="double.NaN"/>.</summary>
    public double ScrollYMax { get; }

    /// <summary>Where the selection of its text starts (UTF-16 offset), or -1 without text.</summary>
    public int SelectionAnchor { get; }

    /// <summary>Where the selection of its text ends and the caret is (UTF-16 offset), or -1 without text.</summary>
    public int SelectionFocus { get; }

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

    /// <summary>
    /// The annotations on the element's text (<see cref="SemanticText.GetAnnotations"/>): of a text run, those over it;
    /// of an element with text runs, those of its exposed lines, each once, in the order of the lines.
    /// </summary>
    public IReadOnlyList<TextAnnotation> TextAnnotations => _annotations ??= CollectAnnotations();

    private IReadOnlyList<TextAnnotation>? _annotations;

    /// <summary>For a text run: the index in the whole text of its first character; otherwise -1.</summary>
    public int TextStart { get; }

    /// <summary>
    /// The text an annotation is on, as far as the element's exposed lines hold it: a text run's own part of it, or
    /// that of every text run of the element.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    public string AnnotatedText(TextAnnotation annotation)
    {
        if (Role == SemanticRole.TextRun)
        {
            string text = Value ?? "";
            int start = Math.Clamp(annotation.Start - TextStart, 0, text.Length);
            int end = Math.Clamp(annotation.End - TextStart, start, text.Length);
            return text.Substring(start, end - start);
        }

        string? all = null;
        foreach (AccessibleElement child in Children)
        {
            if (child.Role == SemanticRole.TextRun)
                all += child.AnnotatedText(annotation);
        }

        return all ?? "";
    }

    private IReadOnlyList<TextAnnotation> CollectAnnotations()
    {
        List<TextAnnotation>? all = null;
        HashSet<TextAnnotation>? seen = null;
        foreach (AccessibleElement child in Children)
        {
            if (child.Role != SemanticRole.TextRun)
                continue;
            foreach (TextAnnotation annotation in child.TextAnnotations)
            {
                if ((seen ??= []).Add(annotation))
                    (all ??= []).Add(annotation);
            }
        }

        return all is null ? [] : all;
    }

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

    /// <summary>Builds the snapshot of a tree, with its relations, and the names and descriptions they give, resolved.</summary>
    internal static AccessibleElement ReadTree(SemanticRecord root)
    {
        AccessibleElement tree = Read(root, null, AffineTransform.Identity);
        Dictionary<Node, AccessibleElement>? byNode = null;
        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            if (element._relationTargets is not { } targets)
                continue;
            byNode ??= IndexByNode(tree);
            var resolved = new AccessibleElement[]?[(int)SemanticRelation.ActiveDescendant + 1];
            foreach (SemanticRelationTarget target in targets)
            {
                if (Resolve(byNode, target.Target) is not { } related)
                    continue;
                int at = (int)target.Relation;
                resolved[at] = resolved[at] is { } known ? [.. known, related] : [related];
            }

            element._relations = resolved;
        }

        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            // As the accessible name computation does: the related elements' texts joined, each its name or its content's.
            if (JoinedText(element.Related(SemanticRelation.LabelledBy)) is { Length: > 0 } name)
                element.Name = name;
            if (JoinedText(element.Related(SemanticRelation.DescribedBy)) is { Length: > 0 } description)
                element.Description = description;
        }

        foreach (AccessibleElement element in tree.DescendantsAndSelf())
            element.Description = SemanticTree.ExposedDescription(element.Description, element.Name);
        return tree;
    }

    private static string? JoinedText(IReadOnlyList<AccessibleElement> elements)
    {
        string? joined = null;
        foreach (AccessibleElement element in elements)
        {
            if (TextOf(element) is { Length: > 0 } text)
                joined = joined is null ? text : joined + " " + text;
        }

        return joined;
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
    internal static AccessibleElement Read(SemanticRecord record, AccessibleElement? parent, in AffineTransform toParentWindow)
    {
        // The record's transform composed onto its parent's; the bounds hold the element as drawn, turned or not.
        AffineTransform map = record.Transform * toParentWindow;
        var element = new AccessibleElement(record, map.MapBounds(new Rect(0, 0, record.Width, record.Height)), parent);
        if (record.ChildCount > 0)
        {
            var children = new AccessibleElement[record.ChildCount];
            for (int i = 0; i < children.Length; i++)
                children[i] = Read(record.Children[i], element, map);
            element.SetChildren(children);
        }

        return element;
    }
}
