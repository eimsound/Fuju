namespace Fuju.Accessibility;

/// <summary>
/// Describes one element of the semantic tree: what a behaviour (<see cref="ISemanticBehaviour.Describe"/>), a
/// built-in node, or an application's <c>.Semantics(...)</c> callback says the element is. Each call sets one value
/// and returns the builder.
/// </summary>
/// <remarks>
/// <para>
/// The framework calls the describers of an element in a fixed order, later ones overriding earlier ones value by
/// value: the built-in node (text, image, scroll container, text field), then the behaviour that makes it a control
/// (<c>.Clickable</c>, <c>.Checkable</c>, <c>.Selectable</c>, <c>.Adjustable</c>, or a control author's own), then
/// the application's modifiers (<c>.Role</c>, <c>.AccessibleName</c>, <c>.Semantics</c>).
/// </para>
/// <para>
/// Describing is <i>tracked</i>: state a describer reads (a checkbox's value, a slider's position) is recorded, and
/// a change of it describes the element again and sends the difference to assistive technologies, in the frame the
/// change is painted. A describer must not write state. It runs only while an assistive technology is attached.
/// </para>
/// </remarks>
public sealed class SemanticsBuilder
{
    private SemanticProperties _properties = new();

    internal SemanticsBuilder()
    {
    }

    /// <summary>The node being described.</summary>
    public Node Node { get; private set; } = null!;

    /// <summary>The role set so far.</summary>
    public SemanticRole CurrentRole => _properties.Role;

    /// <summary>The name set so far, if any.</summary>
    public string? CurrentName => _properties.Name;

    /// <summary>The text value set so far, if any. A field decorator can add units to the value the editor exposes.</summary>
    public string? CurrentValue => _properties.Value;

    internal void Begin(Node node, SemanticProperties properties)
    {
        Node = node;
        _properties = properties;
        FallbackName = null;
    }

    /// <summary>The name of <see cref="DefaultName"/>, for the tree to give an element nothing else names.</summary>
    internal string? FallbackName { get; private set; }

    internal SemanticProperties Properties => _properties;

    /// <summary>Sets the role.</summary>
    public SemanticsBuilder Role(SemanticRole role)
    {
        _properties.Role = role;
        return this;
    }

    /// <summary>
    /// Sets the name: what a screen reader says the element is ("Save", "Volume"). Without one, buttons, check boxes,
    /// links, tabs and menu items take their text content.
    /// </summary>
    public SemanticsBuilder Name(string? name)
    {
        _properties.Name = name;
        return this;
    }

    /// <summary>
    /// Sets the name the element has when nothing else names it: a control's own name for itself, which gives way to a name
    /// and to a label (<see cref="LabelledBy"/>) alike, the application's included, whichever is set first.
    /// </summary>
    public SemanticsBuilder DefaultName(string? name)
    {
        FallbackName = name;
        return this;
    }

    /// <summary>Sets the description: more about the element, read after its name and role.</summary>
    /// <remarks>Every system but Android receives it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Description(string? description)
    {
        _properties.Description = description;
        return this;
    }

    /// <summary>Sets the value as text: a text field's text, a label's text, or the text of a range's value ("50 %").</summary>
    public SemanticsBuilder Value(string? value)
    {
        _properties.Value = value;
        return this;
    }

    /// <summary>Sets the hint a text field shows while it is empty.</summary>
    public SemanticsBuilder Placeholder(string? placeholder)
    {
        _properties.Placeholder = placeholder;
        return this;
    }

    /// <summary>Sets what a screen reader calls the role instead of its usual name ("toggle switch" for a button that toggles).</summary>
    /// <remarks>The web, Windows, macOS and Linux receive it; Android and iOS do not (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder RoleDescription(string? description)
    {
        _properties.RoleDescription = description;
        return this;
    }

    /// <summary>Sets text that describes the element's state, read instead of the platform's wording for it.</summary>
    /// <remarks>Every system but Android reads it in the description, except beside a toggled state, which says itself: set it beside a state the systems know, never instead of one (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder StateDescription(string? description)
    {
        _properties.StateDescription = description;
        return this;
    }

    /// <summary>Sets the keyboard shortcut that activates the element, as text ("Ctrl+S").</summary>
    /// <remarks>
    /// The web page's mirror says it (<c>aria-keyshortcuts</c>) when it is written as modifiers and one key joined by
    /// <c>+</c>, as a menu's accelerator is; no other system receives it yet, and tests read it
    /// (<c>docs/architecture/accessibility.md</c>, "What a control can count on"). Saying it registers no shortcut.
    /// </remarks>
    public SemanticsBuilder KeyboardShortcut(string? shortcut)
    {
        _properties.KeyboardShortcut = shortcut;
        return this;
    }

    /// <summary>
    /// Sets the language of the element's name, value and description, as a BCP 47 tag: for an item (<see cref="SemanticItems"/>) or a
    /// control whose text is in another language than <c>.Language(...)</c> states for its node, which is the default.
    /// </summary>
    /// <remarks>Android does not receive it, and macOS and Linux only for text read line by line (<c>docs/architecture/accessibility.md</c>, "What reaches each system").</remarks>
    /// <exception cref="ArgumentException">The tag has characters other than ASCII letters, digits, hyphens and underscores.</exception>
    public SemanticsBuilder Language(string? language)
    {
        _properties.Language = Typography.TextLanguage.Normalize(language);
        return this;
    }

    /// <summary>Sets the address a link goes to.</summary>
    public SemanticsBuilder Url(string? url)
    {
        _properties.Url = url;
        return this;
    }

    /// <summary>
    /// Sets a numeric value in a range (a slider's, a progress bar's), with its limits and steps. Pass
    /// <see cref="double.NaN"/> for anything that does not apply. A value that an assistive technology may change
    /// also needs the <see cref="SemanticActions.SetValue"/>, <see cref="SemanticActions.Increment"/> and
    /// <see cref="SemanticActions.Decrement"/> actions.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value.</param>
    /// <param name="step">A small step (an arrow key's).</param>
    /// <param name="jump">A large step (a page key's).</param>
    public SemanticsBuilder Range(double value, double minimum, double maximum, double step = double.NaN, double jump = double.NaN)
    {
        _properties.Number = value;
        _properties.Minimum = minimum;
        _properties.Maximum = maximum;
        _properties.Step = step;
        _properties.Jump = jump;
        return this;
    }

    /// <summary>Removes a numeric value set before (an indeterminate progress bar has none).</summary>
    public SemanticsBuilder NoRange()
    {
        _properties.Number = _properties.Minimum = _properties.Maximum = _properties.Step = _properties.Jump = double.NaN;
        return this;
    }

    /// <summary>Sets whether the element is checked: <see langword="true"/>, <see langword="false"/>, or <see langword="null"/> for mixed.</summary>
    public SemanticsBuilder Toggled(bool? state)
    {
        _properties.Toggled = state switch { true => SemanticProperties.True, false => SemanticProperties.False, null => SemanticProperties.Mixed };
        return this;
    }

    /// <summary>Removes a checked state set before: for a control built on a toggling behaviour that is not a toggle (an expander's header).</summary>
    public SemanticsBuilder NotToggled()
    {
        _properties.Toggled = SemanticProperties.Unset;
        return this;
    }

    /// <summary>Sets whether the element is selected (a radio button, a tab, a list option).</summary>
    public SemanticsBuilder Selected(bool selected)
    {
        _properties.Selected = selected ? SemanticProperties.True : SemanticProperties.False;
        return this;
    }

    /// <summary>Sets whether the element is expanded (an expander, a tree item, a combo box).</summary>
    public SemanticsBuilder Expanded(bool expanded)
    {
        _properties.Expanded = expanded ? SemanticProperties.True : SemanticProperties.False;
        return this;
    }

    /// <summary>Marks the element disabled: it is shown but does not react. The framework sets it for disabled nodes.</summary>
    public SemanticsBuilder Disabled(bool disabled = true) => Flag(SemanticFlags.Disabled, disabled);

    /// <summary>Marks the element's value read-only.</summary>
    public SemanticsBuilder ReadOnly(bool readOnly = true) => Flag(SemanticFlags.ReadOnly, readOnly);

    /// <summary>Marks a field as one that must be filled in.</summary>
    public SemanticsBuilder Required(bool required = true) => Flag(SemanticFlags.Required, required);

    /// <summary>Marks a field's value as invalid.</summary>
    /// <remarks>Every system but Android reads the <see cref="ErrorMessage"/>'s text, or "Invalid entry" (<see cref="ControlStrings.InvalidEntry"/>) without one, in the description; the web receives the state itself (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Invalid(bool invalid = true) => Flag(SemanticFlags.Invalid, invalid);

    /// <summary>Marks the element as modal: while it is shown, nothing outside it can be used (a dialog).</summary>
    public SemanticsBuilder Modal(bool modal = true) => Flag(SemanticFlags.Modal, modal);

    /// <summary>Marks the element as busy: its content is being updated.</summary>
    public SemanticsBuilder Busy(bool busy = true) => Flag(SemanticFlags.Busy, busy);

    /// <summary>
    /// Flags the element as hidden: it stays in the semantic tree, and assistive technologies skip it and its content. To
    /// leave a node out of the tree altogether, as decoration is, use <c>.AccessibilityHidden()</c> instead.
    /// </summary>
    public SemanticsBuilder Hidden(bool hidden = true) => Flag(SemanticFlags.Hidden, hidden);

    /// <summary>Marks a list or grid as allowing several selected items.</summary>
    public SemanticsBuilder Multiselectable(bool multiselectable = true) => Flag(SemanticFlags.Multiselectable, multiselectable);

    /// <summary>Marks a link as visited.</summary>
    public SemanticsBuilder Visited(bool visited = true) => Flag(SemanticFlags.Visited, visited);

    /// <summary>Sets a heading's level (1 to 6), or a tree item's depth (1 for top-level items).</summary>
    /// <remarks>The web and Windows receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Level(int level)
    {
        _properties.Level = Math.Max(0, level);
        return this;
    }

    /// <summary>
    /// Sets where the element is in its set (a list item's, a tab's, a radio button's), counting from 1, and how
    /// large the set is. For a virtualised list this is the item's index in the whole list, not among the items
    /// that exist.
    /// </summary>
    public SemanticsBuilder PositionInSet(int position, int size)
    {
        _properties.PositionInSet = Math.Max(0, position);
        _properties.SizeOfSet = Math.Max(0, size);
        return this;
    }

    /// <summary>Sets a table's or grid's size in rows and columns (all of them, for a virtualised one); -1 for unknown.</summary>
    /// <remarks>Only the web and tests receive table positions: a table must make sense read row by row (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder TableSize(int rows, int columns)
    {
        _properties.RowCount = rows;
        _properties.ColumnCount = columns;
        return this;
    }

    /// <summary>Sets a row's index in its table (from 0, among all rows of a virtualised table).</summary>
    public SemanticsBuilder RowIndex(int row)
    {
        _properties.RowIndex = row;
        return this;
    }

    /// <summary>Sets a cell's position in its table (from 0) and its span.</summary>
    /// <remarks>Only the web and tests receive table positions (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Cell(int row, int column, int rowSpan = 1, int columnSpan = 1)
    {
        _properties.RowIndex = row;
        _properties.ColumnIndex = column;
        _properties.RowSpan = rowSpan;
        _properties.ColumnSpan = columnSpan;
        return this;
    }

    /// <summary>Sets the axis of a slider, scroll bar, list, splitter or tool bar.</summary>
    public SemanticsBuilder Orientation(Orientation orientation)
    {
        _properties.Orientation = (byte)(1 + (int)orientation);
        return this;
    }

    /// <summary>Sets the direction text in the element runs in.</summary>
    public SemanticsBuilder TextDirection(bool rightToLeft)
    {
        _properties.TextDirection = rightToLeft ? (byte)2 : (byte)1;
        return this;
    }

    /// <summary>Says that the element opens a popup of a kind.</summary>
    public SemanticsBuilder HasPopup(PopupKind kind)
    {
        _properties.HasPopup = (byte)(1 + (int)kind);
        return this;
    }

    /// <summary>Makes changes of the element announced while focus is elsewhere.</summary>
    /// <param name="live">How urgently.</param>
    /// <param name="atomic">Whether the whole element is read on a change, not only what changed.</param>
    public SemanticsBuilder LiveRegion(LiveRegion live, bool atomic = false)
    {
        _properties.Live = live;
        return Flag(SemanticFlags.LiveAtomic, atomic);
    }

    /// <summary>Adds actions the element supports; <see cref="ISemanticBehaviour.Perform"/> (or the built-in routing) carries them out.</summary>
    public SemanticsBuilder Actions(SemanticActions actions)
    {
        _properties.Actions |= actions;
        return this;
    }

    /// <summary>Removes actions set before.</summary>
    public SemanticsBuilder RemoveActions(SemanticActions actions)
    {
        _properties.Actions &= ~actions;
        return this;
    }

    /// <summary>Sets a scroll container's offsets and their largest values, in logical pixels; <see cref="double.NaN"/> for an axis that does not scroll.</summary>
    public SemanticsBuilder Scroll(double x, double maxX, double y, double maxY)
    {
        _properties.ScrollX = x;
        _properties.ScrollXMax = maxX;
        _properties.ScrollY = y;
        _properties.ScrollYMax = maxY;
        return this;
    }

    /// <summary>Sets the selected range of the element's text, in UTF-16 offsets: the anchor stays when it is extended, the focus is where the caret is.</summary>
    public SemanticsBuilder TextSelection(int anchor, int focus)
    {
        _properties.SelectionAnchor = anchor;
        _properties.SelectionFocus = focus;
        return this;
    }

    /// <summary>
    /// Says that the element is the current one among related elements, and of which kind (a breadcrumb's last page, a
    /// calendar's today); <see langword="null"/> takes it back. A selected item is selected, not current.
    /// </summary>
    /// <remarks>The web and Windows receive it as a state; macOS, Linux and iOS read its kind in the description ("Current page"); Android does not receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Current(SemanticCurrent? current)
    {
        _properties.Current = current is { } value ? (byte)(1 + (int)value) : (byte)0;
        return this;
    }

    /// <summary>Says how a column header's or row header's column or row is sorted; <see langword="null"/> takes it back.</summary>
    /// <remarks>The web and Windows receive it as a state; macOS, Linux and iOS read it in the description ("Sorted ascending"); Android does not receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Sort(SortDirection? direction)
    {
        _properties.SortDirection = direction is { } value ? (byte)(1 + (int)value) : (byte)0;
        return this;
    }

    /// <summary>
    /// Relates the element to others, replacing what an earlier describer set for the same relation; no targets remove
    /// it. A target that is not an element is related through the first element inside it. <see cref="SemanticRelation.ErrorMessage"/>
    /// and <see cref="SemanticRelation.ActiveDescendant"/> take one target.
    /// </summary>
    public SemanticsBuilder Relation(SemanticRelation relation, params ReadOnlySpan<Node> targets)
    {
        if (targets.Length > 1 && relation is SemanticRelation.ErrorMessage or SemanticRelation.ActiveDescendant)
            targets = targets[..1];
        _properties.SetRelation(relation, targets);
        return this;
    }

    /// <summary>The element is named by another's text (a label next to a field). Its own name, if set, wins.</summary>
    public SemanticsBuilder LabelledBy(Node? label) => Relation(SemanticRelation.LabelledBy, label is null ? [] : [label]);

    /// <summary>The element is described by another's text.</summary>
    public SemanticsBuilder DescribedBy(Node? description) => Relation(SemanticRelation.DescribedBy, description is null ? [] : [description]);

    /// <summary>The element controls another (a tab its panel, a combo box its list).</summary>
    public SemanticsBuilder Controls(Node? controlled) => Relation(SemanticRelation.Controls, controlled is null ? [] : [controlled]);

    /// <summary>Another element gives details about this one.</summary>
    /// <remarks>Only the web and tests receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder Details(Node? details) => Relation(SemanticRelation.Details, details is null ? [] : [details]);

    /// <summary>Another element shows the error of this one's value.</summary>
    /// <remarks>While the element is invalid, the web receives the relation and every system but Android the message in the description (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder ErrorMessage(Node? message) => Relation(SemanticRelation.ErrorMessage, message is null ? [] : [message]);

    /// <summary>Reading goes on at another element after this one, where reading order is not the tree's.</summary>
    /// <remarks>Only the web and tests receive it (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder FlowsTo(Node? next) => Relation(SemanticRelation.FlowsTo, next is null ? [] : [next]);

    /// <summary>The descendant that is active while this element keeps focus (a list's current item, a menu's highlighted item).</summary>
    public SemanticsBuilder ActiveDescendant(Node? descendant) => Relation(SemanticRelation.ActiveDescendant, descendant is null ? [] : [descendant]);

    /// <summary>
    /// Offers an action under a name besides the element's standard ones ("Delete", "Archive", "Reply"): what a swipe, a
    /// context menu or a button that shows on hover does for a pointer user. The identifier, 0 or more, comes back in
    /// <see cref="SemanticActionRequest.CustomAction"/> to the <see cref="ISemanticBehaviour.Perform"/> (or
    /// <see cref="Node.PerformSemanticAction"/>) of the describer that offered it; an action offered again with the same
    /// identifier replaces the earlier one. Actions are described like any value, so a control offers those its state
    /// allows.
    /// </summary>
    /// <param name="id">The action's identifier, unique on the element.</param>
    /// <param name="name">What an assistive technology calls it.</param>
    /// <remarks>Only the web and tests receive custom actions: offer each another way too (a shortcut, a context menu) (<c>docs/architecture/accessibility.md</c>, "What a control can count on").</remarks>
    public SemanticsBuilder CustomAction(int id, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentException.ThrowIfNullOrEmpty(name);
        return AddCustomAction(id, name);
    }

    /// <summary>Removes a custom action offered before.</summary>
    public SemanticsBuilder RemoveCustomAction(int id)
    {
        List<SemanticCustomAction> actions = _properties.CustomActions;
        for (int i = actions.Count - 1; i >= 0; i--)
        {
            if (actions[i].Id == id)
                actions.RemoveAt(i);
        }

        if (actions.Count == 0)
            _properties.Actions &= ~SemanticActions.CustomAction;
        return this;
    }

    /// <summary>Adds a custom action with any identifier: the application's own (<c>.AccessibleAction</c>) are negative.</summary>
    internal SemanticsBuilder AddCustomAction(int id, string name)
    {
        List<SemanticCustomAction> actions = _properties.CustomActions;
        for (int i = 0; i < actions.Count; i++)
        {
            if (actions[i].Id == id)
            {
                actions[i] = new SemanticCustomAction(id, name);
                return this;
            }
        }

        actions.Add(new SemanticCustomAction(id, name));
        _properties.Actions |= SemanticActions.CustomAction;
        return this;
    }

    private SemanticsBuilder Flag(SemanticFlags flag, bool on)
    {
        if (on)
            _properties.Flags |= flag;
        else
            _properties.Flags &= ~flag;
        return this;
    }
}

/// <summary>
/// What a behaviour that makes a node a control (<c>.Checkable</c>, <c>.Adjustable</c>, a control author's own)
/// tells assistive technologies, and how it carries out their requests. A behaviour modifier stores its object in
/// the node's interaction data; the semantic tree finds it there, so a new control needs no change to the tree. An
/// application attaches one of its own with <c>.Semantics(behaviour)</c>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Describe"/> is tracked like a binding: the state it reads is recorded and a change describes the node
/// again. It runs only while an assistive technology is attached, so a behaviour pays nothing otherwise.
/// </para>
/// <para>
/// <see cref="Perform"/> runs on the UI thread, outside any frame, and should take the path the pointer and the
/// keyboard take (a checkbox's <c>Toggle</c>, a slider's step). Return <see langword="false"/> for an action the
/// behaviour does not handle; the framework then tries its own routing (clicks go to the node's click handler,
/// focus to <see cref="Node.Focus()"/>, scrolling to the enclosing scroll containers).
/// </para>
/// </remarks>
public interface ISemanticBehaviour
{
    /// <summary>Describes the node the behaviour is attached to.</summary>
    void Describe(SemanticsBuilder semantics);

    /// <summary>Carries out an assistive technology's request; whether it was handled.</summary>
    bool Perform(Node node, in SemanticActionRequest request);
}
