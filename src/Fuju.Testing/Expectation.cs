using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Theming;

namespace Fuju.Testing;

/// <summary>
/// What a test expects of one node: the node with a test identifier (<see cref="UITest.Expect(string)"/>), a node found
/// (<see cref="UITest.Expect(Node)"/>) or the text node with a text (<see cref="UITest.ExpectText"/>), in the whole window
/// or within a container (<c>ui.Within("card").ExpectText("Draft").IsVisible()</c>):
/// <c>ui.Expect("welcome").HasText("Welcome, Ada")</c>, <c>ui.Expect("agree").IsChecked()</c>,
/// <c>ui.Expect("error").IsAbsent()</c>, <c>ui.ExpectText("No results").IsAbsent()</c>. Each member checks once, now, and
/// throws a <see cref="UITestException"/> that says what was expected, what the node has instead, where the node is
/// and what the window holds. Members return the expectation, so several chain:
/// <c>ui.Expect("sign-in").IsVisible().IsEnabled().HasText("Sign in")</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>No waiting.</b> An expectation does not retry. Every action of <see cref="UITest"/> has run the window until it
/// is idle when it returns, and time moves only when the test moves it, so what an expectation reads is settled. It runs
/// the window until idle once before it reads, for a test that wrote state directly.
/// </para>
/// <para>
/// <b>Not a snapshot.</b> An expectation made from a test identifier or a text finds its node each time a member is
/// called, so one kept in a variable follows the window: <c>var error = ui.Expect("error"); error.IsAbsent(); ui.Click("save");
/// error.IsVisible();</c>.
/// </para>
/// <para>
/// <b>Where the values come from.</b> Presence, visibility, focus, text and colours are read from the node. What a
/// control is set to (<see cref="IsChecked"/>, <see cref="IsSelected"/>, <see cref="IsExpanded"/>,
/// <see cref="HasValue(string)"/>, <see cref="HasValue(double, double)"/>, <see cref="HasSelected"/>,
/// <see cref="HasName"/>, <see cref="IsInvalid"/>, <see cref="HasAnnotation"/>) is read from the window's semantic tree, as a screen reader reads it,
/// so the same call works for every control, built in or the application's own, that describes itself to assistive
/// technology (<c>.Semantics(...)</c>). Those members fail with a message that says so when the application does not
/// keep accessibility (<c>FujuAccessibility</c> is false), and when the node says nothing of that kind (a button is
/// neither checked nor unchecked).
/// </para>
/// </remarks>
public sealed class Expectation
{
    private readonly UITest _ui;
    private readonly NodeQuery? _scope;
    private readonly string? _testId;
    private readonly string? _text;
    private readonly Node? _node;

    /// <summary>An expectation of the node in a query's part of the window with a test identifier, or of the text node with a text.</summary>
    internal Expectation(UITest ui, NodeQuery scope, string value, bool isText)
    {
        _ui = ui;
        _scope = scope;
        if (isText)
            _text = value;
        else
            _testId = value;
    }

    internal Expectation(UITest ui, Node node)
    {
        _ui = ui;
        _node = node;
    }

    // ---- Presence and visibility ----

    /// <summary>The node is in the window: its tree, an overlay or an open popup.</summary>
    public Expectation Exists()
    {
        Begin();
        Require("to be in the window");
        return this;
    }

    /// <summary>
    /// The node is not in the window: no node has the test identifier (<c>ui.Expect("error").IsAbsent()</c>), no text
    /// node has the text (<c>ui.ExpectText("No results").IsAbsent()</c>), or the node found is no longer there. A node
    /// that is still in the window but not shown is <see cref="IsHidden"/>. A node that is leaving
    /// (<see cref="Node.IsExiting"/>) is still there: run its exit to the end first (<see cref="UITest.RunAnimations"/>).
    /// </summary>
    public Expectation IsAbsent()
    {
        Begin();
        if (Find() is { } node)
        {
            string actual = node.IsExiting
                ? "it is still there, leaving: run its exit to the end first (ui.RunAnimations())"
                : "it is there";
            throw Fail("to be absent", actual, node);
        }

        return this;
    }

    /// <summary>The node is in the window and shown: it and every node around it is visible, and it has a size.</summary>
    public Expectation IsVisible()
    {
        Begin();
        Node node = Require("to be visible");
        if (WhyHidden(node) is { } why)
            throw Fail("to be visible", why, node);
        return this;
    }

    /// <summary>The node is in the window and not shown: it or a node around it is not visible, or it has no size.</summary>
    public Expectation IsHidden()
    {
        Begin();
        Node node = Require("to be hidden");
        if (WhyHidden(node) is null)
            throw Fail("to be hidden", "it is shown at " + UITest.Describe(node.BoundsInWindow), node);
        return this;
    }

    // ---- Interaction state ----

    /// <summary>The node and every node around it is enabled.</summary>
    public Expectation IsEnabled()
    {
        Begin();
        Node node = Require("to be enabled");
        if (!node.IsEffectivelyEnabled)
        {
            Node off = Outermost(node, static n => !n.IsEffectivelyEnabled);
            throw Fail("to be enabled", off == node ? "it is disabled" : NodeQuery.Describe(off) + " around it is disabled", node);
        }

        return this;
    }

    /// <summary>The node or a node around it is disabled.</summary>
    public Expectation IsDisabled()
    {
        Begin();
        Node node = Require("to be disabled");
        if (node.IsEffectivelyEnabled)
            throw Fail("to be disabled", "it is enabled", node);
        return this;
    }

    /// <summary>
    /// The node, or a node inside it, has keyboard focus. A control made of several nodes (a toggle switch, a number box)
    /// keeps focus on a part of itself, so the test names the control and not the part.
    /// </summary>
    public Expectation IsFocused()
    {
        Begin();
        Node node = Require("to have focus");
        if (FocusedIn(node) is null)
            throw Fail("to have focus", _ui.FocusedNodeFor(node) is { } other ? "focus is on " + NodeQuery.DescribePath(other) : "nothing has focus", node);
        return this;
    }

    /// <summary>Neither the node nor a node inside it has keyboard focus.</summary>
    public Expectation IsNotFocused()
    {
        Begin();
        Node node = Require("not to have focus");
        if (FocusedIn(node) is { } focused)
            throw Fail("not to have focus", focused == node ? "it has focus" : NodeQuery.Describe(focused) + " inside it has focus", node);
        return this;
    }

    // ---- Text ----

    /// <summary>
    /// The text a user reads in the node is exactly <paramref name="text"/>: a text node's content, a text field's text,
    /// and for any other node the content of the text nodes inside it, in tree order, joined by a space.
    /// </summary>
    public Expectation HasText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Begin();
        string expected = "to have the text " + Quote(text);
        Node node = Require(expected);
        string actual = TextOf(node);
        if (actual != text)
            throw Fail(expected, "it has " + Quote(actual), node);
        return this;
    }

    /// <summary>The text a user reads in the node (as <see cref="HasText"/> reads it) contains <paramref name="text"/>.</summary>
    public Expectation ContainsText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Begin();
        string expected = "to contain the text " + Quote(text);
        Node node = Require(expected);
        string actual = TextOf(node);
        if (!actual.Contains(text, StringComparison.Ordinal))
            throw Fail(expected, "it has " + Quote(actual), node);
        return this;
    }

    // ---- What a control is set to ----

    /// <summary>
    /// The control's value, as it tells assistive technology, is <paramref name="value"/>: a text field's text, a combo
    /// box's chosen item, a date or time picker's date or time as it shows it.
    /// </summary>
    /// <exception cref="UITestException">The value differs, or the control keeps its value to itself (a password box).</exception>
    public Expectation HasValue(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Begin();
        string expected = "to have the value " + Quote(value);
        AccessibleElement element = RequireElement(expected, out Node node, static e => e.Value is not null || e.Role == SemanticRole.PasswordInput);
        if (element.Role == SemanticRole.PasswordInput)
            throw Fail(expected, "it is a password box, which keeps its value to itself: read the field's text with HasText", node);
        if (element.Value != value)
            throw Fail(expected, element.Value is null ? "it is " + UITest.Article(element.Role) + " with no value" : "it has " + Quote(element.Value), node);
        return this;
    }

    /// <summary>
    /// The control's number, as it tells assistive technology, is <paramref name="value"/>, give or take
    /// <paramref name="tolerance"/>: a slider's, a number box's, a progress bar's.
    /// </summary>
    public Expectation HasValue(double value, double tolerance = 0)
    {
        Begin();
        string expected = "to have the number " + UITest.Format(value) + (tolerance > 0 ? " (give or take " + UITest.Format(tolerance) + ")" : "");
        AccessibleElement element = RequireElement(expected, out Node node, static e => !double.IsNaN(e.Number));
        if (double.IsNaN(element.Number))
            throw Fail(expected, "it is " + UITest.Article(element.Role) + " with no number", node);
        if (!(Math.Abs(element.Number - value) <= tolerance))
            throw Fail(expected, "it has " + UITest.Format(element.Number), node);
        return this;
    }

    /// <summary>The control is on: a checked check box, a switch that is on, a pressed toggle button, a chosen radio button.</summary>
    public Expectation IsChecked()
    {
        CheckToggled("to be on", wanted: 1);
        return this;
    }

    /// <summary>The control is off.</summary>
    public Expectation IsUnchecked()
    {
        CheckToggled("to be off", wanted: 0);
        return this;
    }

    /// <summary>The control is neither on nor off: a three-state check box in its third state.</summary>
    public Expectation IsIndeterminate()
    {
        CheckToggled("to be neither on nor off", wanted: 2);
        return this;
    }

    /// <summary>The item is the selected one of its set: a tab, a list item, a tree item, an option.</summary>
    public Expectation IsSelected()
    {
        CheckSelected(true);
        return this;
    }

    /// <summary>The item is not selected.</summary>
    public Expectation IsNotSelected()
    {
        CheckSelected(false);
        return this;
    }

    /// <summary>
    /// The one item chosen in the control is the one named <paramref name="option"/>: the radio button of a group, the
    /// segment of a segmented control, the tab of a tab view or selector bar, the item of a list. It reads whichever of
    /// "on" and "selected" the control's items report.
    /// </summary>
    /// <exception cref="UITestException">Another item, none or more than one is chosen, or the control has no items.</exception>
    public Expectation HasSelected(string option)
    {
        ArgumentNullException.ThrowIfNull(option);
        Begin();
        string expected = "to have " + Quote(option) + " chosen";
        AccessibleElement element = RequireElement(expected, out Node node, static e => UITest.ItemsOf(e).Count > 0);
        List<AccessibleElement> items = UITest.ItemsOf(element);
        if (items.Count == 0)
        {
            throw Fail(expected, "it is " + UITest.Article(element.Role) + " with no items that can be chosen"
                + (element.Value is not null ? " (a combo box's chosen item is its value: HasValue)" : ""), node);
        }

        var chosen = new List<AccessibleElement>();
        foreach (AccessibleElement item in items)
        {
            if (UITest.IsChosen(item))
                chosen.Add(item);
        }

        if (chosen.Count == 1 && chosen[0].Name == option)
            return this;
        string actual;
        if (chosen.Count == 0)
            actual = "none of its items is chosen";
        else if (chosen.Count == 1)
            actual = "it has " + Quote(chosen[0].Name ?? "") + " chosen";
        else
        {
            actual = chosen.Count.ToString(CultureInfo.InvariantCulture) + " items are chosen:";
            foreach (AccessibleElement item in chosen)
                actual += " " + Quote(item.Name ?? "");
        }

        if (!HasItemNamed(items, option))
            actual += ", and it has no item named " + Quote(option) + " (its items: " + Names(items) + ")";
        throw Fail(expected, actual, node);
    }

    /// <summary>The control is expanded: an expander, a tree item, a combo box whose list is open.</summary>
    public Expectation IsExpanded()
    {
        CheckExpanded(true);
        return this;
    }

    /// <summary>The control is collapsed.</summary>
    public Expectation IsCollapsed()
    {
        CheckExpanded(false);
        return this;
    }

    /// <summary>The control tells assistive technology its value is not valid (<c>Invalid</c> in its semantics).</summary>
    public Expectation IsInvalid()
    {
        Begin();
        AccessibleElement element = RequireElement("to be marked invalid", out Node node, static e => e.IsInvalid);
        if (!element.IsInvalid)
            throw Fail("to be marked invalid", "it is not", node);
        return this;
    }

    /// <summary>The control does not tell assistive technology its value is not valid.</summary>
    public Expectation IsValid()
    {
        Begin();
        AccessibleElement element = RequireElement("not to be marked invalid", out Node node, static e => e.IsInvalid);
        if (element.IsInvalid)
            throw Fail("not to be marked invalid", "it is", node);
        return this;
    }

    /// <summary>
    /// The text the node exposes (a text box's, an editor's <see cref="SemanticText"/>) has an annotation of
    /// <paramref name="kind"/> on exactly <paramref name="text"/>, in its exposed lines: a spelling error, a search
    /// match, a diagnostic.
    /// </summary>
    /// <param name="kind">The annotation's kind.</param>
    /// <param name="text">The text it is on.</param>
    /// <param name="note">Its note, or <see langword="null"/> for any or none.</param>
    public Expectation HasAnnotation(TextAnnotationKind kind, string text, string? note = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Begin();
        string expected = "to have " + UITest.Describe(kind) + " on " + Quote(text) + (note is null ? "" : " with the note " + Quote(note));
        AccessibleElement element = RequireElement(expected, out Node node, static e => e.TextAnnotations.Count > 0);
        foreach (TextAnnotation annotation in element.TextAnnotations)
        {
            if (annotation.Kind == kind && (note is null || annotation.Note == note) && element.AnnotatedText(annotation) == text)
                return this;
        }

        throw Fail(expected, UITest.DescribeAnnotations(element), node);
    }

    /// <summary>The text the node exposes has no annotation of <paramref name="kind"/> in its exposed lines.</summary>
    /// <param name="kind">The annotation's kind.</param>
    public Expectation HasNoAnnotation(TextAnnotationKind kind)
    {
        Begin();
        string expected = "to have no " + UITest.KindName(kind);
        AccessibleElement element = RequireElement(expected, out Node node, static e => e.TextAnnotations.Count > 0);
        foreach (TextAnnotation annotation in element.TextAnnotations)
        {
            if (annotation.Kind == kind)
                throw Fail(expected, UITest.DescribeAnnotations(element), node);
        }

        return this;
    }

    /// <summary>The name a screen reader says for the node is <paramref name="name"/>: its own, or its label's.</summary>
    public Expectation HasName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Begin();
        string expected = "to have the name " + Quote(name);
        AccessibleElement element = RequireElement(expected, out Node node);
        if (element.Name != name)
            throw Fail(expected, string.IsNullOrEmpty(element.Name) ? "it has no name" : "its name is " + Quote(element.Name), node);
        return this;
    }

    // ---- Colours ----

    /// <summary>
    /// The node's background (<see cref="Node.ResolvedColors"/>) is a theme token's colour in the theme of the window (or
    /// popup) the node is in, <see cref="UITest.Theme"/> for the window's own tree; a subtree's <c>.Theme(...)</c> is not
    /// applied to the token, so check such a subtree with <see cref="HasBackground(Color)"/>. The colour is the one the
    /// node settles on: let a transition run first (<see cref="UITest.RunAnimations"/>).
    /// </summary>
    public Expectation HasBackground(ColorToken token)
    {
        Begin();
        Node node = Require("to have a background");
        return CheckColor("background", node.ResolvedColors.Background, _ui.ThemeFor(node).Get(token), node, token: true);
    }

    /// <summary>The node's background (<see cref="Node.ResolvedColors"/>) is a colour.</summary>
    public Expectation HasBackground(Color color)
    {
        Begin();
        Node node = Require("to have a background");
        return CheckColor("background", node.ResolvedColors.Background, color, node, token: false);
    }

    /// <summary>The colour of the node's text and icons, its own or inherited, is a theme token's colour in the theme of the window (or popup) the node is in, as <see cref="HasBackground(ColorToken)"/> resolves it.</summary>
    public Expectation HasForeground(ColorToken token)
    {
        Begin();
        Node node = Require("to have a foreground");
        return CheckColor("foreground", node.ResolvedColors.Foreground, _ui.ThemeFor(node).Get(token), node, token: true);
    }

    /// <summary>The colour of the node's text and icons, its own or inherited, is a colour.</summary>
    public Expectation HasForeground(Color color)
    {
        Begin();
        Node node = Require("to have a foreground");
        return CheckColor("foreground", node.ResolvedColors.Foreground, color, node, token: false);
    }

    /// <summary>The main colour of the node's border (<see cref="Stroke.Main"/>) is a theme token's colour in the theme of the window (or popup) the node is in, as <see cref="HasBackground(ColorToken)"/> resolves it.</summary>
    public Expectation HasBorder(ColorToken token)
    {
        Begin();
        Node node = Require("to have a border");
        return CheckColor("border", node.ResolvedColors.Border.Main, _ui.ThemeFor(node).Get(token), node, token: true);
    }

    /// <summary>The main colour of the node's border (<see cref="Stroke.Main"/>) is a colour.</summary>
    public Expectation HasBorder(Color color)
    {
        Begin();
        Node node = Require("to have a border");
        return CheckColor("border", node.ResolvedColors.Border.Main, color, node, token: false);
    }

    // ---- Resolving and failing ----

    /// <summary>Runs the window until idle once, before a member reads it.</summary>
    private void Begin() => _ui.RunUntilIdle();

    /// <summary>
    /// The node now: the one with the test identifier, or the text node with the text (none is null; several fail), or the
    /// node given, if it is still in the window.
    /// </summary>
    private Node? Find()
    {
        if (_testId is not null)
            return _scope!.TryFindByTestId(_testId);
        if (_text is not null)
            return _scope!.TryFindByText(_text);
        return _node!.IsMounted && _ui.HostOf(_node) is not null ? _node : null;
    }

    private Node Require(string expected) => Find() ?? throw Fail(expected, NotFound(), null);

    /// <summary>Why there is no node, for a failure: for a text, the text nodes that contain it, if any.</summary>
    private string NotFound()
    {
        if (_testId is not null)
            return "there is no node with that test identifier";
        if (_text is null)
            return "it is not in the window";
        List<TextNode> near = _scope!.FindAllContainingText(_text);
        if (near.Count == 0)
            return "no text node has that text";
        var sb = new StringBuilder("no text node has exactly that text; ")
            .Append(near.Count.ToString(CultureInfo.InvariantCulture)).Append(near.Count == 1 ? " contains it: " : " contain it: ");
        int shown = Math.Min(near.Count, 3);
        for (int i = 0; i < shown; i++)
        {
            if (i > 0)
                sb.Append(", ");
            sb.Append(Quote(UITest.Shorten(near[i].Content, 60)));
        }

        if (near.Count > shown)
            sb.Append(" and ").Append((near.Count - shown).ToString(CultureInfo.InvariantCulture)).Append(" more");
        return sb.ToString();
    }

    /// <summary>The node's accessible element: its own, else its stand-in's; its stand-in's too when only that one says what <paramref name="says"/> asks.</summary>
    private AccessibleElement RequireElement(string expected, out Node node, Func<AccessibleElement, bool>? says = null)
    {
        node = Require(expected);
        AccessibleElement tree = _ui.ReadTree() ?? throw new UITestException(
            "Expected " + Subject + " " + expected + ", but the window has no semantic tree: what a control is set to is read from "
            + "the semantic tree, as a screen reader reads it, and the application does not keep accessibility (FujuAccessibility is false)."
            + "\nWhere: " + NodeQuery.DescribePath(node));
        return UITest.ElementOf(tree, node, says, out string? problem)
            ?? throw Fail(expected, problem!, node, tree);
    }

    /// <summary>The subject of a message: the test identifier, the text, or the node given.</summary>
    private string Subject => _testId is not null ? Quote(_testId) + Inside
        : _text is not null ? "the text " + Quote(_text) + Inside
        : NodeQuery.Describe(_node!);

    private string Inside => _scope!.Container is { } container ? " inside " + NodeQuery.Describe(container) : "";

    private UITestException Fail(string expected, string actual, Node? node) => Fail(expected, actual, node, _ui.ReadTree());

    /// <summary>A failure: what was expected and what is there instead, where the node is, and the window as assistive technology sees it.</summary>
    private UITestException Fail(string expected, string actual, Node? node, AccessibleElement? tree)
    {
        var sb = new StringBuilder("Expected ").Append(Subject).Append(' ').Append(expected).Append(", but ").Append(actual).Append('.');
        if (node is not null)
            sb.Append("\nWhere: ").Append(NodeQuery.DescribePath(node));
        if (tree is not null)
            sb.Append('\n').Append(UITest.DescribeTree(tree, node ?? _scope?.Container));
        return new UITestException(sb.ToString());
    }

    // ---- What the members read ----

    /// <summary>Why a node is not shown, or null when it is.</summary>
    private static string? WhyHidden(Node node)
    {
        if (!node.IsEffectivelyVisible)
        {
            Node hidden = Outermost(node, static n => !n.IsEffectivelyVisible);
            string what = hidden == node ? "it" : NodeQuery.Describe(hidden) + " around it";
            return hidden.IsExiting ? what + " is leaving" : what + " is hidden";
        }

        Rect bounds = node.BoundsInWindow;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return "it has no size (" + UITest.Describe(bounds) + ")";
        return null;
    }

    /// <summary>The outermost node, from a node up, of the run of nodes that satisfy a condition the node satisfies: the ancestor that disables or hides it.</summary>
    private static Node Outermost(Node node, Func<Node, bool> condition)
    {
        Node result = node;
        for (Node? n = node.Parent; n is not null && condition(n); n = n.Parent)
            result = n;
        return result;
    }

    /// <summary>The node, or the node inside it, that has focus.</summary>
    private static Node? FocusedIn(Node node)
    {
        if (node.IsFocused)
            return node;
        foreach (Node child in node.Children)
        {
            if (FocusedIn(child) is { } focused)
                return focused;
        }

        return null;
    }

    /// <summary>The text a user reads in a node: a text node's content, a text field's text, else theirs inside it, joined by a space.</summary>
    internal static string TextOf(Node node)
    {
        switch (node)
        {
            case TextNode text:
                return text.Content;
            case TextEditorNode editor:
                return editor.Text;
        }

        var sb = new StringBuilder();
        AppendText(node, node.IsEffectivelyVisible, sb);
        return sb.ToString();
    }

    private static void AppendText(Node node, bool shownOnly, StringBuilder sb)
    {
        foreach (Node child in node.Children)
        {
            if (shownOnly && !child.IsEffectivelyVisible)
                continue;
            string? text = child switch
            {
                TextNode t => t.Content,
                TextEditorNode e => e.Text,
                _ => null,
            };
            if (text is null)
            {
                AppendText(child, shownOnly, sb);
                continue;
            }

            if (text.Length == 0)
                continue;
            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(text);
        }
    }

    /// <summary>Checks on, off or mixed (1, 0, 2).</summary>
    private void CheckToggled(string expected, int wanted)
    {
        Begin();
        AccessibleElement element = RequireElement(expected, out Node node, UITest.SaysToggled);
        if (element.Toggled is null && !element.IsMixed)
            throw Fail(expected, "it is " + UITest.Article(element.Role) + ", which is neither on nor off", node);
        int state = element.IsMixed ? 2 : element.Toggled == true ? 1 : 0;
        if (state != wanted)
            throw Fail(expected, state switch { 1 => "it is on", 0 => "it is off", _ => "it is neither on nor off" }, node);
    }

    private void CheckSelected(bool wanted)
    {
        Begin();
        string expected = wanted ? "to be selected" : "not to be selected";
        AccessibleElement element = RequireElement(expected, out Node node, static e => e.Selected is not null);
        if (element.Selected is null)
        {
            throw Fail(expected, "it is " + UITest.Article(element.Role) + ", which is neither selected nor not"
                + (element.Toggled is not null ? " (it is on or off: IsChecked)" : ""), node);
        }

        if (element.Selected != wanted)
            throw Fail(expected, wanted ? "it is not" : "it is", node);
    }

    private void CheckExpanded(bool wanted)
    {
        Begin();
        string expected = wanted ? "to be expanded" : "to be collapsed";
        AccessibleElement element = RequireElement(expected, out Node node, UITest.SaysExpanded);
        if (element.Expanded is null)
            throw Fail(expected, "it is " + UITest.Article(element.Role) + ", which does not expand", node);
        if (element.Expanded != wanted)
            throw Fail(expected, wanted ? "it is collapsed" : "it is expanded", node);
    }

    private Expectation CheckColor(string what, Color actual, Color expected, Node node, bool token)
    {
        if (actual != expected)
        {
            string wanted = "to have the " + what + " " + UITest.Describe(expected) + (token ? " (the token's colour in " + _ui.ThemeName(node) + ")" : "");
            throw Fail(wanted, "it has " + UITest.Describe(actual), node);
        }

        return this;
    }

    private static bool HasItemNamed(List<AccessibleElement> items, string name)
    {
        foreach (AccessibleElement item in items)
        {
            if (item.Name == name)
                return true;
        }

        return false;
    }

    private static string Names(List<AccessibleElement> items)
    {
        var sb = new StringBuilder();
        foreach (AccessibleElement item in items)
        {
            if (sb.Length > 0)
                sb.Append(", ");
            sb.Append(Quote(item.Name ?? ""));
        }

        return sb.ToString();
    }

    private static string Quote(string text) => "\"" + text + "\"";
}
