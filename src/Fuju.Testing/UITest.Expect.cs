using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Theming;

namespace Fuju.Testing;

// Expectations, finding by what assistive technology sees, actions by what the user means, and the audit.
public sealed partial class UITest
{
    // ---- Expectations ----

    /// <summary>
    /// What the test expects of the node with a test identifier: <c>ui.Expect("welcome").HasText("Welcome, Ada")</c>. The
    /// node is found when a member of the <see cref="Expectation"/> is called, so the node need not exist yet, and
    /// <c>ui.Expect("error").IsAbsent()</c> expects that it does not.
    /// </summary>
    public Expectation Expect(string testId)
    {
        ArgumentNullException.ThrowIfNull(testId);
        return new Expectation(this, Query, testId);
    }

    /// <summary>What the test expects of a node it has found: <c>ui.Expect(ui.FindByText("Sign in")).IsEnabled()</c>.</summary>
    public Expectation Expect(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new Expectation(this, node);
    }

    // ---- Finding by role and name ----

    /// <summary>
    /// The node of the one accessible element with a role and, if given, a name:
    /// <c>ui.Click(ui.FindByRole(SemanticRole.Button, "Sign in"))</c>. It finds a control by what a screen reader calls
    /// it, whatever nodes it is made of.
    /// </summary>
    /// <exception cref="UITestException">There is no such element, or more than one, or the application does not keep accessibility.</exception>
    public Node FindByRole(SemanticRole role, string? name = null) => Query.FindByRole(role, name);

    /// <summary>The nodes of every accessible element with a role, in tree order: <c>ui.FindAllByRole(SemanticRole.CheckBox)</c>.</summary>
    /// <exception cref="UITestException">The application does not keep accessibility.</exception>
    public List<Node> FindAllByRole(SemanticRole role) => Query.FindAllByRole(role);

    /// <summary>
    /// The node of the one control a screen reader names <paramref name="label"/>: by its own name
    /// (<c>CheckBox("Agree", ...)</c>, <c>.AccessibleName("Volume")</c>) or its label's (<c>.LabelledBy(label)</c>). Text
    /// that only reads as itself is not a control: find it with <see cref="FindByText"/>.
    /// </summary>
    /// <exception cref="UITestException">There is no such control, or more than one, or the application does not keep accessibility.</exception>
    public Node FindByLabel(string label) => Query.FindByLabel(label);

    /// <summary>Every accessible element with a role, in tree order, as a screen reader sees them now.</summary>
    /// <exception cref="UITestException">The application does not keep accessibility.</exception>
    public List<AccessibleElement> FindAllAccessible(SemanticRole role)
    {
        var result = new List<AccessibleElement>();
        foreach (AccessibleElement element in RequireTree("FindAllAccessible").DescendantsAndSelf())
        {
            if (element.Role == role)
                result.Add(element);
        }

        return result;
    }

    // ---- Actions on the node with a test identifier ----

    /// <summary>Clicks the node with a test identifier, as <see cref="Click(Node)"/> does.</summary>
    public void Click(string testId) => Click(FindByTestId(testId));

    /// <summary>Double-clicks the node with a test identifier, as <see cref="DoubleClick(Node)"/> does.</summary>
    public void DoubleClick(string testId) => DoubleClick(FindByTestId(testId));

    /// <summary>Clicks the node with a test identifier with the secondary button, as <see cref="RightClick(Node)"/> does.</summary>
    public void RightClick(string testId) => RightClick(FindByTestId(testId));

    /// <summary>Moves the pointer over the node with a test identifier, as <see cref="Hover(Node)"/> does.</summary>
    public void Hover(string testId) => Hover(FindByTestId(testId));

    /// <summary>Clicks the node with a test identifier, then types text into it, after what it holds, as <see cref="Type(Node, string)"/> does.</summary>
    public void Type(string testId, string text) => Type(FindByTestId(testId), text);

    // ---- Actions by intent ----

    /// <summary>
    /// Makes a text field hold exactly <paramref name="text"/>, as a user who replaces what is there: clicks it, selects
    /// everything, and types the text (deletes, for an empty text). <see cref="Type(Node, string)"/> adds to what the
    /// field holds.
    /// </summary>
    /// <exception cref="UITestException">The node is not a text field or holds none, or it cannot be reached or edited.</exception>
    public void Fill(Node node, string text)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(text);
        RunUntilIdle();
        TextEditorNode editor = node as TextEditorNode ?? SingleEditorIn(node);
        if (editor.IsReadOnly)
            throw new UITestException("Fill cannot edit " + NodeQuery.DescribePath(node) + ": the field is read-only.");
        if (!editor.IsEffectivelyEnabled)
            throw new UITestException("Fill cannot edit " + NodeQuery.DescribePath(node) + ": the field is disabled.");
        Click(editor);
        PressShortcut('a');
        if (text.Length == 0)
        {
            if (editor.Text.Length > 0)
                Press(Key.Backspace);
        }
        else
        {
            Type(text);
        }

        if (editor.Text != text)
        {
            throw new UITestException("Fill expected " + NodeQuery.DescribePath(node) + " to hold \"" + text + "\" afterwards, but it holds \""
                + editor.Text + "\" (a length limit or the field's own filtering changed what was typed).");
        }
    }

    /// <summary>Makes the text field with a test identifier hold exactly <paramref name="text"/>, as <see cref="Fill(Node, string)"/> does.</summary>
    public void Fill(string testId, string text) => Fill(FindByTestId(testId), text);

    /// <summary>
    /// Turns a control on, as a user does, unless it is on already: a check box, a switch, a toggle button, a radio
    /// button. The test says what it wants the control to be, not whether to click.
    /// </summary>
    /// <exception cref="UITestException">The node is not such a control, it is disabled or cannot be reached, or it is not on afterwards.</exception>
    public void Check(Node node) => Toggle(node, on: true);

    /// <summary>Turns the control with a test identifier on, as <see cref="Check(Node)"/> does.</summary>
    public void Check(string testId) => Check(FindByTestId(testId));

    /// <summary>Turns a control off, as a user does, unless it is off already: a check box, a switch, a toggle button.</summary>
    /// <exception cref="UITestException">The node is not such a control, it is disabled or cannot be reached, or it is not off afterwards.</exception>
    public void Uncheck(Node node) => Toggle(node, on: false);

    /// <summary>Turns the control with a test identifier off, as <see cref="Uncheck(Node)"/> does.</summary>
    public void Uncheck(string testId) => Uncheck(FindByTestId(testId));

    /// <summary>
    /// Chooses the item named <paramref name="option"/> in a control, as a user does: opens a combo box and clicks the
    /// item in its list; clicks the radio button of a group, the segment of a segmented control, the tab of a tab view or
    /// selector bar, the item of a list. Does nothing when that item is chosen already.
    /// </summary>
    /// <exception cref="UITestException">The control has no item of that name, or more than one, or the item is disabled or is not chosen afterwards.</exception>
    public void Select(Node node, string option)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(option);
        AccessibleElement control = ElementFor(node, "Select", SaysChoice);
        if (control.Role is SemanticRole.ComboBox or SemanticRole.EditableComboBox)
        {
            SelectInComboBox(node, control, option);
            return;
        }

        AccessibleElement item = ItemNamed(node, control, option);
        if (IsChosen(item))
            return;
        if (item.IsDisabled)
            throw new UITestException("Select cannot choose \"" + option + "\" in " + NodeQuery.DescribePath(node) + ": the item is disabled.");
        Click(ClickTarget(item.Node!));
        item = ItemNamed(node, ElementFor(node, "Select", SaysChoice), option);
        if (!IsChosen(item))
            throw ActionFailed("Select", node, "\"" + option + "\" to be chosen", "it is not");
    }

    /// <summary>Chooses the item named <paramref name="option"/> in the control with a test identifier, as <see cref="Select(Node, string)"/> does.</summary>
    public void Select(string testId, string option) => Select(FindByTestId(testId), option);

    /// <summary>
    /// Sets a control's number as assistive technology does (its <c>SetValue</c> action): a slider, a number box. The
    /// control applies its own range and step, so read the result with <see cref="Expectation.HasValue(double, double)"/>.
    /// To drive it as a hand does, <see cref="Drag(Node, Point, int)"/> a slider or <see cref="Fill(Node, string)"/> a number box.
    /// </summary>
    /// <exception cref="UITestException">The node is not a control with a number that can be set, or it is disabled.</exception>
    public void SetValue(Node node, double value)
    {
        ArgumentNullException.ThrowIfNull(node);
        AccessibleElement element = ElementFor(node, "SetValue", static e => (e.Actions & SemanticActions.SetValue) != 0);
        if ((element.Actions & SemanticActions.SetValue) == 0)
            throw ActionFailed("SetValue", node, "a control whose number can be set", "it is " + Article(element.Role) + " that takes no value from assistive technology");
        if (element.IsDisabled)
            throw new UITestException("SetValue cannot set " + NodeQuery.DescribePath(node) + ": it is disabled.");
        if (!PerformAccessibilityAction(element, new SemanticActionRequest(SemanticAction.SetValue) { Number = value }))
            throw ActionFailed("SetValue", node, "the control to take " + Format(value), "it did not handle the request");
    }

    /// <summary>Sets the number of the control with a test identifier, as <see cref="SetValue(Node, double)"/> does.</summary>
    public void SetValue(string testId, double value) => SetValue(FindByTestId(testId), value);

    /// <summary>Expands a control, as a user does, unless it is expanded already: an expander, a tree item, a combo box.</summary>
    /// <exception cref="UITestException">The node is not a control that expands, it is disabled or cannot be reached, or it is not expanded afterwards.</exception>
    public void Expand(Node node) => SetExpanded(node, expanded: true);

    /// <summary>Expands the control with a test identifier, as <see cref="Expand(Node)"/> does.</summary>
    public void Expand(string testId) => Expand(FindByTestId(testId));

    /// <summary>Collapses a control, as a user does, unless it is collapsed already.</summary>
    /// <exception cref="UITestException">The node is not a control that expands, it is disabled or cannot be reached, or it is not collapsed afterwards.</exception>
    public void Collapse(Node node) => SetExpanded(node, expanded: false);

    /// <summary>Collapses the control with a test identifier, as <see cref="Collapse(Node)"/> does.</summary>
    public void Collapse(string testId) => Collapse(FindByTestId(testId));

    // ---- Audit ----

    /// <summary>
    /// Checks the window as it is now for what every window should hold, and fails naming each node that does not:
    /// <list type="bullet">
    /// <item><description>a test identifier is on one node only; and</description></item>
    /// <item><description>every control a user operates (a button, a link, a check box, a switch, a radio button, a slider, a text
    /// field, a combo box, a tab, a menu item) has a name a screen reader can say, its own or its label's.</description></item>
    /// </list>
    /// Call it on each screen the application has, in the state worth checking: one line guards them against a later
    /// change that drops a name or repeats an identifier.
    /// </summary>
    /// <exception cref="UITestException">Something fails a check; the message lists every failure. Or the application does not keep accessibility.</exception>
    public void Audit()
    {
        AccessibleElement tree = RequireTree("Audit");
        var failures = new List<string>();

        // A test identifier on one node only.
        var byId = new Dictionary<string, List<Node>>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (Node n in FindAll(static n => n.TestIdentifier is not null))
        {
            string id = n.TestIdentifier!;
            if (!byId.TryGetValue(id, out List<Node>? nodes))
            {
                byId[id] = nodes = [];
                order.Add(id);
            }

            nodes.Add(n);
        }

        foreach (string id in order)
        {
            List<Node> nodes = byId[id];
            if (nodes.Count < 2)
                continue;
            var sb = new StringBuilder("The test identifier \"").Append(id).Append("\" is on ")
                .Append(nodes.Count.ToString(CultureInfo.InvariantCulture)).Append(" nodes:");
            foreach (Node n in nodes)
                sb.Append("\n    ").Append(NodeQuery.DescribePath(n));
            failures.Add(sb.ToString());
        }

        // Every control a user operates has a name.
        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            if (IsOperable(element.Role) && !element.IsHidden && string.IsNullOrWhiteSpace(element.Name))
                failures.Add(DescribeElement(element) + " has no name a screen reader can say: give it one (.AccessibleName(...)) or a label (.LabelledBy(...)).");
        }

        if (failures.Count == 0)
            return;
        var message = new StringBuilder("The window fails its audit in ").Append(failures.Count.ToString(CultureInfo.InvariantCulture))
            .Append(failures.Count == 1 ? " place:" : " places:");
        foreach (string failure in failures)
            message.Append("\n  ").Append(failure);
        message.Append('\n').Append(DescribeTree(tree));
        throw new UITestException(message.ToString());
    }

    // ---- Shared by expectations, finding and actions ----

    /// <summary>The window's semantic tree now, without running first; null when the application does not keep accessibility.</summary>
    internal AccessibleElement? ReadTree() => Host.ReadAccessibility();

    /// <summary>The window's semantic tree after running until idle, or a failure that says what needs it.</summary>
    internal AccessibleElement RequireTree(string member)
    {
        RunUntilIdle();
        return ReadTree() ?? throw new UITestException(
            member + " reads the window's semantic tree, as a screen reader reads it, and the window has none: the application does not keep accessibility (FujuAccessibility is false).");
    }

    /// <summary>
    /// A node's accessible element: the element of the node, else the element of the node that stands in for it
    /// (<see cref="Node.SemanticStandIn"/>: a number box's field, an expander's header). When <paramref name="says"/> is
    /// given and the node's own element says nothing of that kind while its stand-in's does (a number box named with
    /// <c>.AccessibleName</c> is a group, and its number is on its field), the stand-in's. Null, with the reason, when
    /// there is neither.
    /// </summary>
    internal static AccessibleElement? ElementOf(AccessibleElement tree, Node node, Func<AccessibleElement, bool>? says, out string? problem)
    {
        Node? standIn = node.SemanticStandIn;
        AccessibleElement? own = null, stand = null;
        foreach (AccessibleElement element in tree.DescendantsAndSelf())
        {
            if (element.Node == node)
                own ??= element;
            else if (standIn is not null && element.Node == standIn)
                stand ??= element;
        }

        AccessibleElement? found = own is not null && (says is null || says(own) || stand is null || !says(stand)) ? own : stand ?? own;
        problem = found is null
            ? "the node has no accessible element of its own: it says nothing to assistive technology (give it a role with .Semantics(...)), or it is hidden from it"
            : null;
        return found;
    }

    /// <summary>The accessible element of a node, for an action, or a failure that says why there is none.</summary>
    private AccessibleElement ElementFor(Node node, string action, Func<AccessibleElement, bool>? says = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        AccessibleElement tree = RequireTree(action);
        if (!node.IsMounted || HostOf(node) is null)
            throw new UITestException(action + " cannot act on " + NodeQuery.Describe(node) + ": it is not in the window.");
        return ElementOf(tree, node, says, out string? problem)
            ?? throw new UITestException(action + " cannot act on " + NodeQuery.DescribePath(node) + ": " + problem + ".\n" + DescribeTree(tree));
    }

    /// <summary>
    /// The node a click on a control must go to: the first node, from the control's own down in tree order, that takes
    /// focus, as the part of a control that takes a click does (a toggle switch's track and label rather than its header,
    /// a radio group's button rather than the group); the node itself when none does. Asking moves focus there, as the
    /// click that follows would.
    /// </summary>
    private static Node ClickTarget(Node node) => FirstFocusable(node) ?? node;

    private static Node? FirstFocusable(Node node)
    {
        if (node.Focus())
            return node;
        foreach (Node child in node.Children)
        {
            if (FirstFocusable(child) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>Turns a control on or off with clicks: a three-state control takes up to three, passing through its third state.</summary>
    private void Toggle(Node node, bool on)
    {
        string action = on ? "Check" : "Uncheck";
        AccessibleElement element = ElementFor(node, action, SaysToggled);
        if (element.Toggled == on)
            return;
        if (element.Toggled is null && !element.IsMixed)
            throw ActionFailed(action, node, "a control that turns on and off", "it is " + Article(element.Role) + ", which is neither on nor off");
        if (element.IsDisabled)
            throw new UITestException(action + " cannot change " + NodeQuery.DescribePath(node) + ": it is disabled.");
        Node target = ClickTarget(element.Node ?? node);
        for (int click = 0; click < 3; click++)
        {
            int before = ToggleState(element);
            Click(target);
            element = ElementFor(node, action, SaysToggled);
            if (element.Toggled == on)
                return;
            if (ToggleState(element) == before)
                break;
        }

        throw ActionFailed(action, node, on ? "it to be on" : "it to be off", element.IsMixed ? "it is neither on nor off" : on ? "it is off" : "it is on");
    }

    /// <summary>Whether an element is on, off or mixed.</summary>
    internal static bool SaysToggled(AccessibleElement e) => e.Toggled is not null || e.IsMixed;

    /// <summary>Whether an element expands.</summary>
    internal static bool SaysExpanded(AccessibleElement e) => e.Expanded is not null;

    /// <summary>Whether an element offers a choice: a combo box, or items to choose.</summary>
    internal static bool SaysChoice(AccessibleElement e) => e.Role is SemanticRole.ComboBox or SemanticRole.EditableComboBox || ItemsOf(e).Count > 0;

    private static int ToggleState(AccessibleElement element) => element.IsMixed ? 2 : element.Toggled == true ? 1 : 0;

    private void SetExpanded(Node node, bool expanded)
    {
        string action = expanded ? "Expand" : "Collapse";
        AccessibleElement element = ElementFor(node, action, SaysExpanded);
        if (element.Expanded == expanded)
            return;
        if (element.Expanded is null)
            throw ActionFailed(action, node, "a control that expands", "it is " + Article(element.Role) + ", which does not expand");
        if (element.IsDisabled)
            throw new UITestException(action + " cannot change " + NodeQuery.DescribePath(node) + ": it is disabled.");
        Click(ClickTarget(element.Node ?? node));
        if (ElementFor(node, action, SaysExpanded).Expanded != expanded)
            throw ActionFailed(action, node, expanded ? "it to be expanded" : "it to be collapsed", expanded ? "it is collapsed" : "it is expanded");
    }

    /// <summary>Opens a combo box, clicks the one option of that name in its list, and checks that it closed with that value.</summary>
    private void SelectInComboBox(Node node, AccessibleElement combo, string option)
    {
        if (combo.Value == option && combo.Expanded != true)
            return;
        if (combo.IsDisabled)
            throw new UITestException("Select cannot open " + NodeQuery.DescribePath(node) + ": it is disabled.");
        if (combo.Expanded != true)
        {
            Click(ClickTarget(combo.Node ?? node));
            combo = ElementFor(node, "Select", SaysChoice);
            if (combo.Expanded != true)
                throw ActionFailed("Select", node, "its list to open when clicked", "it stayed closed");
        }

        var options = new List<AccessibleElement>();
        CollectNamed(combo, option, options);
        if (options.Count == 0 && combo.Controls is { } list)
            CollectNamed(list, option, options);
        if (options.Count != 1)
        {
            throw new UITestException("Select found " + (options.Count == 0 ? "no option" : options.Count.ToString(CultureInfo.InvariantCulture) + " options")
                + " named \"" + option + "\" in the open list of " + NodeQuery.DescribePath(node) + ".\n" + DescribeTree(RequireTree("Select")));
        }

        if (options[0].IsDisabled)
            throw new UITestException("Select cannot choose \"" + option + "\" in " + NodeQuery.DescribePath(node) + ": the option is disabled.");
        Click(ClickTarget(options[0].Node!));
        combo = ElementFor(node, "Select", SaysChoice);
        if (combo.Expanded == true)
            throw ActionFailed("Select", node, "its list to close on \"" + option + "\"", "it is still open");
        if (combo.Value != option)
            throw ActionFailed("Select", node, "the value \"" + option + "\"", combo.Value is null ? "it has none" : "it has \"" + combo.Value + "\"");
    }

    private static void CollectNamed(AccessibleElement element, string name, List<AccessibleElement> result)
    {
        foreach (AccessibleElement child in element.Children)
        {
            if (child.Name == name && child.Node is not null && !IsText(child.Role))
                result.Add(child);
            else
                CollectNamed(child, name, result);
        }
    }

    /// <summary>The one item named <paramref name="option"/> of a control that has items to choose.</summary>
    private AccessibleElement ItemNamed(Node node, AccessibleElement control, string option)
    {
        List<AccessibleElement> items = ItemsOf(control);
        AccessibleElement? found = null;
        int count = 0;
        foreach (AccessibleElement item in items)
        {
            if (item.Name == option)
            {
                found = item;
                count++;
            }
        }

        if (count == 1 && found!.Node is not null)
            return found;
        string why = items.Count == 0
            ? "it is " + Article(control.Role) + " with no items that can be chosen"
            : count == 0 ? "it has no item of that name" : count.ToString(CultureInfo.InvariantCulture) + " of its items have that name";
        throw new UITestException("Select cannot choose \"" + option + "\" in " + NodeQuery.DescribePath(node) + ": " + why + ".\n" + DescribeTree(RequireTree("Select")));
    }

    /// <summary>The items of a control that can be chosen: the first elements below it that are on or off, or selected or not.</summary>
    internal static List<AccessibleElement> ItemsOf(AccessibleElement control)
    {
        var result = new List<AccessibleElement>();
        CollectItems(control, result);
        return result;

        static void CollectItems(AccessibleElement element, List<AccessibleElement> result)
        {
            foreach (AccessibleElement child in element.Children)
            {
                if (child.Toggled is not null || child.IsMixed || child.Selected is not null)
                    result.Add(child);
                else
                    CollectItems(child, result);
            }
        }
    }

    /// <summary>Whether an item is the chosen one: on (a radio button, a segment) or selected (a tab, a list item).</summary>
    internal static bool IsChosen(AccessibleElement item) => item.Toggled == true || item.Selected == true;

    /// <summary>The one text field in a node.</summary>
    private static TextEditorNode SingleEditorIn(Node node)
    {
        var editors = new List<Node>();
        NodeQuery.Collect(node, static n => n is TextEditorNode, editors);
        return editors.Count switch
        {
            1 => (TextEditorNode)editors[0],
            0 => throw new UITestException("Fill needs a text field, and " + NodeQuery.DescribePath(node) + " neither is one nor holds one."),
            _ => throw new UITestException("Fill needs one text field, and " + NodeQuery.DescribePath(node) + " holds "
                + editors.Count.ToString(CultureInfo.InvariantCulture) + ": name the one to fill."),
        };
    }

    private UITestException ActionFailed(string action, Node node, string wanted, string actual)
    {
        var sb = new StringBuilder(action).Append(" expected ").Append(wanted).Append(" for ").Append(NodeQuery.Describe(node))
            .Append(", but ").Append(actual).Append(".\nWhere: ").Append(NodeQuery.DescribePath(node));
        if (ReadTree() is { } tree)
            sb.Append('\n').Append(DescribeTree(tree));
        return new UITestException(sb.ToString());
    }

    /// <summary>The theme a token is resolved in for a node: that of the window or popup the node is in.</summary>
    internal Theme ThemeFor(Node node) => HostOf(node)?.Theme ?? Theme;

    internal string ThemeName(Node node) => HostOf(node) is { } host && host != Host ? "the theme of the popup it is in" : "the window's theme";

    /// <summary>The node that has focus in the window or popup a node is in.</summary>
    internal Node? FocusedNodeFor(Node node) => (HostOf(node) ?? Host).FocusedNode;

    /// <summary>Whether a role is text that reads as itself, not a control.</summary>
    internal static bool IsText(SemanticRole role) =>
        role is SemanticRole.Window or SemanticRole.Label or SemanticRole.TextRun or SemanticRole.Paragraph or SemanticRole.Heading;

    /// <summary>Whether a user operates an element of a role, so that it needs a name.</summary>
    private static bool IsOperable(SemanticRole role) => role switch
    {
        SemanticRole.Button or SemanticRole.DefaultButton or SemanticRole.Link or SemanticRole.CheckBox or SemanticRole.Switch
            or SemanticRole.RadioButton or SemanticRole.Slider or SemanticRole.SpinButton or SemanticRole.TextInput
            or SemanticRole.MultilineTextInput or SemanticRole.PasswordInput or SemanticRole.SearchInput or SemanticRole.NumberInput
            or SemanticRole.ComboBox or SemanticRole.EditableComboBox or SemanticRole.Tab or SemanticRole.MenuItem
            or SemanticRole.MenuItemCheckBox or SemanticRole.MenuItemRadio => true,
        _ => false,
    };

#pragma warning disable FUJU0204 // The role's name in a test failure is the point; Fuju.Testing ships in test executables only.
    /// <summary>A role's name, as a message gives it.</summary>
    internal static string RoleName(SemanticRole role) => role.ToString();
#pragma warning restore FUJU0204

    /// <summary>"a CheckBox", "an Image".</summary>
    internal static string Article(SemanticRole role)
    {
        string name = RoleName(role);
        return (name.Length > 0 && "AEIOU".Contains(name[0], StringComparison.Ordinal) ? "an " : "a ") + name;
    }

    /// <summary>An element as a failure names it: its role and name, then its node and where it is, else the named elements around it.</summary>
    internal static string DescribeElement(AccessibleElement element)
    {
        var sb = new StringBuilder(RoleName(element.Role));
        if (!string.IsNullOrEmpty(element.Name))
            sb.Append(" \"").Append(element.Name).Append('"');
        if (element.TestId is { } id && element.Node?.TestIdentifier != id)
            sb.Append(" (test id \"").Append(id).Append("\")");
        if (element.Node is { } node)
            sb.Append(", the node ").Append(NodeQuery.DescribePath(node));
        for (AccessibleElement? e = element.Parent; e is not null && e.Role != SemanticRole.Window; e = e.Parent)
        {
            if (!string.IsNullOrEmpty(e.Name))
                sb.Append(" in ").Append(RoleName(e.Role)).Append(" \"").Append(e.Name).Append('"');
        }

        return sb.ToString();
    }

    private const int TreeLines = 40;

    /// <summary>
    /// The window as assistive technology sees it, for a failure: one line per element, indented by depth, with its role,
    /// name, value, state and test identifier; text runs and unnamed containers left out, at most <see cref="TreeLines"/> lines.
    /// </summary>
    internal static string DescribeTree(AccessibleElement tree)
    {
        var sb = new StringBuilder("The window as assistive technology sees it:");
        int lines = 0, more = 0;
        Append(tree, 1, sb, ref lines, ref more);
        if (more > 0)
            sb.Append("\n  and ").Append(more.ToString(CultureInfo.InvariantCulture)).Append(" more");
        return sb.ToString();

        static void Append(AccessibleElement element, int depth, StringBuilder sb, ref int lines, ref int more)
        {
            bool shown = element.Role != SemanticRole.TextRun
                && !(element.Role == SemanticRole.GenericContainer && string.IsNullOrEmpty(element.Name));
            if (shown)
            {
                if (lines < TreeLines)
                {
                    sb.Append('\n').Append(' ', depth * 2);
                    AppendElement(element, sb);
                    lines++;
                }
                else
                {
                    more++;
                }

                depth++;
            }

            foreach (AccessibleElement child in element.Children)
                Append(child, depth, sb, ref lines, ref more);
        }
    }

    private static void AppendElement(AccessibleElement e, StringBuilder sb)
    {
        sb.Append(RoleName(e.Role));
        if (!string.IsNullOrEmpty(e.Name))
            sb.Append(" \"").Append(e.Name).Append('"');
        if (e.Value is not null && e.Value != e.Name)
            sb.Append(" value \"").Append(e.Value.Length > 40 ? e.Value[..40] + "..." : e.Value).Append('"');
        if (!double.IsNaN(e.Number))
            sb.Append(" number ").Append(Format(e.Number));
        if (e.IsMixed)
            sb.Append(", mixed");
        else if (e.Toggled is { } on)
            sb.Append(on ? ", on" : ", off");
        if (e.Selected == true)
            sb.Append(", selected");
        if (e.Expanded is { } expanded)
            sb.Append(expanded ? ", expanded" : ", collapsed");
        if (e.IsDisabled)
            sb.Append(", disabled");
        if (e.IsInvalid)
            sb.Append(", invalid");
        if (e.TestId is not null)
            sb.Append("  [test id \"").Append(e.TestId).Append("\"]");
    }

    internal static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

    internal static string Describe(Rect rect) =>
        Format(rect.X) + ", " + Format(rect.Y) + ", " + Format(rect.Width) + " x " + Format(rect.Height);

    /// <summary>A colour as #RRGGBBAA.</summary>
    internal static string Describe(Color color)
    {
        static string Byte(float channel) => ((int)MathF.Round(Math.Clamp(channel, 0f, 1f) * 255f)).ToString("X2", CultureInfo.InvariantCulture);
        return "#" + Byte(color.R) + Byte(color.G) + Byte(color.B) + Byte(color.A);
    }
}
