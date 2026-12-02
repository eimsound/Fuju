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

    public Node? LabelledBy;
    public Node? DescribedBy;
    public Node? Controls;
    public Node? Owns;
    public Node? Details;
    public Node? ErrorMessage;
    public Node? ActiveDescendant;
    public Node? PopupFor;

    /// <summary>The names of the element's custom actions, in order, or <see langword="null"/>.</summary>
    public string[]? CustomActions;

    /// <summary>Clears every value, for a recomputation.</summary>
    public void Reset()
    {
        Role = SemanticRole.None;
        Name = Description = Value = Placeholder = RoleDescription = StateDescription = KeyboardShortcut = Url = AuthorId = null;
        Number = Minimum = Maximum = Step = Jump = double.NaN;
        Toggled = Selected = Expanded = Orientation = TextDirection = HasPopup = 0;
        Flags = SemanticFlags.None;
        Live = LiveRegion.Off;
        Actions = SemanticActions.None;
        Level = PositionInSet = SizeOfSet = RowSpan = ColumnSpan = 0;
        RowIndex = ColumnIndex = RowCount = ColumnCount = -1;
        ScrollX = ScrollXMax = ScrollY = ScrollYMax = double.NaN;
        SelectionAnchor = SelectionFocus = -1;
        LabelledBy = DescribedBy = Controls = Owns = Details = ErrorMessage = ActiveDescendant = PopupFor = null;
        CustomActions = null;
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
        LabelledBy == other.LabelledBy && DescribedBy == other.DescribedBy && Controls == other.Controls && Owns == other.Owns &&
        Details == other.Details && ErrorMessage == other.ErrorMessage && ActiveDescendant == other.ActiveDescendant && PopupFor == other.PopupFor &&
        Same(Name, other.Name) && Same(Description, other.Description) && Same(Value, other.Value) && Same(Placeholder, other.Placeholder) &&
        Same(RoleDescription, other.RoleDescription) && Same(StateDescription, other.StateDescription) &&
        Same(KeyboardShortcut, other.KeyboardShortcut) && Same(Url, other.Url) && Same(AuthorId, other.AuthorId) && SameActions(CustomActions, other.CustomActions);

    private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.Ordinal);

    private static bool SameActions(string[]? a, string[]? b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (!Same(a[i], b[i]))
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
