using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// Mirrors a window's <see cref="AccessibilityTree"/> into a visually-hidden DOM tree inside the window's host element
/// so screen readers and browser accessibility tools can read and act on Fuju controls.
/// </summary>
/// <remarks>
/// Each element becomes the HTML element whose role (implicit, or an ARIA role HTML allows on it) supports the states
/// the element carries, and only states its role supports are written (WAI-ARIA 1.2's supported states and properties,
/// ARIA in HTML's allowed roles and attributes). The page (<c>fuju_web.lib.js</c>) keeps the DOM elements by element
/// identifier and moves the browser's focus to the mirror of the focused element.
/// </remarks>
internal sealed unsafe class WebAccessibility : IPlatformAccessibility
{
    private readonly WebWindow _window;
    private readonly AccessibilityTree _tree;
    private string _lastJson = "";
    private bool _disposed;
    private readonly bool _applePlatform;

    public WebAccessibility(WebWindow window, AccessibilityTree tree, bool applePlatform)
    {
        _applePlatform = applePlatform;
        _window = window;
        _tree = tree;
        _tree.RequestActivation();
    }

    public void TreeChanged()
    {
        if (_disposed || _window.IsClosed)
            return;

        AccessibleElement? root = _tree.ReadRoot();
        _tree.Acknowledge();
        if (root is null)
            return;

        string json = SerializeTree(root, _tree.FocusedElementId, _window.Id, _applePlatform);
        if (string.Equals(json, _lastJson, StringComparison.Ordinal))
            return;
        _lastJson = json;
        fixed (char* ptr = json)
            Browser.fuju_web_a11y_sync(_window.Id, ptr, json.Length);
    }

    internal void PerformAction(ulong elementId, int actionKind, ReadOnlySpan<char> payload)
    {
        if (_disposed || _window.IsClosed)
            return;

        if (TryReadActionMirrorId(elementId, out ulong owner, out int customAction))
        {
            // The button of a custom action, clicked.
            if (actionKind == 0)
                _tree.Perform(owner, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = customAction, Number = double.NaN });
            return;
        }

        SemanticActionRequest? request = actionKind switch
        {
            0 => new SemanticActionRequest(SemanticAction.Click) { Number = double.NaN },
            1 => new SemanticActionRequest(SemanticAction.Focus) { Number = double.NaN },
            2 => BuildSetValueRequest(payload),
            3 => new SemanticActionRequest(SemanticAction.Increment) { Number = double.NaN },
            4 => new SemanticActionRequest(SemanticAction.Decrement) { Number = double.NaN },
            5 => new SemanticActionRequest(SemanticAction.Expand) { Number = double.NaN },
            6 => new SemanticActionRequest(SemanticAction.Collapse) { Number = double.NaN },
            _ => null,
        };
        if (request is { } req)
            _tree.Perform(elementId, req);
    }

    private static SemanticActionRequest BuildSetValueRequest(ReadOnlySpan<char> payload)
    {
        string text = payload.ToString();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            return new SemanticActionRequest(SemanticAction.SetValue) { Text = text, Number = number };
        return new SemanticActionRequest(SemanticAction.SetValue) { Text = text, Number = double.NaN };
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (!_window.IsClosed)
            Browser.fuju_web_a11y_destroy(_window.Id);
    }

    // ---- Roles ----

    /// <summary>
    /// The HTML element, its ARIA role and its <c>type</c> for an element of a role, before the element's states and
    /// place are looked at (<see cref="SerializeTree"/> refines it: a toggled menu item, a selectable list item).
    /// <c>Role</c> is the role the element has, implicit or not; the page writes a <c>role</c> attribute only where the
    /// element's own differs (<see cref="ImplicitRole"/>).
    /// </summary>
    internal static (string Tag, string? Role, string? InputType) MapRole(SemanticRole role, int level = 0) => role switch
    {
        SemanticRole.Window => ("div", "region", null),
        SemanticRole.Group => ("div", "group", null),
        SemanticRole.GenericContainer => ("div", null, null),
        SemanticRole.Label => ("span", null, null),
        SemanticRole.Heading => level is >= 1 and <= 6 ? ("h" + level.ToString(CultureInfo.InvariantCulture), "heading", null) : ("div", "heading", null),
        SemanticRole.Paragraph => ("p", "paragraph", null),
        SemanticRole.Image or SemanticRole.Canvas => ("div", "img", null),
        SemanticRole.Button or SemanticRole.DefaultButton or SemanticRole.DisclosureTriangle => ("button", "button", null),
        SemanticRole.Link => ("a", "link", null),
        SemanticRole.CheckBox => ("input", "checkbox", "checkbox"),
        SemanticRole.Switch => ("button", "switch", null),
        SemanticRole.RadioButton => ("input", "radio", "radio"),
        SemanticRole.RadioGroup => ("div", "radiogroup", null),
        SemanticRole.Slider => ("input", "slider", "range"),
        // A text field holding a number: <input type=number> drops what is not a number and has no selection.
        SemanticRole.SpinButton or SemanticRole.NumberInput => ("input", "spinbutton", "text"),
        SemanticRole.ProgressIndicator => ("div", "progressbar", null),
        SemanticRole.Meter => ("div", "meter", null),
        SemanticRole.TextInput => ("input", "textbox", "text"),
        SemanticRole.MultilineTextInput => ("textarea", "textbox", null),
        SemanticRole.PasswordInput => ("input", "textbox", "password"),
        SemanticRole.SearchInput => ("input", "searchbox", "search"),
        SemanticRole.ComboBox => ("button", "combobox", null),
        SemanticRole.EditableComboBox => ("input", "combobox", "text"),
        SemanticRole.List => ("div", "list", null),
        SemanticRole.ListItem => ("div", "listitem", null),
        SemanticRole.ListBox => ("div", "listbox", null),
        SemanticRole.ListBoxOption => ("div", "option", null),
        SemanticRole.Table => ("div", "table", null),
        SemanticRole.Grid => ("div", "grid", null),
        SemanticRole.Row => ("div", "row", null),
        SemanticRole.Cell => ("div", "cell", null),
        SemanticRole.GridCell => ("div", "gridcell", null),
        SemanticRole.ColumnHeader => ("div", "columnheader", null),
        SemanticRole.RowHeader => ("div", "rowheader", null),
        SemanticRole.Tree => ("div", "tree", null),
        SemanticRole.TreeItem => ("div", "treeitem", null),
        SemanticRole.TreeGrid => ("div", "treegrid", null),
        SemanticRole.TabList => ("div", "tablist", null),
        SemanticRole.Tab => ("button", "tab", null),
        SemanticRole.TabPanel => ("div", "tabpanel", null),
        SemanticRole.Menu => ("div", "menu", null),
        SemanticRole.MenuBar => ("div", "menubar", null),
        SemanticRole.MenuItem => ("button", "menuitem", null),
        SemanticRole.MenuItemCheckBox => ("button", "menuitemcheckbox", null),
        SemanticRole.MenuItemRadio => ("button", "menuitemradio", null),
        SemanticRole.Toolbar => ("div", "toolbar", null),
        SemanticRole.Tooltip => ("div", "tooltip", null),
        SemanticRole.Dialog => ("div", "dialog", null),
        SemanticRole.AlertDialog => ("div", "alertdialog", null),
        SemanticRole.Alert => ("div", "alert", null),
        SemanticRole.Status => ("div", "status", null),
        SemanticRole.ScrollView or SemanticRole.Pane or SemanticRole.Region => ("div", "region", null),
        SemanticRole.ScrollBar => ("div", "scrollbar", null),
        SemanticRole.Splitter => ("div", "separator", null),
        SemanticRole.Document => ("div", "document", null),
        // <form> would submit (and reload the page) when a mirrored button or field inside it is used.
        SemanticRole.Form => ("div", "form", null),
        SemanticRole.Navigation => ("div", "navigation", null),
        SemanticRole.Main => ("div", "main", null),
        SemanticRole.Banner => ("div", "banner", null),
        SemanticRole.ContentInfo => ("div", "contentinfo", null),
        SemanticRole.Complementary => ("div", "complementary", null),
        SemanticRole.Search => ("div", "search", null),
        SemanticRole.Article => ("div", "article", null),
        SemanticRole.Feed => ("div", "feed", null),
        SemanticRole.Figure => ("div", "figure", null),
        SemanticRole.Caption => ("div", "caption", null),
        SemanticRole.Blockquote => ("div", "blockquote", null),
        SemanticRole.Code => ("span", "code", null),
        SemanticRole.Emphasis => ("span", "emphasis", null),
        SemanticRole.Strong => ("span", "strong", null),
        SemanticRole.Mark => ("span", "mark", null),
        SemanticRole.Deletion => ("span", "deletion", null),
        SemanticRole.Insertion => ("span", "insertion", null),
        SemanticRole.Suggestion => ("span", "suggestion", null),
        SemanticRole.Comment => ("div", "comment", null),
        SemanticRole.Note => ("div", "note", null),
        SemanticRole.Term => ("span", "term", null),
        SemanticRole.Definition => ("div", "definition", null),
        SemanticRole.Time => ("span", "time", null),
        SemanticRole.Math => ("div", "math", null),
        SemanticRole.RowGroup => ("div", "rowgroup", null),
        SemanticRole.Log => ("div", "log", null),
        SemanticRole.Timer => ("div", "timer", null),
        SemanticRole.Marquee => ("div", "marquee", null),
        SemanticRole.GraphicsDocument => ("div", "graphics-document", null),
        SemanticRole.GraphicsObject => ("div", "graphics-object", null),
        SemanticRole.GraphicsSymbol => ("div", "graphics-symbol", null),
        SemanticRole.Application => ("div", "application", null),
        // ARIA has no role for these; HTML-AAM exposes <video> and <audio> as groups, and a terminal is a document to read.
        SemanticRole.Terminal => ("div", "document", null),
        SemanticRole.TitleBar or SemanticRole.Video or SemanticRole.Audio => ("div", "group", null),
        _ => ("div", null, null),
    };

    /// <summary>The role an HTML element has without a <c>role</c> attribute (HTML-AAM), or null for a generic one.</summary>
    internal static string? ImplicitRole(string tag, string? inputType) => tag switch
    {
        "button" => "button",
        "textarea" => "textbox",
        "p" => "paragraph",
        "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => "heading",
        "input" => inputType switch
        {
            "checkbox" => "checkbox",
            "radio" => "radio",
            "range" => "slider",
            "search" => "searchbox",
            "text" or "password" => "textbox",
            _ => null,
        },
        _ => null,
    };

    // WAI-ARIA 1.2, each attribute's "Used in Roles" and "Inherits into Roles".
    private static bool SupportsChecked(string? role) => role is "checkbox" or "menuitemcheckbox" or "menuitemradio" or "option" or "radio" or "switch" or "treeitem";

    private static bool SupportsSelected(string? role) => role is "gridcell" or "option" or "row" or "tab" or "treeitem" or "columnheader" or "rowheader";

    private static bool SupportsExpanded(string? role) => role is "application" or "button" or "checkbox" or "combobox" or "gridcell" or "link" or "listbox" or
        "menuitem" or "row" or "rowheader" or "tab" or "treeitem" or "columnheader" or "menuitemcheckbox" or "menuitemradio" or "switch";

    private static bool SupportsLevel(string? role) => role is "heading" or "listitem" or "row" or "treeitem";

    private static bool SupportsPositionInSet(string? role) => role is "listitem" or "menuitem" or "menuitemcheckbox" or "menuitemradio" or "option" or "radio" or
        "row" or "tab" or "treeitem";

    private static bool IsRange(string? role) => role is "meter" or "progressbar" or "scrollbar" or "separator" or "slider" or "spinbutton";

    private static bool SupportsReadOnly(string? role) => role is "checkbox" or "combobox" or "grid" or "gridcell" or "listbox" or "radiogroup" or "slider" or
        "spinbutton" or "textbox" or "searchbox" or "columnheader" or "rowheader" or "menuitemcheckbox" or "menuitemradio" or "switch" or "treegrid";

    private static bool SupportsRequired(string? role) => role is "checkbox" or "combobox" or "gridcell" or "listbox" or "radiogroup" or "spinbutton" or
        "textbox" or "tree" or "searchbox" or "columnheader" or "rowheader" or "switch" or "treegrid";

    private static bool SupportsInvalid(string? role) => SupportsRequired(role) || role is "application" or "slider";

    private static bool SupportsDisabled(string? role) => role is "application" or "button" or "gridcell" or "group" or "link" or "menuitem" or
        "menuitemcheckbox" or "menuitemradio" or "scrollbar" or "separator" or "tab" or "checkbox" or "combobox" or "option" or "radio" or "slider" or
        "spinbutton" or "textbox" or "searchbox" or "switch" or "grid" or "listbox" or "menu" or "menubar" or "radiogroup" or "tablist" or "tree" or
        "treegrid" or "row" or "toolbar" or "columnheader" or "rowheader" or "treeitem";

    // The roles that cannot be named (WAI-ARIA 1.2 and 1.3, "Name From: prohibited"): their text is their content.
    private static bool ProhibitsName(string? role) => role is null or "paragraph" or "caption" or "code" or "deletion" or "emphasis" or "insertion" or
        "mark" or "strong" or "suggestion";

    // The roles whose name comes from their content (WAI-ARIA 1.2, "Name From: contents").
    private static bool NamedByContent(string? role) => role is "button" or "cell" or "checkbox" or "columnheader" or "gridcell" or "heading" or "link" or
        "menuitem" or "menuitemcheckbox" or "menuitemradio" or "option" or "radio" or "row" or "rowheader" or "switch" or "tab" or "term" or "tooltip" or
        "treeitem";

    // The roles whose descendants are presentational ("Children Presentational: True"): a control inside one is lost.
    private static bool ChildrenPresentational(string? role) => role is "button" or "checkbox" or "img" or "menuitemcheckbox" or "menuitemradio" or
        "meter" or "option" or "progressbar" or "radio" or "scrollbar" or "separator" or "slider" or "switch" or "tab";

    private const SemanticActions Operable = SemanticActions.Click | SemanticActions.Focus | SemanticActions.SetValue | SemanticActions.Increment |
        SemanticActions.Decrement | SemanticActions.Expand | SemanticActions.Collapse;

    // ---- The mirror ----

    /// <summary>An element as the mirror writes it: its element, the HTML element and role chosen, and what is inside it.</summary>
    private sealed class Mirror(AccessibleElement element)
    {
        public readonly AccessibleElement Element = element;
        public string Tag = "div";
        public string? Role;
        public string? InputType;
        public readonly List<Mirror> Children = [];

        /// <summary>The elements written for those the element's relations name, each with its ARIA attribute, in order.</summary>
        public List<(string Attribute, Mirror Target)>? Relations;

        /// <summary>Whether another element names this one (aria-controls, aria-labelledby, aria-actions), so that it is written with an id.</summary>
        public bool Referenced;

        /// <summary>For the button written for one of the element's custom actions, the action; otherwise null.</summary>
        public SemanticCustomAction? Action;

        /// <summary>
        /// For what is written for the annotations of the element's text: 0 for their list, the place of one (from 1) for
        /// its item; otherwise -1.
        /// </summary>
        public int Annotation = -1;

        /// <summary>For an annotation's item, what it says.</summary>
        public string? Text;

        /// <summary>The list of the element's annotations, when its text has some.</summary>
        public Mirror? Annotations;

        /// <summary>Whether it is written for a part of the element (a custom action, its annotations), not for the element itself.</summary>
        public bool IsPart => Action is not null || Annotation >= 0;

        public bool IsTextField => Tag == "textarea" || (Tag == "input" && InputType is "text" or "search" or "password");
    }

    /// <summary>Serializes a semantic tree snapshot into compact JSON for DOM mirror reconciliation.</summary>
    internal static string SerializeTree(AccessibleElement root, ulong focusedElementId, int windowId = 0, bool applePlatform = false)
    {
        t_applePlatform = applePlatform;
        AccessibleElement? announcement = null;
        Mirror mirror = Collect(root, focusedElementId, ref announcement);
        Place(mirror);
        Relate(mirror);
        var buffer = new ArrayBufferWriter<byte>(1024);
        using var writer = new Utf8JsonWriter(buffer);
        Write(writer, mirror, null, focusedElementId, announcement, windowId);
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    // Whether the tree being written is for a page on an Apple system, where the primary modifier is Command.
    [ThreadStatic] private static bool t_applePlatform;

    /// <summary>
    /// A keyboard shortcut's text ("Ctrl+S") as aria-keyshortcuts writes it ("Control+S"; "Meta+S" on an Apple system,
    /// where Ctrl stands for the primary modifier, Command): modifiers, then one key by its name as a key event gives
    /// it. Null for a text that is not modifiers and a key joined by "+".
    /// </summary>
    /// <remarks>
    /// The text is read as the system menus read an accelerator: <c>Ctrl</c> the primary modifier; <c>Cmd</c>,
    /// <c>Command</c>, <c>Meta</c> or <c>⌘</c>; <c>Control</c> or <c>⌃</c>; <c>Alt</c>, <c>Option</c>, <c>Opt</c> or
    /// <c>⌥</c>; <c>Shift</c> or <c>⇧</c> (the symbols also directly before the key); then one character or a key's
    /// name. <c>Delete</c> is the key that deletes backwards on an Apple system and forwards elsewhere; <c>Del</c>
    /// deletes forwards.
    /// </remarks>
    internal static string? AriaKeyShortcuts(string? shortcut, bool applePlatform)
    {
        if (string.IsNullOrWhiteSpace(shortcut))
            return null;
        const int Control = 1, Alt = 2, Shift = 4, Meta = 8;
        int modifiers = 0;
        ReadOnlySpan<char> rest = shortcut.AsSpan().Trim();
        while (true)
        {
            int plus = rest.Length > 1 ? rest[..^1].IndexOf('+') : -1; // a final '+' is the key itself
            if (plus < 0)
                break;
            int modifier = Modifier(rest[..plus].Trim());
            if (modifier == 0)
                return null;
            modifiers |= modifier;
            rest = rest[(plus + 1)..].Trim();
        }

        while (rest.Length > 1 && Modifier(rest[..1]) is var symbol && symbol != 0)
        {
            modifiers |= symbol;
            rest = rest[1..];
        }

        if (Key(rest) is not { } key)
            return null;
        return ((modifiers & Control) != 0 ? "Control+" : "") + ((modifiers & Alt) != 0 ? "Alt+" : "") + ((modifiers & Shift) != 0 ? "Shift+" : "") +
            ((modifiers & Meta) != 0 ? "Meta+" : "") + key;

        int Modifier(ReadOnlySpan<char> name) =>
            Named(name, "Ctrl") ? (applePlatform ? Meta : Control)
            : Named(name, "Cmd") || Named(name, "Command") || Named(name, "Meta") || name.SequenceEqual("⌘") ? Meta
            : Named(name, "Control") || name.SequenceEqual("⌃") ? Control
            : Named(name, "Alt") || Named(name, "Option") || Named(name, "Opt") || name.SequenceEqual("⌥") ? Alt
            : Named(name, "Shift") || name.SequenceEqual("⇧") ? Shift
            : 0;

        string? Key(ReadOnlySpan<char> name)
        {
            if (name.Length == 1)
            {
                return name[0] switch
                {
                    '↑' => "ArrowUp",
                    '↓' => "ArrowDown",
                    '←' => "ArrowLeft",
                    '→' => "ArrowRight",
                    '+' => "Plus",
                    _ => char.IsControl(name[0]) || char.IsWhiteSpace(name[0]) ? null : char.ToUpperInvariant(name[0]).ToString(),
                };
            }

            if (name.Length is 2 or 3 && name[0] is 'F' or 'f' && char.IsAsciiDigit(name[1]) && (name.Length == 2 || char.IsAsciiDigit(name[2])))
            {
                int f = name.Length == 2 ? name[1] - '0' : ((name[1] - '0') * 10) + (name[2] - '0');
                if (f is >= 1 and <= 20)
                    return "F" + f.ToString(CultureInfo.InvariantCulture);
            }

            return Named(name, "Enter") || Named(name, "Return") ? "Enter"
                : Named(name, "Tab") ? "Tab"
                : Named(name, "Space") ? "Space"
                : Named(name, "Esc") || Named(name, "Escape") ? "Escape"
                : Named(name, "Backspace") ? "Backspace"
                : Named(name, "Delete") ? (applePlatform ? "Backspace" : "Delete")
                : Named(name, "Del") ? "Delete"
                : Named(name, "Insert") ? "Insert"
                : Named(name, "Home") ? "Home"
                : Named(name, "End") ? "End"
                : Named(name, "PageUp") ? "PageUp"
                : Named(name, "PageDown") ? "PageDown"
                : Named(name, "Up") ? "ArrowUp"
                : Named(name, "Down") ? "ArrowDown"
                : Named(name, "Left") ? "ArrowLeft"
                : Named(name, "Right") ? "ArrowRight"
                : null;
        }

        static bool Named(ReadOnlySpan<char> name, string expected) => name.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    // An element and the elements below it that are exposed: text runs, hidden elements (but the focused one and live
    // regions) and unnamed elements without a role or an action are left out, their children taking their place. The
    // window's announcement is written apart: a live region the page keeps (a new one is not announced).
    private static Mirror Collect(AccessibleElement element, ulong focusedElementId, ref AccessibleElement? announcement)
    {
        var mirror = new Mirror(element);
        (mirror.Tag, mirror.Role, mirror.InputType) = MapRole(element.Role, element.Level);
        if (element.Role == SemanticRole.MenuItem && (element.Toggled is not null || element.IsMixed))
            mirror.Role = "menuitemcheckbox"; // a menu item that is checked is a check box item
        else if (element.Role == SemanticRole.ListItem && element.Expanded is not null)
            mirror.Role = "treeitem"; // an item that expands is a tree's
        else if (element.Role == SemanticRole.ListItem && element.Selected is not null)
            mirror.Role = "option"; // an item that is selected is a list box's
        else if (element.Role == SemanticRole.GenericContainer && !string.IsNullOrEmpty(element.Name))
            mirror.Role = "group"; // a generic element cannot be named
        CollectChildren(mirror, element.Children, focusedElementId, ref announcement);
        // ARIA has no custom actions but aria-actions (WAI-ARIA 1.3), which names buttons: a button for each action, after
        // the element's content, so that a screen reader reaches it in browse mode as well.
        foreach (SemanticCustomAction action in element.CustomActions)
        {
            if (ActionMirrorId(element.Id, action.Id) != 0) // 0: an element or an action beyond the identifier's room
                mirror.Children.Add(new Mirror(element) { Tag = "button", Role = "button", Action = action, Referenced = true });
        }

        // A field's text is plain in the page, and nothing in ARIA marks a range of it: the annotations on its exposed
        // lines are a list after it, which it names as its details (aria-details).
        IReadOnlyList<TextAnnotation> annotations = element.TextAnnotations;
        if (annotations.Count > 0 && element.Id <= uint.MaxValue)
        {
            ControlStrings strings = StringsAt(element);
            var list = new Mirror(element) { Role = "list", Annotation = 0, Referenced = true };
            for (int i = 0; i < annotations.Count && i < MaxAnnotations; i++)
            {
                TextAnnotation annotation = annotations[i];
                string said = AnnotationLabel(strings, annotation.Kind) + ": " + element.AnnotatedText(annotation);
                if (!string.IsNullOrEmpty(annotation.Note))
                    said += " (" + annotation.Note + ")";
                list.Children.Add(new Mirror(element) { Role = "listitem", Annotation = i + 1, Text = said });
            }

            mirror.Children.Add(list);
            mirror.Annotations = list;
        }

        return mirror;
    }

    // As many annotations as a list is worth reading: those of the lines in view of a document full of errors.
    private const int MaxAnnotations = 200;

    private static ControlStrings StringsAt(AccessibleElement element) =>
        (element.Node ?? element.ItemOwner) is { IsMounted: true } node ? ControlStrings.At(node) : ControlStrings.Current;

    private static string AnnotationLabel(ControlStrings strings, TextAnnotationKind kind) => kind switch
    {
        TextAnnotationKind.SpellingError => strings.AnnotationSpellingError,
        TextAnnotationKind.GrammarError => strings.AnnotationGrammarError,
        TextAnnotationKind.SearchMatch => strings.AnnotationSearchMatch,
        TextAnnotationKind.Suggestion => strings.AnnotationSuggestion,
        TextAnnotationKind.Error => strings.AnnotationError,
        TextAnnotationKind.Warning => strings.AnnotationWarning,
        _ => strings.AnnotationInformation,
    };

    // The identifier the page knows the list of an element's annotations and its items by: the element's (below 2^32) in
    // the low half, the bit below a custom action's and the item's place (0 for the list) in the high half.
    private const ulong AnnotationBit = 1UL << 62;

    // The identifier the page knows a custom action's button by: the element's (below 2^32) in the low half, the high bit
    // and the action's identifier (31 bits, signed) in the high half; 0 for an action whose identifier does not fit.
    private const ulong ActionBit = 1UL << 63;

    internal static ulong ActionMirrorId(ulong element, int action) =>
        element <= uint.MaxValue && action is >= -(1 << 30) and < (1 << 30) ? ActionBit | ((ulong)((uint)action & 0x7FFF_FFFF) << 32) | element : 0;

    internal static bool TryReadActionMirrorId(ulong id, out ulong element, out int action)
    {
        element = id & uint.MaxValue;
        action = (int)((uint)(id >> 32) << 1) >> 1;
        return (id & ActionBit) != 0;
    }

    private static void CollectChildren(Mirror parent, IReadOnlyList<AccessibleElement> children, ulong focusedElementId, ref AccessibleElement? announcement)
    {
        for (int i = 0; i < children.Count; i++)
        {
            AccessibleElement child = children[i];
            if (child.Role == SemanticRole.TextRun)
                continue;
            if (child.Node is null && child.Role == SemanticRole.Status && child.Live != LiveRegion.Off)
            {
                announcement = child;
                continue;
            }
            if (child.IsHidden && child.Live == LiveRegion.Off && child.Id != focusedElementId)
                continue;
            if (child.Role == SemanticRole.None && string.IsNullOrEmpty(child.Name) && child.Actions == SemanticActions.None && child.Id != focusedElementId)
            {
                CollectChildren(parent, child.Children, focusedElementId, ref announcement);
                continue;
            }
            parent.Children.Add(Collect(child, focusedElementId, ref announcement));
        }
    }

    // Moves controls out of elements that cannot hold them (a field holds text only; what is inside a button or a role
    // with presentational children is not exposed; HTML allows no interactive content in <button> and <a>) to follow the
    // element, then gives containers of items the role their items need.
    private static void Place(Mirror mirror)
    {
        for (int i = 0; i < mirror.Children.Count; i++)
        {
            Mirror child = mirror.Children[i];
            Place(child);
            bool holdsNothing = child.Tag is "input" or "textarea";
            if (!holdsNothing && child.Tag is not ("button" or "a") && !ChildrenPresentational(child.Role))
                continue;
            var lifted = new List<Mirror>();
            Lift(child, holdsNothing, lifted);
            if (child.Role == "combobox")
                child.Children.Clear(); // a select-only combo box's content is its value, which it writes itself
            mirror.Children.InsertRange(i + 1, lifted);
            i += lifted.Count;
        }

        AdoptItems(mirror);
    }

    // What is lifted: every child of a field, and below any other element each control and each element with a role of
    // its own that holds one, whole. A popup's content is the child of the element that opened it (a menu of its
    // button), and a menu lifted item by item would leave its groups empty and its items outside it.
    private static void Lift(Mirror mirror, bool all, List<Mirror> lifted)
    {
        for (int i = 0; i < mirror.Children.Count; i++)
        {
            Mirror child = mirror.Children[i];
            if (all || child.Action is not null || (child.Element.Actions & Operable) != 0 || (child.Role is not null && HoldsControl(child)))
            {
                lifted.Add(child);
                mirror.Children.RemoveAt(i--);
            }
            else
            {
                Lift(child, false, lifted);
            }
        }
    }

    private static bool HoldsControl(Mirror mirror)
    {
        foreach (Mirror child in mirror.Children)
        {
            if (child.Action is not null || (child.Element.Actions & Operable) != 0 || HoldsControl(child))
                return true;
        }

        return false;
    }

    // ARIA's items need their container: an option a list box, a tree item a tree. A list of items that are selected
    // is a list box, one of items that expand a tree, and so is a container without a meaning of its own (a scroll
    // view, an unnamed group) that holds them; the other items of such a container take its items' role. A table
    // whose rows are selected is a grid, whose cells are grid cells.
    private static void AdoptItems(Mirror mirror)
    {
        bool adoptable = mirror.Element.Role is SemanticRole.List or SemanticRole.ListBox or SemanticRole.Tree or SemanticRole.ScrollView or SemanticRole.Pane ||
            (mirror.Element.Role is SemanticRole.GenericContainer or SemanticRole.Group or SemanticRole.Region && string.IsNullOrEmpty(mirror.Element.Name));
        if (adoptable)
        {
            bool tree = false, listBox = mirror.Element.Role == SemanticRole.ListBox, items = false;
            foreach (Mirror child in mirror.Children)
            {
                tree |= child.Role == "treeitem";
                listBox |= child.Role == "option";
                items |= child.Role is "treeitem" or "option" or "listitem";
            }

            string? container = mirror.Element.Role == SemanticRole.Tree || tree ? "tree" : listBox ? "listbox" : mirror.Element.Role == SemanticRole.List ? "list" : null;
            if (items && container is not null)
            {
                mirror.Role = container;
                string item = container switch { "tree" => "treeitem", "listbox" => "option", _ => "listitem" };
                foreach (Mirror child in mirror.Children)
                {
                    if (child.Role is "treeitem" or "option" or "listitem")
                        child.Role = item;
                }
            }
        }

        // A list whose items are inside a container of its own (a list view's scroll view) takes that container's role,
        // which becomes generic: the items are the list's.
        if (mirror.Element.Role is SemanticRole.List or SemanticRole.ListBox or SemanticRole.Tree)
        {
            foreach (Mirror child in mirror.Children)
            {
                if (child.Role is "list" or "listbox" or "tree" && !child.IsPart && child.Element.Role is not (SemanticRole.List or SemanticRole.ListBox or SemanticRole.Tree))
                {
                    if (child.Role == "tree" || (child.Role == "listbox" && mirror.Role != "tree") || mirror.Role is null)
                        mirror.Role = child.Role;
                    child.Role = null;
                }
            }
        }

        // A menu owns items, groups and separators only: the scroll view a drawn menu keeps its entries in is generic.
        if (mirror.Element.Role is SemanticRole.Menu or SemanticRole.MenuBar)
        {
            foreach (Mirror child in mirror.Children)
            {
                if (child.Element.Role == SemanticRole.ScrollView)
                    child.Role = null;
            }
        }

        if (mirror.Role == "table" && HasSelectedRow(mirror))
        {
            mirror.Role = "grid";
            MakeGridCells(mirror);
        }
        else if (mirror.Role is "grid" or "treegrid")
        {
            MakeGridCells(mirror);
        }
    }

    private static bool HasSelectedRow(Mirror mirror)
    {
        foreach (Mirror child in mirror.Children)
        {
            if (child.Role == "row" ? child.Element.Selected is not null : child.Role is null && HasSelectedRow(child))
                return true;
        }

        return false;
    }

    private static void MakeGridCells(Mirror mirror)
    {
        foreach (Mirror child in mirror.Children)
        {
            if (child.Role == "cell")
                child.Role = "gridcell";
            else if (child.Role is null or "row")
                MakeGridCells(child);
        }
    }

    // A relation names the element written for the one it names, or, where that one is not written (a container without
    // a meaning of its own, its children taking its place), the first element inside it that is.
    private static void Relate(Mirror root)
    {
        Dictionary<ulong, Mirror>? written = null;
        Relate(root, root, ref written);
    }

    private static void Relate(Mirror root, Mirror mirror, ref Dictionary<ulong, Mirror>? written)
    {
        if (!mirror.IsPart)
        {
            for (int kind = 0; kind <= (int)SemanticRelation.ActiveDescendant; kind++)
            {
                string? attribute = (SemanticRelation)kind switch
                {
                    SemanticRelation.LabelledBy => "aria-labelledby",
                    SemanticRelation.DescribedBy => "aria-describedby",
                    SemanticRelation.Controls => "aria-controls",
                    SemanticRelation.Details => "aria-details",
                    SemanticRelation.ErrorMessage => mirror.Element.IsInvalid ? "aria-errormessage" : null,
                    SemanticRelation.FlowsTo => "aria-flowto",
                    SemanticRelation.ActiveDescendant => "aria-activedescendant",
                    _ => null,
                };
                if (attribute is null)
                    continue;
                foreach (AccessibleElement related in mirror.Element.Related((SemanticRelation)kind))
                {
                    written ??= Index(root, new Dictionary<ulong, Mirror>());
                    if (FirstWritten(related, written) is not { } target || target == mirror)
                        continue;
                    (mirror.Relations ??= []).Add((attribute, target));
                    target.Referenced = true;
                }

                if ((SemanticRelation)kind == SemanticRelation.Details && mirror.Annotations is { } annotations)
                    (mirror.Relations ??= []).Add((attribute, annotations));
            }
        }

        foreach (Mirror child in mirror.Children)
            Relate(root, child, ref written);
    }

    private static Dictionary<ulong, Mirror> Index(Mirror mirror, Dictionary<ulong, Mirror> written)
    {
        if (!mirror.IsPart)
            written[mirror.Element.Id] = mirror;
        foreach (Mirror child in mirror.Children)
            Index(child, written);
        return written;
    }

    private static Mirror? FirstWritten(AccessibleElement element, Dictionary<ulong, Mirror> written)
    {
        if (written.TryGetValue(element.Id, out Mirror? mirror))
            return mirror;
        foreach (AccessibleElement child in element.Children)
        {
            if (FirstWritten(child, written) is { } inner)
                return inner;
        }

        return null;
    }

    // The id of an element another names: unique in the page, which may hold several windows' mirrors.
    private static string IdOf(Mirror mirror, int windowId) =>
        "fuju-a11y-" + windowId.ToString(CultureInfo.InvariantCulture) + "-" + MirrorId(mirror).ToString(CultureInfo.InvariantCulture);

    private static ulong MirrorId(Mirror mirror) =>
        mirror.Action is { } action ? ActionMirrorId(mirror.Element.Id, action.Id)
        : mirror.Annotation >= 0 ? AnnotationBit | ((ulong)mirror.Annotation << 32) | mirror.Element.Id
        : mirror.Element.Id;

    // ARIA counts rows and columns from 1.
    private static bool IsTableContainer(string? role) => role is "table" or "grid" or "treegrid";

    private static bool IsCell(string? role) => role is "cell" or "gridcell" or "columnheader" or "rowheader";

    // Bounds are relative to the parent's (the nearest element written), since the mirror nests each element inside its
    // parent's, positioned absolutely; the window's are relative to the content.
    private static void Write(Utf8JsonWriter writer, Mirror mirror, Mirror? parent, ulong focusedElementId, AccessibleElement? announcement, int windowId)
    {
        if (mirror.Action is { } customAction)
        {
            WriteAction(writer, mirror, customAction, parent, windowId);
            return;
        }

        if (mirror.Annotation >= 0)
        {
            WriteAnnotations(writer, mirror, parent, windowId);
            return;
        }

        AccessibleElement element = mirror.Element;
        string? role = mirror.Role;
        string tag = mirror.Tag;
        bool native = tag is "input" or "textarea";
        writer.WriteStartObject();
        writer.WriteNumber("lo", (uint)element.Id);
        writer.WriteNumber("hi", (uint)(element.Id >> 32));
        writer.WriteString("tag", tag);
        if (mirror.InputType is not null)
            writer.WriteString("type", mirror.InputType);

        writer.WriteStartObject("attrs");
        if (role != ImplicitRole(tag, mirror.InputType) && role is not null)
            writer.WriteString("role", role);
        if (!string.IsNullOrEmpty(element.TestId))
            writer.WriteString("data-testid", element.TestId);
        if (mirror.Referenced)
            writer.WriteString("id", IdOf(mirror, windowId));
        if (mirror.Relations is { } relations)
        {
            for (int i = 0; i < relations.Count; i++)
            {
                string attribute = relations[i].Attribute;
                if (i > 0 && relations[i - 1].Attribute == attribute)
                    continue; // written with the first of its kind
                var ids = new StringBuilder(IdOf(relations[i].Target, windowId));
                for (int j = i + 1; j < relations.Count && relations[j].Attribute == attribute; j++)
                {
                    if (attribute is "aria-errormessage" or "aria-activedescendant")
                        break; // one target
                    ids.Append(' ').Append(IdOf(relations[j].Target, windowId));
                }

                writer.WriteString(attribute, ids.ToString());
            }
        }

        if (element.CustomActions.Count > 0)
        {
            // The buttons Collect wrote for them, wherever Place put them.
            var ids = new StringBuilder();
            foreach (SemanticCustomAction action in element.CustomActions)
            {
                ulong id = ActionMirrorId(element.Id, action.Id);
                if (id != 0)
                    ids.Append(ids.Length == 0 ? "" : " ").Append("fuju-a11y-").Append(windowId.ToString(CultureInfo.InvariantCulture)).Append('-')
                        .Append(id.ToString(CultureInfo.InvariantCulture));
            }

            if (ids.Length > 0)
                writer.WriteString("aria-actions", ids.ToString());
        }

        // The name: the element's text where its role takes the name from its content (and nothing else is inside it)
        // or cannot be named (generic text, a paragraph), and a live region's (whose changes are announced from its
        // content); otherwise aria-label. A select-only combo box shows its value as its content.
        string? name = NullIfEmpty(element.Name);
        string? value = NullIfEmpty(element.Value);
        // A text an element exposes line by line without a value (an editor's SemanticText, of a document that may be
        // far larger than its lines in view): the field holds the lines exposed, and is read-only, since the page would
        // set the whole text to them.
        bool lineView = false;
        if (value is null && mirror.IsTextField && ExposedLines(element) is { } lines)
        {
            value = lines;
            lineView = true;
        }

        bool live = element.Live != LiveRegion.Off || role is "status" or "alert" or "log";
        string? text = null;
        if (ProhibitsName(role) || live)
            text = name ?? value;
        else if (role == "combobox" && !native)
        {
            text = value;
            WriteOptional(writer, "aria-label", name);
        }
        else if (NamedByContent(role) && !native && mirror.Children.Count == 0)
            text = name ?? value;
        else
        {
            WriteOptional(writer, "aria-label", name);
            if (name is null && !native && !IsRange(role))
                text = value;
        }

        // The state description of a range is its value's text; any other's is said with its description.
        string? description = NullIfEmpty(element.Description);
        string? stateDescription = NullIfEmpty(element.StateDescription);
        string? valueText = null;
        if (IsRange(role))
        {
            valueText = stateDescription;
            if (valueText is null && value is not null && !(double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && parsed == element.Number))
                valueText = value;
            if (role == "spinbutton" && native)
                valueText = stateDescription;
        }
        else if (stateDescription is not null && element.Toggled is null && !element.IsMixed)
        {
            // A state the role says itself (checked, pressed: a switch's "On") is not said twice.
            description = description is null ? stateDescription : stateDescription + ", " + description;
        }

        // A description that repeats the name is none already (SemanticTree.ExposedDescription); one that repeats the
        // value written as the element's content is not said twice either.
        if (description is not null && !string.Equals(description, text, StringComparison.Ordinal))
            writer.WriteString("aria-description", description);
        // The shortcut is said, not acted on: the application's own key handling runs it. No accesskey, which the browser
        // would act on itself, clicking the mirror.
        WriteOptional(writer, "aria-keyshortcuts", AriaKeyShortcuts(element.KeyboardShortcut, t_applePlatform));
        if (role is not null && !string.IsNullOrEmpty(element.RoleDescription))
            writer.WriteString("aria-roledescription", element.RoleDescription);
        // On every element that differs from the one around it, whose language it has otherwise, as anything in a page does.
        if (!string.Equals(element.Language, parent?.Element.Language, StringComparison.Ordinal))
            writer.WriteString("lang", element.Language ?? "");
        if (native && !string.IsNullOrEmpty(element.Placeholder))
            writer.WriteString("placeholder", element.Placeholder);

        if (element.IsDisabled && SupportsDisabled(role))
            writer.WriteString("aria-disabled", "true");
        bool textField = mirror.IsTextField;
        if (element.IsReadOnly || lineView)
        {
            if (textField)
                writer.WriteString("readonly", "");
            else if (SupportsReadOnly(role))
                writer.WriteString("aria-readonly", "true");
        }

        if (element.IsRequired)
        {
            if (native && mirror.InputType is not "range")
                writer.WriteString("required", "");
            else if (SupportsRequired(role))
                writer.WriteString("aria-required", "true");
        }

        if (element.IsInvalid && SupportsInvalid(role))
            writer.WriteString("aria-invalid", "true");

        // Checked: a native check box's and radio button's own state (the page sets checked and indeterminate); pressed
        // for a button; aria-checked where the role has it (a switch and a menu item radio are never mixed).
        bool nativeCheck = tag == "input" && mirror.InputType is "checkbox" or "radio";
        bool radio = role is "radio" or "menuitemradio";
        bool? isOn = element.Toggled ?? (radio ? element.Selected : null); // a radio button's selection is its checked state
        string? toggled = element.IsMixed ? "mixed" : isOn is bool on ? (on ? "true" : "false") : null;
        if (!nativeCheck)
        {
            if (role == "button")
                WriteOptional(writer, "aria-pressed", toggled);
            else if (SupportsChecked(role))
            {
                if (role is "switch" or "menuitemradio" && toggled == "mixed")
                    toggled = "false";
                if (role is "switch" or "menuitemcheckbox" or "menuitemradio")
                    toggled ??= "false"; // required
                WriteOptional(writer, "aria-checked", toggled);
            }
        }

        if (SupportsExpanded(role) && (element.Expanded is not null || role == "combobox"))
            writer.WriteString("aria-expanded", element.Expanded == true ? "true" : "false");
        if (element.Current is { } current)
        {
            writer.WriteString("aria-current", current switch
            {
                SemanticCurrent.Page => "page",
                SemanticCurrent.Step => "step",
                SemanticCurrent.Location => "location",
                SemanticCurrent.Date => "date",
                SemanticCurrent.Time => "time",
                _ => "true",
            });
        }

        if (element.Selected is bool selected && !radio)
        {
            if (SupportsSelected(role))
                writer.WriteString("aria-selected", selected ? "true" : "false");
            else if (selected && element.Current is null)
                writer.WriteString("aria-current", "true"); // the chosen one of a set, where the role has no selection
        }

        if (element.Sort is { } sort && role is "columnheader" or "rowheader")
            writer.WriteString("aria-sort", sort switch { SortDirection.Ascending => "ascending", SortDirection.Descending => "descending", _ => "other" });
        if (element.IsBusy)
            writer.WriteString("aria-busy", "true");
        if (element.IsModal && role is "dialog" or "alertdialog")
            writer.WriteString("aria-modal", "true");
        if (element.Orientation is { } orientation && role is "scrollbar" or "separator" or "slider" or "tablist" or "toolbar" or "listbox" or "menu" or
            "menubar" or "radiogroup" or "tree" or "treegrid")
            writer.WriteString("aria-orientation", orientation == Orientation.Vertical ? "vertical" : "horizontal");
        if (element.HasPopup is { } popup && role is "button" or "combobox" or "gridcell" or "link" or "menuitem" or "slider" or "tab" or "textbox" or "treeitem")
        {
            writer.WriteString("aria-haspopup", popup switch
            {
                PopupKind.ListBox => "listbox",
                PopupKind.Tree => "tree",
                PopupKind.Grid => "grid",
                PopupKind.Dialog => "dialog",
                _ => "menu",
            });
        }

        if (element.IsMultiselectable && role is "listbox" or "grid" or "tree" or "treegrid" or "tablist")
            writer.WriteString("aria-multiselectable", "true");
        if (IsTableContainer(role))
        {
            if (element.RowCount >= 0)
                writer.WriteString("aria-rowcount", element.RowCount.ToString(CultureInfo.InvariantCulture));
            if (element.ColumnCount >= 0)
                writer.WriteString("aria-colcount", element.ColumnCount.ToString(CultureInfo.InvariantCulture));
        }

        if (element.RowIndex >= 0 && (role == "row" || IsCell(role)))
            writer.WriteString("aria-rowindex", (element.RowIndex + 1).ToString(CultureInfo.InvariantCulture));
        if (element.ColumnIndex >= 0 && IsCell(role))
            writer.WriteString("aria-colindex", (element.ColumnIndex + 1).ToString(CultureInfo.InvariantCulture));
        if (element.RowSpan > 1 && IsCell(role))
            writer.WriteString("aria-rowspan", element.RowSpan.ToString(CultureInfo.InvariantCulture));
        if (element.ColumnSpan > 1 && IsCell(role))
            writer.WriteString("aria-colspan", element.ColumnSpan.ToString(CultureInfo.InvariantCulture));

        if (element.Live != LiveRegion.Off)
        {
            writer.WriteString("aria-live", element.Live == LiveRegion.Assertive ? "assertive" : "polite");
            if (element.IsLiveAtomic)
                writer.WriteString("aria-atomic", "true");
        }
        if (element.Level > 0 && SupportsLevel(role) && !(tag.Length == 2 && tag[0] == 'h'))
            writer.WriteString("aria-level", element.Level.ToString(CultureInfo.InvariantCulture));
        if (SupportsPositionInSet(role))
        {
            if (element.PositionInSet > 0)
                writer.WriteString("aria-posinset", element.PositionInSet.ToString(CultureInfo.InvariantCulture));
            if (element.SizeOfSet > 0)
                writer.WriteString("aria-setsize", element.SizeOfSet.ToString(CultureInfo.InvariantCulture));
        }

        // A range: a native slider's minimum and maximum are its attributes (and step="any", or it rounds to whole
        // numbers), its number its value; another range's are ARIA's.
        double number = element.Number, minimum = element.Minimum, maximum = element.Maximum;
        string? nativeValue = null;
        if (IsRange(role))
        {
            if (mirror.InputType == "range")
            {
                double min = double.IsFinite(minimum) ? minimum : Math.Min(0, double.IsFinite(number) ? number : 0);
                double max = double.IsFinite(maximum) ? maximum : Math.Max(100, double.IsFinite(number) ? number : 0);
                writer.WriteString("min", Format(min));
                writer.WriteString("max", Format(max));
                writer.WriteString("step", "any");
                if (double.IsFinite(number))
                    nativeValue = Format(number);
            }
            else
            {
                if (double.IsFinite(number))
                    writer.WriteString("aria-valuenow", Format(number));
                if (double.IsFinite(minimum))
                    writer.WriteString("aria-valuemin", Format(minimum));
                if (double.IsFinite(maximum))
                    writer.WriteString("aria-valuemax", Format(maximum));
            }

            WriteOptional(writer, "aria-valuetext", valueText);
        }

        writer.WriteEndObject();

        if (text is not null)
            writer.WriteString("text", text);
        if (textField)
            writer.WriteString("value", mirror.InputType == "password" ? "" : value ?? (role == "spinbutton" && double.IsFinite(number) ? Format(number) : ""));
        else if (nativeValue is not null)
            writer.WriteString("value", nativeValue);
        if (nativeCheck)
        {
            writer.WriteBoolean("checked", isOn == true);
            if (element.IsMixed && mirror.InputType == "checkbox")
                writer.WriteBoolean("indeterminate", true);
        }

        Rect bounds = element.Bounds;
        Rect origin = parent?.Element.Bounds ?? default;
        writer.WriteStartArray("bounds");
        writer.WriteNumberValue(Finite(Math.Round(bounds.X - origin.X, 1)));
        writer.WriteNumberValue(Finite(Math.Round(bounds.Y - origin.Y, 1)));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Width, 1))));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Height, 1))));
        writer.WriteEndArray();

        if (element.Id == focusedElementId)
            writer.WriteBoolean("focused", true);
        if ((element.Actions & SemanticActions.Click) != 0)
            writer.WriteBoolean("click", true);
        if ((element.Actions & SemanticActions.Focus) != 0)
            writer.WriteBoolean("focus", true);
        if ((element.Actions & SemanticActions.SetValue) != 0 && mirror.InputType == "range")
            writer.WriteBoolean("setValue", true);
        if (textField)
            writer.WriteBoolean("editable", true);

        if (parent is null && announcement is not null)
        {
            writer.WriteStartObject("announce");
            writer.WriteNumber("lo", (uint)announcement.Id);
            writer.WriteNumber("hi", (uint)(announcement.Id >> 32));
            writer.WriteString("live", announcement.Live == LiveRegion.Assertive ? "assertive" : "polite");
            writer.WriteString("text", announcement.Name ?? announcement.Value ?? "");
            if (announcement.Language is { } spoken)
                writer.WriteString("lang", spoken);
            writer.WriteEndObject();
        }

        if (mirror.Children.Count > 0)
        {
            writer.WriteStartArray("children");
            foreach (Mirror child in mirror.Children)
                Write(writer, child, mirror, focusedElementId, null, windowId);
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    // The button of a custom action: named by the action, placed over its element, clicked as the action.
    private static void WriteAction(Utf8JsonWriter writer, Mirror mirror, SemanticCustomAction action, Mirror? parent, int windowId)
    {
        ulong id = MirrorId(mirror);
        writer.WriteStartObject();
        writer.WriteNumber("lo", (uint)id);
        writer.WriteNumber("hi", (uint)(id >> 32));
        writer.WriteString("tag", "button");
        writer.WriteStartObject("attrs");
        writer.WriteString("id", IdOf(mirror, windowId));
        writer.WriteEndObject();
        writer.WriteString("text", action.Name);
        Rect bounds = mirror.Element.Bounds;
        Rect origin = parent?.Element.Bounds ?? default;
        writer.WriteStartArray("bounds");
        writer.WriteNumberValue(Finite(Math.Round(bounds.X - origin.X, 1)));
        writer.WriteNumberValue(Finite(Math.Round(bounds.Y - origin.Y, 1)));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Width, 1))));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Height, 1))));
        writer.WriteEndArray();
        writer.WriteBoolean("click", true);
        writer.WriteEndObject();
    }

    // The list of an element's annotations, placed over the element, or one of its items.
    private static void WriteAnnotations(Utf8JsonWriter writer, Mirror mirror, Mirror? parent, int windowId)
    {
        ulong id = MirrorId(mirror);
        writer.WriteStartObject();
        writer.WriteNumber("lo", (uint)id);
        writer.WriteNumber("hi", (uint)(id >> 32));
        writer.WriteString("tag", "div");
        writer.WriteStartObject("attrs");
        writer.WriteString("role", mirror.Role);
        if (mirror.Annotation == 0)
        {
            writer.WriteString("id", IdOf(mirror, windowId));
            writer.WriteString("aria-label", StringsAt(mirror.Element).TextAnnotations);
        }

        writer.WriteEndObject();
        if (mirror.Text is not null)
            writer.WriteString("text", mirror.Text);
        Rect bounds = mirror.Element.Bounds;
        Rect origin = parent?.Element.Bounds ?? default;
        writer.WriteStartArray("bounds");
        writer.WriteNumberValue(Finite(Math.Round(bounds.X - origin.X, 1)));
        writer.WriteNumberValue(Finite(Math.Round(bounds.Y - origin.Y, 1)));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Width, 1))));
        writer.WriteNumberValue(Finite(Math.Max(0, Math.Round(bounds.Height, 1))));
        writer.WriteEndArray();
        if (mirror.Children.Count > 0)
        {
            writer.WriteStartArray("children");
            foreach (Mirror child in mirror.Children)
                WriteAnnotations(writer, child, mirror, windowId);
            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    /// <summary>The text of an element's text runs, in order, or null if it has none.</summary>
    private static string? ExposedLines(AccessibleElement element)
    {
        StringBuilder? text = null;
        foreach (AccessibleElement child in element.Children)
        {
            if (child.Role == SemanticRole.TextRun)
                (text ??= new StringBuilder()).Append(child.Value);
        }

        return text?.ToString();
    }

    private static void WriteOptional(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is not null)
            writer.WriteString(name, value);
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    // A layout that gave an element no finite place (a list laid out in a row, infinitely wide) is written at 0: JSON
    // has no infinity, and the mirror must not fail with the application.
    private static double Finite(double value) => double.IsFinite(value) ? value : 0;

    private static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
