using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("semantic-tree", "Semantic tree", PageGroup.Accessibility, Icon = nameof(FluentIcons.TextBulletListTree20Regular), Order = 1,
    Description = "The gallery's own window as assistive technologies see it: every element's role, name, value, states and bounds, read on demand with WindowHost.ReadAccessibility().",
    Keywords = "accessibility semantic tree inspector accesskit uia ax at-spi role name element inspect")]
public sealed partial class SemanticTreePage : Component
{
    protected override Node Build() => Column(
            Note("Reading the tree activates it: from then on the window keeps it current as if a screen reader were attached, which costs a little on every change. The tree is a snapshot; read it again after changing something."),
            Example<Inspector>("semantic-tree-inspector", "The inspector"))
        .Gap(16)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Inspector : Component
    {
        [State] public partial AccessibleElement? Root { get; set; }
        [State] public partial AccessibleElement? Selected { get; set; }
        [State] public partial string Filter { get; set; } = "";
        [State] public partial int Count { get; set; }

        protected override Node Build() => Column(
            Row(
                Button("Read the tree", () =>
                {
                    Root = AppWindow.Current.ReadAccessibility();
                    Count = Root?.DescendantsAndSelf().Count() ?? 0;
                    Selected = null;
                }).TestId("semantic-tree-read"),
                TextField(() => Filter, v => Filter = v).Placeholder("Filter by role or name").AccessibleName("Filter").Width(240).TestId("semantic-tree-filter"),
                Text(() => Root is null ? "Not read yet" : $"{Count} elements").Color(FluentColors.TextFillColorSecondary))
                .Gap(12)
                .AlignItems(Align.Center),
            Show(() => Root is not null && Filter.Length == 0,
                () => TreeView<AccessibleElement, ulong>(() => Root is { } root ? [root] : [], e => e.Id, e => e.Children, ElementRow, e => e.Children.Count > 0)
                    .Expanded(e => e.Parent is null || e.Parent.Parent is null, (_, _) => { })
                    .OnItemInvoked(e => Selected = e)
                    .Height(420)
                    .TestId("semantic-tree-tree")),
            Show(() => Root is not null && Filter.Length > 0,
                () => List(Matches, e => e.Id, e => ElementRow(e).Padding(8, 0)).Height(420).TestId("semantic-tree-matches")),
            Show(() => Selected is not null, () => Text(() => Selected is { } e ? Details(e) : "").Wrap().Selectable()
                .Font(GalleryTokens.Code).FontSize(12).Padding(12).Background(GalleryTokens.CodeBackground)
                .CornerRadius(FluentMetrics.ControlCornerRadius).TestId("semantic-tree-details")))
            .Gap(12)
            .AlignItems(Align.Stretch);

        private IEnumerable<AccessibleElement> Matches()
        {
            string filter = Filter;
            if (Root is not { } root)
                yield break;
            foreach (AccessibleElement e in root.DescendantsAndSelf())
            {
                if (RoleName(e.Role).Contains(filter, StringComparison.OrdinalIgnoreCase) || (e.Name?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false))
                    yield return e;
            }
        }

        private static Node ElementRow(AccessibleElement e) =>
            Text(
                Span(RoleName(e.Role)).SemiBold(),
                Span(e.Name is { Length: > 0 } name ? "  \"" + name + "\"" : ""),
                Span(States(e)).Color(FluentColors.TextFillColorSecondary))
            .MaxLines(1);

        private static string States(AccessibleElement e)
        {
            var sb = new StringBuilder();
            if (e.Value is { Length: > 0 } value)
                sb.Append("  value \"").Append(value).Append('"');
            if (e.Toggled is { } toggled)
                sb.Append(toggled ? "  checked" : "  unchecked");
            if (e.IsMixed)
                sb.Append("  mixed");
            if (e.Selected == true)
                sb.Append("  selected");
            if (e.Expanded is { } expanded)
                sb.Append(expanded ? "  expanded" : "  collapsed");
            if (e.IsDisabled)
                sb.Append("  disabled");
            if (e.Level > 0)
                sb.Append("  level ").Append(e.Level.ToString(CultureInfo.InvariantCulture));
            if (e.Live != LiveRegion.Off)
                sb.Append(e.Live == LiveRegion.Assertive ? "  live assertive" : "  live polite");
            return sb.ToString();
        }

        private static string Details(AccessibleElement e)
        {
            var sb = new StringBuilder();
            sb.Append("Role: ").Append(RoleName(e.Role)).Append('\n');
            sb.Append("Name: ").Append(e.Name ?? "(none)").Append('\n');
            if (e.Description is { } description)
                sb.Append("Description: ").Append(description).Append('\n');
            if (e.Value is { } value)
                sb.Append("Value: ").Append(value).Append('\n');
            if (!double.IsNaN(e.Number))
                sb.Append("Range: ").Append(e.Number.ToString(CultureInfo.InvariantCulture)).Append(" in ")
                  .Append(e.Minimum.ToString(CultureInfo.InvariantCulture)).Append(" to ").Append(e.Maximum.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (e.PositionInSet > 0)
                sb.Append("Position: ").Append(e.PositionInSet.ToString(CultureInfo.InvariantCulture)).Append(" of ").Append(e.SizeOfSet.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("States:").Append(States(e).Length == 0 ? " none" : States(e)).Append('\n');
            sb.Append("Actions: ").Append(Actions(e.Actions)).Append('\n');
            sb.Append("Bounds: ").Append(FormattableString.Invariant($"{e.Bounds.X:0.#}, {e.Bounds.Y:0.#}, {e.Bounds.Width:0.#} x {e.Bounds.Height:0.#}")).Append('\n');
            sb.Append("Children: ").Append(e.Children.Count.ToString(CultureInfo.InvariantCulture));
            if (e.TestId is { } id)
                sb.Append("\nTest id: ").Append(id);
            return sb.ToString();
        }

        private static string Actions(SemanticActions actions)
        {
            if (actions == SemanticActions.None)
                return "none";
            var sb = new StringBuilder();
            void Add(SemanticActions flag, string name)
            {
                if ((actions & flag) != 0)
                    sb.Append(sb.Length > 0 ? ", " : "").Append(name);
            }

            Add(SemanticActions.Click, "click");
            Add(SemanticActions.Focus, "focus");
            Add(SemanticActions.Expand, "expand");
            Add(SemanticActions.Collapse, "collapse");
            Add(SemanticActions.Increment, "increment");
            Add(SemanticActions.Decrement, "decrement");
            Add(SemanticActions.SetValue, "set value");
            Add(SemanticActions.CustomAction, "custom actions");
            Add(SemanticActions.ShowContextMenu, "context menu");
            Add(SemanticActions.ScrollIntoView, "scroll into view");
            Add(SemanticActions.SetTextSelection, "select text");
            return sb.Length == 0 ? "other" : sb.ToString();
        }

        /// <summary>A role's name as the inspectors write it. A switch, not the enum's own formatting, which would keep reflection.</summary>
        public static string RoleName(SemanticRole role) => role switch
        {
            SemanticRole.GenericContainer => "container",
            SemanticRole.Window => "window",
            SemanticRole.Group => "group",
            SemanticRole.Label => "label",
            SemanticRole.Heading => "heading",
            SemanticRole.Paragraph => "paragraph",
            SemanticRole.Image => "image",
            SemanticRole.Button => "button",
            SemanticRole.DefaultButton => "default button",
            SemanticRole.Link => "link",
            SemanticRole.CheckBox => "check box",
            SemanticRole.Switch => "switch",
            SemanticRole.RadioButton => "radio button",
            SemanticRole.RadioGroup => "radio group",
            SemanticRole.Slider => "slider",
            SemanticRole.SpinButton => "spin button",
            SemanticRole.ProgressIndicator => "progress",
            SemanticRole.Meter => "meter",
            SemanticRole.TextInput => "text field",
            SemanticRole.MultilineTextInput => "text area",
            SemanticRole.PasswordInput => "password field",
            SemanticRole.SearchInput => "search field",
            SemanticRole.NumberInput => "number field",
            SemanticRole.ComboBox => "combo box",
            SemanticRole.EditableComboBox => "editable combo box",
            SemanticRole.List => "list",
            SemanticRole.ListItem => "list item",
            SemanticRole.ListBox => "list box",
            SemanticRole.ListBoxOption => "option",
            SemanticRole.Table => "table",
            SemanticRole.Grid => "grid",
            SemanticRole.Row => "row",
            SemanticRole.Cell => "cell",
            SemanticRole.GridCell => "grid cell",
            SemanticRole.ColumnHeader => "column header",
            SemanticRole.RowHeader => "row header",
            SemanticRole.Tree => "tree",
            SemanticRole.TreeItem => "tree item",
            SemanticRole.TreeGrid => "tree grid",
            SemanticRole.TabList => "tab list",
            SemanticRole.Tab => "tab",
            SemanticRole.TabPanel => "tab panel",
            SemanticRole.Menu => "menu",
            SemanticRole.MenuBar => "menu bar",
            SemanticRole.MenuItem => "menu item",
            SemanticRole.MenuItemCheckBox => "check menu item",
            SemanticRole.MenuItemRadio => "radio menu item",
            SemanticRole.Toolbar => "toolbar",
            SemanticRole.Tooltip => "tooltip",
            SemanticRole.Dialog => "dialog",
            SemanticRole.AlertDialog => "alert dialog",
            SemanticRole.Alert => "alert",
            SemanticRole.Status => "status",
            SemanticRole.ScrollView => "scroll view",
            SemanticRole.ScrollBar => "scroll bar",
            SemanticRole.Splitter => "splitter",
            SemanticRole.Pane => "pane",
            SemanticRole.Document => "document",
            SemanticRole.Form => "form",
            SemanticRole.Navigation => "navigation",
            SemanticRole.Region => "region",
            SemanticRole.Main => "main",
            SemanticRole.Canvas => "canvas",
            SemanticRole.DisclosureTriangle => "disclosure",
            SemanticRole.TextRun => "text run",
            _ => "unknown",
        };
    }
}
