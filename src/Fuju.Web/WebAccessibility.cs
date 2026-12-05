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

    public WebAccessibility(WebWindow window, AccessibilityTree tree)
    {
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

        string json = SerializeTree(root, _tree.FocusedElementId, _window.Id);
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

    // The roles whose name comes from their content (WAI-ARIA 1.2, "Name From: contents").
    private static bool NamedByContent(string? role) => role is "button" or "cell" or "checkbox" or "columnheader" or "gridcell" or "heading" or "link" or
        "menuitem" or "menuitemcheckbox" or "menuitemradio" or "option" or "radio" or "row" or "rowheader" or "switch" or "tab" or "tooltip" or "treeitem";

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

        /// <summary>The element written for the one <see cref="AccessibleElement.Controls"/> names, or null.</summary>
        public Mirror? Controls;

        /// <summary>Whether another element names this one (aria-controls), so that it is written with an id.</summary>
        public bool Referenced;

        public bool IsTextField => Tag == "textarea" || (Tag == "input" && InputType is "text" or "search" or "password");
    }

    /// <summary>Serializes a semantic tree snapshot into compact JSON for DOM mirror reconciliation.</summary>
    internal static string SerializeTree(AccessibleElement root, ulong focusedElementId, int windowId = 0)
    {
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
        return mirror;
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
            if (all || (child.Element.Actions & Operable) != 0 || (child.Role is not null && HoldsControl(child)))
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
            if ((child.Element.Actions & Operable) != 0 || HoldsControl(child))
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
                if (child.Role is "list" or "listbox" or "tree" && child.Element.Role is not (SemanticRole.List or SemanticRole.ListBox or SemanticRole.Tree))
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
        if (mirror.Element.Controls is { } controlled)
        {
            written ??= Index(root, new Dictionary<ulong, Mirror>());
            if (FirstWritten(controlled, written) is { } target && target != mirror)
            {
                mirror.Controls = target;
                target.Referenced = true;
            }
        }

        foreach (Mirror child in mirror.Children)
            Relate(root, child, ref written);
    }

    private static Dictionary<ulong, Mirror> Index(Mirror mirror, Dictionary<ulong, Mirror> written)
    {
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
        "fuju-a11y-" + windowId.ToString(CultureInfo.InvariantCulture) + "-" + mirror.Element.Id.ToString(CultureInfo.InvariantCulture);

    // ARIA counts rows and columns from 1.
    private static bool IsTableContainer(string? role) => role is "table" or "grid" or "treegrid";

    private static bool IsCell(string? role) => role is "cell" or "gridcell" or "columnheader" or "rowheader";

    // Bounds are relative to the parent's (the nearest element written), since the mirror nests each element inside its
    // parent's, positioned absolutely; the window's are relative to the content.
    private static void Write(Utf8JsonWriter writer, Mirror mirror, Mirror? parent, ulong focusedElementId, AccessibleElement? announcement, int windowId)
    {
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
        if (mirror.Controls is { } controls)
            writer.WriteString("aria-controls", IdOf(controls, windowId));

        // The name: the element's text where its role takes the name from its content (and nothing else is inside it)
        // or cannot be named (generic text, a paragraph), and a live region's (whose changes are announced from its
        // content); otherwise aria-label. A select-only combo box shows its value as its content.
        string? name = NullIfEmpty(element.Name);
        string? value = NullIfEmpty(element.Value);
        bool live = element.Live != LiveRegion.Off || role is "status" or "alert";
        string? text = null;
        if (role is null or "paragraph" || live)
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
        if (role is not null && !string.IsNullOrEmpty(element.RoleDescription))
            writer.WriteString("aria-roledescription", element.RoleDescription);
        if (native && !string.IsNullOrEmpty(element.Placeholder))
            writer.WriteString("placeholder", element.Placeholder);

        if (element.IsDisabled && SupportsDisabled(role))
            writer.WriteString("aria-disabled", "true");
        bool textField = mirror.IsTextField;
        if (element.IsReadOnly)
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
        if (element.Selected is bool selected && !radio)
        {
            if (SupportsSelected(role))
                writer.WriteString("aria-selected", selected ? "true" : "false");
            else if (selected)
                writer.WriteString("aria-current", "true"); // the chosen one of a set, where the role has no selection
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

        if (element.Live != LiveRegion.Off)
            writer.WriteString("aria-live", element.Live == LiveRegion.Assertive ? "assertive" : "polite");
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
