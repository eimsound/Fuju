namespace Fuju.Accessibility;

/// <summary>
/// What one element of the semantic tree exposes, apart from its children and geometry: the values a
/// <see cref="SemanticsBuilder"/> writes. Two instances per element are kept and swapped, so that recomputing an
/// element compares the new values with the old without allocating.
/// </summary>
/// <remarks>
/// Optional values are encoded so that the zero value means "not set": tri-states as bytes (0 not set, 1 false,
/// 2 true, 3 mixed), numbers as <see cref="double.NaN"/>, counts and indices as -1 or 0 as stated. No arrays of enum
/// types (they keep the base library's enum formatting).
/// </remarks>
internal sealed class SemanticProperties
{
    public const byte Unset = 0, False = 1, True = 2, Mixed = 3;

    public SemanticRole Role;
    public string? Name;
    public string? Description;
    public string? Value;
    public string? Placeholder;
    public string? RoleDescription;
    public string? StateDescription;
    public string? KeyboardShortcut;
    public string? Url;

    /// <summary>The language of the element's text, a BCP 47 tag in canonical case; null when none is stated.</summary>
    public string? Language;

    /// <summary>The node's test identifier: AccessKit's author identifier (UI Automation's AutomationId, macOS's accessibility identifier).</summary>
    public string? AuthorId;

    public double Number = double.NaN;
    public double Minimum = double.NaN;
    public double Maximum = double.NaN;
    public double Step = double.NaN;
    public double Jump = double.NaN;

    public byte Toggled;
    public byte Selected;
    public byte Expanded;
    public SemanticFlags Flags;

    /// <summary>0 not set; otherwise 1 + <see cref="Orientation"/>.</summary>
    public byte Orientation;

    /// <summary>0 not set; 1 left to right; 2 right to left.</summary>
    public byte TextDirection;

    /// <summary>0 none; otherwise 1 + <see cref="PopupKind"/>.</summary>
    public byte HasPopup;

    public LiveRegion Live;
    public SemanticActions Actions;

    public int Level;
    public int PositionInSet;
    public int SizeOfSet;
    public int RowIndex = -1;
    public int ColumnIndex = -1;
    public int RowCount = -1;
    public int ColumnCount = -1;
    public int RowSpan;
    public int ColumnSpan;

    public double ScrollX = double.NaN;
    public double ScrollXMax = double.NaN;
    public double ScrollY = double.NaN;
    public double ScrollYMax = double.NaN;

    /// <summary>A text selection in UTF-16 offsets of the element's text, or -1.</summary>
    public int SelectionAnchor = -1;
    public int SelectionFocus = -1;

    /// <summary>0 not set; otherwise 1 + <see cref="SemanticCurrent"/>.</summary>
    public byte Current;

    /// <summary>0 not set; otherwise 1 + <see cref="Accessibility.SortDirection"/>.</summary>
    public byte SortDirection;

    // The labels an adapter supplies for states without their own accessible text.
    public ControlStrings? Strings;

    /// <summary>The element's relations to other elements, in the order they were set; kept and cleared, never reallocated once grown.</summary>
    public readonly List<SemanticRelationTarget> Relations = [];

    /// <summary>The element's custom actions, in order; kept and cleared like <see cref="Relations"/>.</summary>
    public readonly List<SemanticCustomAction> CustomActions = [];

    /// <summary>Clears every value, for a recomputation.</summary>
    public void Reset()
    {
        Role = SemanticRole.None;
        Name = Description = Value = Placeholder = RoleDescription = StateDescription = KeyboardShortcut = Url = Language = AuthorId = null;
        Number = Minimum = Maximum = Step = Jump = double.NaN;
        Toggled = Selected = Expanded = Orientation = TextDirection = HasPopup = 0;
        Flags = SemanticFlags.None;
        Live = LiveRegion.Off;
        Actions = SemanticActions.None;
        Level = PositionInSet = SizeOfSet = RowSpan = ColumnSpan = 0;
        RowIndex = ColumnIndex = RowCount = ColumnCount = -1;
        ScrollX = ScrollXMax = ScrollY = ScrollYMax = double.NaN;
        SelectionAnchor = SelectionFocus = -1;
        Current = SortDirection = 0;
        Strings = null;
        Relations.Clear();
        CustomActions.Clear();
    }

    /// <summary>The first target of a relation, or <see langword="null"/>.</summary>
    public Node? First(SemanticRelation relation)
    {
        foreach (SemanticRelationTarget entry in Relations)
        {
            if (entry.Relation == relation)
                return entry.Target;
        }

        return null;
    }

    /// <summary>Whether a relation has a target.</summary>
    public bool Relates(SemanticRelation relation, Node target)
    {
        foreach (SemanticRelationTarget entry in Relations)
        {
            if (entry.Relation == relation && entry.Target == target)
                return true;
        }

        return false;
    }

    /// <summary>Replaces the targets of a relation (none to remove it).</summary>
    public void SetRelation(SemanticRelation relation, ReadOnlySpan<Node> targets)
    {
        for (int i = Relations.Count - 1; i >= 0; i--)
        {
            if (Relations[i].Relation == relation)
                Relations.RemoveAt(i);
        }

        foreach (Node target in targets)
        {
            if (target is not null)
                Relations.Add(new SemanticRelationTarget(relation, target));
        }
    }

    /// <summary>Whether every value equals <paramref name="other"/>'s.</summary>
    public bool SameAs(SemanticProperties other) =>
        Role == other.Role && Toggled == other.Toggled && Selected == other.Selected && Expanded == other.Expanded && Flags == other.Flags &&
        Orientation == other.Orientation && TextDirection == other.TextDirection && HasPopup == other.HasPopup && Live == other.Live &&
        Actions == other.Actions && Level == other.Level && PositionInSet == other.PositionInSet && SizeOfSet == other.SizeOfSet &&
        RowIndex == other.RowIndex && ColumnIndex == other.ColumnIndex && RowCount == other.RowCount && ColumnCount == other.ColumnCount &&
        RowSpan == other.RowSpan && ColumnSpan == other.ColumnSpan && SelectionAnchor == other.SelectionAnchor && SelectionFocus == other.SelectionFocus &&
        Number.Equals(other.Number) && Minimum.Equals(other.Minimum) && Maximum.Equals(other.Maximum) && Step.Equals(other.Step) && Jump.Equals(other.Jump) &&
        ScrollX.Equals(other.ScrollX) && ScrollXMax.Equals(other.ScrollXMax) && ScrollY.Equals(other.ScrollY) && ScrollYMax.Equals(other.ScrollYMax) &&
        ReferenceEquals(Strings, other.Strings) && Current == other.Current && SortDirection == other.SortDirection && SameList(Relations, other.Relations) && SameList(CustomActions, other.CustomActions) &&
        Same(Name, other.Name) && Same(Description, other.Description) && Same(Value, other.Value) && Same(Placeholder, other.Placeholder) &&
        Same(RoleDescription, other.RoleDescription) && Same(StateDescription, other.StateDescription) &&
        Same(KeyboardShortcut, other.KeyboardShortcut) && Same(Url, other.Url) && Same(Language, other.Language) && Same(AuthorId, other.AuthorId);

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.Ordinal);

    private static bool SameList<T>(List<T> a, List<T> b)
        where T : IEquatable<T>
    {
        if (a.Count != b.Count)
            return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (!a[i].Equals(b[i]))
                return false;
        }

        return true;
    }
}

/// <summary>Boolean states of an element.</summary>
[Flags]
internal enum SemanticFlags : ushort
{
    None = 0,
    Disabled = 1 << 0,
    ReadOnly = 1 << 1,
    Required = 1 << 2,
    Modal = 1 << 3,
    Busy = 1 << 4,
    Hidden = 1 << 5,
    Multiselectable = 1 << 6,
    Invalid = 1 << 7,
    Visited = 1 << 8,
    ClipsChildren = 1 << 9,
    LiveAtomic = 1 << 10,
    Multiline = 1 << 11,
}

/// <summary>What kind of popup an element opens (ARIA's <c>aria-haspopup</c>).</summary>
public enum PopupKind : byte
{
    /// <summary>A menu.</summary>
    Menu,

    /// <summary>A list box.</summary>
    ListBox,

    /// <summary>A tree.</summary>
    Tree,

    /// <summary>A grid.</summary>
    Grid,

    /// <summary>A dialog.</summary>
    Dialog,
}

/// <summary>How one element relates to others (ARIA's relationship attributes); see <see cref="SemanticsBuilder.Relation"/>.</summary>
/// <remarks>
/// What an element contains, and the popup it opened, are said by the tree's structure, not by a relation: an element is
/// inside the element of the node it is built in, and a popup's content is inside the element that opened it. ARIA's
/// <c>aria-owns</c> exists to move an element in a tree an author cannot shape, which a Fuju tree never needs.
/// Where each relation reaches: <c>docs/architecture/accessibility.md</c>, "What reaches each system".
/// </remarks>
public enum SemanticRelation : byte
{
    /// <summary>The elements whose text names this one, joined in order (<c>aria-labelledby</c>).</summary>
    LabelledBy,

    /// <summary>The elements whose text describes this one, joined in order (<c>aria-describedby</c>).</summary>
    DescribedBy,

    /// <summary>The elements whose content or presence this one controls: a tab its panel, a combo box its list (<c>aria-controls</c>).</summary>
    Controls,

    /// <summary>Elements that give more about this one: a footnote, a longer explanation (<c>aria-details</c>).</summary>
    Details,

    /// <summary>The element that says what is wrong with this one's value; one target (<c>aria-errormessage</c>).</summary>
    ErrorMessage,

    /// <summary>The elements to read after this one, where reading order is not the tree's (<c>aria-flowto</c>).</summary>
    FlowsTo,

    /// <summary>The descendant that is active while this element keeps focus; one target (<c>aria-activedescendant</c>).</summary>
    ActiveDescendant,
}

/// <summary>One target of a relation.</summary>
internal readonly struct SemanticRelationTarget(SemanticRelation relation, Node target) : IEquatable<SemanticRelationTarget>
{
    public SemanticRelation Relation { get; } = relation;

    public Node Target { get; } = target;

    public bool Equals(SemanticRelationTarget other) => Relation == other.Relation && ReferenceEquals(Target, other.Target);

    public override bool Equals(object? obj) => obj is SemanticRelationTarget other && Equals(other);

    public override int GetHashCode() => ((int)Relation * 397) ^ System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Target);
}

/// <summary>A custom action of an element: its identifier, which the request carries back, and the name an assistive technology offers.</summary>
public readonly struct SemanticCustomAction : IEquatable<SemanticCustomAction>
{
    /// <summary>Creates a custom action.</summary>
    public SemanticCustomAction(int id, string name)
    {
        Id = id;
        Name = name;
    }

    /// <summary>The identifier: from 0 for the actions a control offers (<see cref="SemanticsBuilder.CustomAction"/>), below 0 for the application's own (<c>.AccessibleAction</c>).</summary>
    public int Id { get; }

    /// <summary>What an assistive technology calls the action ("Delete").</summary>
    public string Name { get; }

    /// <inheritdoc/>
    public bool Equals(SemanticCustomAction other) => Id == other.Id && string.Equals(Name, other.Name, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SemanticCustomAction other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Id, Name);

    /// <summary>Whether two actions are equal.</summary>
    public static bool operator ==(SemanticCustomAction left, SemanticCustomAction right) => left.Equals(right);

    /// <summary>Whether two actions differ.</summary>
    public static bool operator !=(SemanticCustomAction left, SemanticCustomAction right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>What kind of current item an element is among related ones (ARIA's <c>aria-current</c>).</summary>
public enum SemanticCurrent : byte
{
    /// <summary>The current item of a set, without a more precise kind.</summary>
    Item,

    /// <summary>The page shown: a navigation view's selected page, a breadcrumb's last link.</summary>
    Page,

    /// <summary>The step a process is at, as a wizard's.</summary>
    Step,

    /// <summary>The place in a structure, as a flow chart's current node.</summary>
    Location,

    /// <summary>Today, in a calendar.</summary>
    Date,

    /// <summary>The current time, in a schedule.</summary>
    Time,
}

/// <summary>How a column or row is sorted (ARIA's <c>aria-sort</c>).</summary>
public enum SortDirection : byte
{
    /// <summary>From the smallest to the largest.</summary>
    Ascending,

    /// <summary>From the largest to the smallest.</summary>
    Descending,

    /// <summary>In an order that is neither.</summary>
    Other,
}
