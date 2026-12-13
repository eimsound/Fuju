namespace Fuju.Accessibility;

/// <summary>
/// An operation an assistive technology can ask an element to perform (AccessKit's actions). The framework routes
/// each to the code path the pointer and the keyboard use: <see cref="Click"/> is a click, <see cref="Focus"/> is
/// <see cref="Node.Focus()"/>, <see cref="Increment"/> is the arrow key a slider takes.
/// </summary>
/// <remarks>The values are bit positions in <see cref="SemanticActions"/>.</remarks>
public enum SemanticAction : byte
{
    /// <summary>Activate the element, as a click does (UI Automation's Invoke and Toggle, macOS's press).</summary>
    Click,

    /// <summary>Give the element keyboard focus.</summary>
    Focus,

    /// <summary>Take keyboard focus away from the element.</summary>
    Blur,

    /// <summary>Collapse an expanded element.</summary>
    Collapse,

    /// <summary>Expand a collapsed element.</summary>
    Expand,

    /// <summary>Run one of the element's custom actions (<see cref="SemanticActionRequest.CustomAction"/>).</summary>
    CustomAction,

    /// <summary>Decrease the value by one step.</summary>
    Decrement,

    /// <summary>Increase the value by one step.</summary>
    Increment,

    /// <summary>Hide the element's tooltip.</summary>
    HideTooltip,

    /// <summary>Show the element's tooltip.</summary>
    ShowTooltip,

    /// <summary>Replace the selected text with <see cref="SemanticActionRequest.Text"/>, as typing does.</summary>
    ReplaceSelectedText,

    /// <summary>Scroll the content down (towards the end) by a page.</summary>
    ScrollDown,

    /// <summary>Scroll the content left by a page.</summary>
    ScrollLeft,

    /// <summary>Scroll the content right by a page.</summary>
    ScrollRight,

    /// <summary>Scroll the content up (towards the start) by a page.</summary>
    ScrollUp,

    /// <summary>Scroll every scrolling ancestor so that the element is visible.</summary>
    ScrollIntoView,

    /// <summary>Scroll to put the element at <see cref="SemanticActionRequest.Point"/>, in window coordinates.</summary>
    ScrollToPoint,

    /// <summary>Set a scroll container's offset to <see cref="SemanticActionRequest.Point"/>.</summary>
    SetScrollOffset,

    /// <summary>Select a range of text: <see cref="SemanticActionRequest.SelectionAnchor"/> to <see cref="SemanticActionRequest.SelectionFocus"/>.</summary>
    SetTextSelection,

    /// <summary>Set the value: <see cref="SemanticActionRequest.Text"/> for a text field, <see cref="SemanticActionRequest.Number"/> for a range.</summary>
    SetValue,

    /// <summary>Open the element's context menu.</summary>
    ShowContextMenu,
}

/// <summary>A set of <see cref="SemanticAction"/>s, one bit per action.</summary>
[Flags]
public enum SemanticActions : uint
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary><see cref="SemanticAction.Click"/>.</summary>
    Click = 1u << 0,

    /// <summary><see cref="SemanticAction.Focus"/>.</summary>
    Focus = 1u << 1,

    /// <summary><see cref="SemanticAction.Blur"/>.</summary>
    Blur = 1u << 2,

    /// <summary><see cref="SemanticAction.Collapse"/>.</summary>
    Collapse = 1u << 3,

    /// <summary><see cref="SemanticAction.Expand"/>.</summary>
    Expand = 1u << 4,

    /// <summary><see cref="SemanticAction.CustomAction"/>.</summary>
    CustomAction = 1u << 5,

    /// <summary><see cref="SemanticAction.Decrement"/>.</summary>
    Decrement = 1u << 6,

    /// <summary><see cref="SemanticAction.Increment"/>.</summary>
    Increment = 1u << 7,

    /// <summary><see cref="SemanticAction.HideTooltip"/>.</summary>
    HideTooltip = 1u << 8,

    /// <summary><see cref="SemanticAction.ShowTooltip"/>.</summary>
    ShowTooltip = 1u << 9,

    /// <summary><see cref="SemanticAction.ReplaceSelectedText"/>.</summary>
    ReplaceSelectedText = 1u << 10,

    /// <summary><see cref="SemanticAction.ScrollDown"/>.</summary>
    ScrollDown = 1u << 11,

    /// <summary><see cref="SemanticAction.ScrollLeft"/>.</summary>
    ScrollLeft = 1u << 12,

    /// <summary><see cref="SemanticAction.ScrollRight"/>.</summary>
    ScrollRight = 1u << 13,

    /// <summary><see cref="SemanticAction.ScrollUp"/>.</summary>
    ScrollUp = 1u << 14,

    /// <summary><see cref="SemanticAction.ScrollIntoView"/>.</summary>
    ScrollIntoView = 1u << 15,

    /// <summary><see cref="SemanticAction.ScrollToPoint"/>.</summary>
    ScrollToPoint = 1u << 16,

    /// <summary><see cref="SemanticAction.SetScrollOffset"/>.</summary>
    SetScrollOffset = 1u << 17,

    /// <summary><see cref="SemanticAction.SetTextSelection"/>.</summary>
    SetTextSelection = 1u << 18,

    /// <summary><see cref="SemanticAction.SetValue"/>.</summary>
    SetValue = 1u << 19,

    /// <summary><see cref="SemanticAction.ShowContextMenu"/>.</summary>
    ShowContextMenu = 1u << 20,
}

/// <summary>An assistive technology's request: an action, the element it is for, and the action's data.</summary>
/// <remarks>
/// Text positions are UTF-16 offsets into the element's text (a text field's, or a selectable text's), whatever the
/// platform counts in; the adapters convert.
/// </remarks>
public readonly struct SemanticActionRequest : IEquatable<SemanticActionRequest>
{
    /// <summary>Creates a request without data.</summary>
    public SemanticActionRequest(SemanticAction action) => Action = action;

    /// <summary>What to do.</summary>
    public SemanticAction Action { get; init; }

    /// <summary>The text of <see cref="SemanticAction.SetValue"/> or <see cref="SemanticAction.ReplaceSelectedText"/>; otherwise <see langword="null"/>.</summary>
    public string? Text { get; init; }

    /// <summary>
    /// The value of <see cref="SemanticAction.SetValue"/> for a range; <see cref="double.NaN"/> in the requests the
    /// adapters make for other actions. A request made with the constructor alone has 0 here, so a request without a
    /// number sets it to <see cref="double.NaN"/> (as Fuju.Testing's <c>PerformAccessibilityAction</c> does).
    /// </summary>
    public double Number { get; init; }

    /// <summary>The point of <see cref="SemanticAction.ScrollToPoint"/> and <see cref="SemanticAction.SetScrollOffset"/>, in logical pixels.</summary>
    public Point Point { get; init; }

    /// <summary>Where <see cref="SemanticAction.SetTextSelection"/>'s selection starts (stays put when extended).</summary>
    public int SelectionAnchor { get; init; }

    /// <summary>Where <see cref="SemanticAction.SetTextSelection"/>'s selection ends (where the caret goes).</summary>
    public int SelectionFocus { get; init; }

    /// <summary>
    /// For <see cref="SemanticAction.CustomAction"/>: the identifier of the action, as the element offered it
    /// (<see cref="SemanticsBuilder.CustomAction"/>); those added with <c>.AccessibleAction(...)</c> have negative ones.
    /// </summary>
    public int CustomAction { get; init; }

    /// <summary>For a selection an adapter gives as positions in text runs: the run of the anchor, whose character index is in <see cref="SelectionAnchor"/>; zero once resolved to an offset.</summary>
    internal ulong AnchorRun { get; init; }

    /// <summary>The run of the focus, as <see cref="AnchorRun"/>.</summary>
    internal ulong FocusRun { get; init; }

    /// <inheritdoc/>
    public bool Equals(SemanticActionRequest other) =>
        Action == other.Action && string.Equals(Text, other.Text, StringComparison.Ordinal) && Number.Equals(other.Number) && Point == other.Point &&
        SelectionAnchor == other.SelectionAnchor && SelectionFocus == other.SelectionFocus && CustomAction == other.CustomAction;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SemanticActionRequest other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Action, Text, Number, Point, SelectionAnchor, SelectionFocus, CustomAction);

    /// <summary>Whether two requests are equal.</summary>
    public static bool operator ==(SemanticActionRequest left, SemanticActionRequest right) => left.Equals(right);

    /// <summary>Whether two requests differ.</summary>
    public static bool operator !=(SemanticActionRequest left, SemanticActionRequest right) => !left.Equals(right);
}

/// <summary>How changes of an element are announced while focus is elsewhere (ARIA's live regions).</summary>
public enum LiveRegion : byte
{
    /// <summary>Changes are not announced.</summary>
    Off,

    /// <summary>Changes are announced when the user is idle.</summary>
    Polite,

    /// <summary>Changes are announced at once, interrupting.</summary>
    Assertive,
}
