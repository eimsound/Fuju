using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>A form with every built-in control: what each exposes without a single accessibility modifier.</summary>
[TestClass]
public sealed class ControlSemanticsTests
{
    internal static Node Form(FormState s) =>
        ScrollView(Column(
            Text("Settings").Heading(1),
            Button("Save", () => s.Clicks++),
            AccentButton("Apply", () => s.Clicks++),
            SubtleButton("Reset", () => s.Clicks++),
            HyperlinkButton("Help", () => s.Clicks++),
            RepeatButton("More", () => s.Clicks++),
            ToggleButton("Bold", () => s.Bold, v => s.Bold = v),
            SubtleIconButton(Glyphs.Close, "Close panel", () => s.Clicks++),
            ToggleIconButton(Glyphs.Search, "Match case", () => s.Bold, v => s.Bold = v),
            CheckBox("Agree", () => s.Agree, v => s.Agree = v),
            CheckBox("Some", () => s.Some, v => s.Some = v),
            RadioButtons(() => s.Choice, i => s.Choice = i, "Small", "Large"),
            ToggleSwitch("Wi-Fi", () => s.WiFi, v => s.WiFi = v),
            Slider(() => s.Volume, v => s.Volume = v, 0, 100),
            ProgressBar(() => s.Volume),
            ProgressBar(),
            ProgressRing(),
            Separator(),
            TextField(() => s.Name, v => s.Name = v).Placeholder("Name"),
            TextArea(() => s.Notes, v => s.Notes = v),
            PasswordBox(() => s.Password, v => s.Password = v),
            Text("Copy me").Selectable(),
            Text(Span("Read the "), Hyperlink("terms", () => s.Clicks++)),
            Expander("Details", () => Text("Inside"), () => s.Expanded, v => s.Expanded = v),
            TabView(TabViewItem("General", () => Text("General page")), TabViewItem("Advanced", () => Text("Advanced page"), onClose: () => { })),
            SplitPanel(Text("Left"), Text("Right")).Height(60))).Height(2000);

    internal sealed class FormState : Observable
    {
        public int Clicks { get => Get(ref field); set => Set(ref field, value); }
        public bool Bold { get => Get(ref field); set => Set(ref field, value); }
        public bool Agree { get => Get(ref field); set => Set(ref field, value); }
        public bool? Some { get => Get(ref field); set => Set(ref field, value); }
        public int Choice { get => Get(ref field); set => Set(ref field, value); }
        public bool WiFi { get => Get(ref field); set => Set(ref field, value); }
        public double Volume { get => Get(ref field); set => Set(ref field, value); }
        public string Name { get => Get(ref field); set => Set(ref field, value); } = "";
        public string Notes { get => Get(ref field); set => Set(ref field, value); } = "";
        public string Password { get => Get(ref field); set => Set(ref field, value); } = "";
        public bool Expanded { get => Get(ref field); set => Set(ref field, value); }
    }

    /// <summary>Delivers frames for a while: the indeterminate progress bar and ring animate forever.</summary>
    private static void Frames(Harness h)
    {
        for (int i = 0; i < 40; i++)
        {
            for (int w = 0; w < h.Platform.Windows.Count; w++)
                h.Platform.Windows[w].Frame();
            h.Platform.DrainPosted();
        }
    }

    [TestMethod]
    public void EveryBuiltInControlIsExposedWithItsRoleNameAndState()
    {
        var s = new FormState { Volume = 40, Some = null };
        using var h = Harness.Open(() => Form(s), 600, 2400, 1, 8192, settle: false);
        Frames(h);
        SemanticTree tree = h.Host.Semantics!;
        tree.Activate();
        Frames(h);
        string dump = Dump(tree);
        CheckConsistent(tree);

        Assert.AreEqual(1, FindElement(tree, SemanticRole.Heading, "Settings").Properties.Level);
        foreach (string name in new[] { "Save", "Apply", "Reset", "More" })
            _ = FindElement(tree, SemanticRole.Button, name);
        _ = FindElement(tree, SemanticRole.Link, "Help");
        _ = FindElement(tree, SemanticRole.Link, "terms");
        Assert.AreEqual(SemanticProperties.False, FindElement(tree, SemanticRole.Button, "Bold").Properties.Toggled);
        SemanticRecord close = FindElement(tree, SemanticRole.Button, "Close panel");
        Assert.AreEqual(SemanticProperties.Unset, close.Properties.Toggled);
        Assert.IsGreaterThan(0f, close.Width);
        Assert.AreEqual(close.Width, close.Height, "An icon button is a square around its icon.");
        Assert.AreEqual(SemanticProperties.False, FindElement(tree, SemanticRole.Button, "Match case").Properties.Toggled);
        Assert.AreEqual(SemanticProperties.False, FindElement(tree, SemanticRole.CheckBox, "Agree").Properties.Toggled);
        Assert.AreEqual(SemanticProperties.Mixed, FindElement(tree, SemanticRole.CheckBox, "Some").Properties.Toggled);
        SemanticRecord group = FindElement(tree, SemanticRole.RadioGroup);
        Assert.AreEqual(2, group.ChildCount);
        Assert.AreEqual(SemanticProperties.True, FindElement(tree, SemanticRole.RadioButton, "Small").Properties.Toggled);
        SemanticRecord wifi = FindElement(tree, SemanticRole.Switch, "Wi-Fi");
        Assert.AreEqual("toggle switch", wifi.Properties.RoleDescription);
        Assert.AreEqual(40.0, FindElement(tree, SemanticRole.Slider).Properties.Number);
        Assert.AreEqual(40.0, FindElement(tree, SemanticRole.ProgressIndicator).Properties.Number);
        _ = FindElement(tree, SemanticRole.Splitter);
        Assert.AreEqual("Name", FindElement(tree, SemanticRole.TextInput).Properties.Placeholder);
        _ = FindElement(tree, SemanticRole.MultilineTextInput);
        _ = FindElement(tree, SemanticRole.PasswordInput);
        SemanticRecord details = FindElement(tree, SemanticRole.Button, "Details");
        Assert.AreEqual(SemanticProperties.False, details.Properties.Expanded);
        Assert.AreEqual(SemanticProperties.Unset, details.Properties.Toggled);
        SemanticRecord strip = FindElement(tree, SemanticRole.TabList);
        Assert.AreEqual(SemanticProperties.True, FindElement(tree, SemanticRole.Tab, "General").Properties.Selected);
        _ = FindElement(tree, SemanticRole.Button, "Close Tab");
        _ = FindElement(tree, SemanticRole.TabPanel);
        Assert.IsGreaterThanOrEqualTo(2, strip.ChildCount);
        Assert.IsFalse(dump.Contains("'On'", StringComparison.Ordinal) || dump.Contains("'Off'", StringComparison.Ordinal), "The switch's state text is not its name.");

        // Expanding through the accessibility action shows the content.
        tree.Perform(details.Id, new SemanticActionRequest(SemanticAction.Expand));
        Frames(h);
        Assert.IsTrue(s.Expanded);
        Assert.AreEqual(SemanticProperties.True, details.Properties.Expanded);
        StringAssert.Contains(Dump(tree), "Inside");

        // Selecting the other tab.
        tree.Perform(FindElement(tree, SemanticRole.Tab, "Advanced").Id, new SemanticActionRequest(SemanticAction.Click));
        Frames(h);
        Assert.AreEqual(SemanticProperties.True, FindElement(tree, SemanticRole.Tab, "Advanced").Properties.Selected);
        StringAssert.Contains(Dump(tree), "Advanced page");
        CheckConsistent(tree);
    }

    [TestMethod]
    public void AToggleSwitchIsNamedByItsHeaderOrItsNodeAndNotByItsState()
    {
        var wifi = new Signal<bool>(false);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            ToggleSwitch(() => wifi.Value, v => wifi.Value = v).AccessibleName("Wi-Fi").TestId("wifi"),
            ToggleSwitch("Dark preview", () => wifi.Value, v => wifi.Value = v, onContent: "Dark", offContent: "Light").TestId("dark")), new Size(400, 300));

        foreach (bool on in new[] { false, true })
        {
            wifi.Value = on;
            ui.RunUntilIdle();
            AccessibleElement named = ui.FindAccessible(SemanticRole.Switch, "Wi-Fi");
            Assert.AreEqual(on, named.Toggled);
            Assert.AreEqual(on ? "On" : "Off", named.StateDescription);
            AccessibleElement headed = ui.FindAccessible(SemanticRole.Switch, "Dark preview");
            Assert.AreEqual(on ? "Dark" : "Light", headed.StateDescription);
            Assert.HasCount(2, ui.Accessibility.DescendantsAndSelf().Where(e => e.Role == SemanticRole.Switch));
            // What the application put on the node it got (the name, the test identifier) is on the switch itself.
            Assert.AreEqual("wifi", named.TestId);
            Assert.AreEqual("dark", headed.TestId);
            Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Role != SemanticRole.Switch && (e.Name == "Wi-Fi" || e.TestId is not null)));
        }

        // Focus, which the switch's area takes, is reported on the switch, and a click on the switch toggles it.
        AccessibleElement wifiSwitch = ui.FindAccessible(SemanticRole.Switch, "Wi-Fi");
        Assert.IsTrue(ui.PerformAccessibilityAction(wifiSwitch, SemanticAction.Focus));
        Assert.AreEqual(wifiSwitch.Id, SemanticTree.ElementAt(ui.FocusedNode)!.Id);
        Assert.IsTrue(ui.PerformAccessibilityAction(wifiSwitch, SemanticAction.Click));
        Assert.IsFalse(wifi.Value);
    }

    [TestMethod]
    public void AFieldThatIsPartOfAControlIsNamedByTheControlWhenItHasNoNameOfItsOwn()
    {
        // A name or label given to a number box goes on the node the application got, a group around the field: the
        // field, which takes the focus and the typing, is named by it too. A name of the field's own wins, and a field
        // merely inside a named group is not named by it.
        static Fluent.NumberBoxNode Counter()
        {
            Fluent.NumberBoxNode box = Fluent.FluentUI.NumberBox(() => 1, _ => { }).AccessibleName("Counter");
            box.Field.AccessibleName("Count");
            return box;
        }

        Node label = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Fluent.FluentUI.NumberBox(() => 4, _ => { }).AccessibleName("Quantity").TestId("quantity"),
            label = Text("Price"),
            Fluent.FluentUI.NumberBox(() => 2, _ => { }).LabelledBy(label),
            Counter(),
            Column(TextField("x").TestId("inner")).AccessibleName("Settings")), new Size(400, 400));

        string?[] names = [.. ui.Accessibility.DescendantsAndSelf().Where(e => e.Role == SemanticRole.SpinButton).Select(e => e.Name)];
        CollectionAssert.AreEqual(new[] { "Quantity", "Price", "Count" }, names);
        Assert.IsNull(ui.AccessibleElementOf(ui.FindByTestId("inner"))!.Name, "a field takes no name from a group it is in");
        Assert.AreEqual("Quantity", ui.AccessibleElementOf(ui.FindByTestId("quantity"))!.Name, "the number box keeps its name");

        // A name given later reaches the field too.
        ui.FindByTestId("quantity").AccessibleName("Amount");
        ui.RunUntilIdle();
        Assert.AreEqual("Amount", ui.Accessibility.DescendantsAndSelf().First(e => e.Role == SemanticRole.SpinButton).Name);
    }

    [TestMethod]
    public void AControlThatIsNoElementGivesItsTestIdentifierToTheElementThatStandsForIt()
    {
        // The node the application got is no element; the element that carries the control's state reports its test
        // identifier, and exactly one element does, also when the identifier changes or the control becomes an element.
        var expanded = new Signal<bool>(true);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            Fluent.FluentUI.NumberBox(() => 4, _ => { }).TestId("quantity"),
            Expander("Details", () => Text("Inside"), () => expanded.Value, v => expanded.Value = v).TestId("details"),
            TabView(TabViewItem("General", () => Text("General page")), TabViewItem("Advanced", () => Text("Advanced page"))).TestId("tabs")),
            new Size(500, 500));

        AccessibleElement Only(string id) => ui.Accessibility.DescendantsAndSelf().Single(e => e.TestId == id);
        Assert.AreEqual(SemanticRole.SpinButton, Only("quantity").Role);
        Assert.AreEqual(4, Only("quantity").Number);
        Assert.AreEqual(SemanticRole.Button, Only("details").Role);
        Assert.IsTrue(Only("details").Expanded);
        AccessibleElement tabs = Only("tabs");
        Assert.AreEqual(SemanticRole.TabList, tabs.Role);
        Assert.IsTrue(tabs.Children.Single(e => e.Name == "General").Selected);

        Node box = ui.FindByTestId("quantity");
        box.TestId("amount");
        Assert.AreEqual(SemanticRole.SpinButton, Only("amount").Role);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.TestId == "quantity"));
        box.AccessibleName("Amount");
        Assert.AreEqual(SemanticRole.Group, Only("amount").Role, "a control that is an element keeps its identifier");
        box.AccessibleName((string?)null);
        Assert.AreEqual(SemanticRole.SpinButton, Only("amount").Role);
    }

    [TestMethod]
    public void AKeyedTabStripThatOverflowsNamesItsScrollButtons()
    {
        var tabs = new StateList<string>(["One", "Two", "Three", "Four", "Five", "Six"]);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            TabView(() => tabs, static s => s, static s => TabViewItem(s, () => Text(s)), () => "One", static _ => { })), new Size(320, 200));

        _ = ui.FindByRole(SemanticRole.Button, "Scroll tab list backward");
        _ = ui.FindByRole(SemanticRole.Button, "Scroll tab list forward");
        ui.Audit();
    }

    [TestMethod]
    public void KeyedTabsAreAListOfTabsBesideThePanelTheySelect()
    {
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            TabView(() => new[] { "One", "Two" }, static s => s, static s => TabViewItem(s, () => Text("Body " + s)), () => "Two", static _ => { }).TestId("tabs")),
            new Size(500, 200));

        AccessibleElement list = ui.Accessibility.DescendantsAndSelf().Single(e => e.TestId == "tabs");
        Assert.AreEqual(SemanticRole.TabList, list.Role);
        CollectionAssert.AreEqual(new[] { "One", "Two" }, list.Children.Select(e => e.Name).ToArray());
        Assert.IsTrue(list.Children.Last().Selected);
        AccessibleElement panel = ui.Accessibility.DescendantsAndSelf().Single(e => e.Role == SemanticRole.TabPanel);
        Assert.IsTrue(panel.DescendantsAndSelf().Any(e => e.Name == "Body Two" || e.Value == "Body Two"));
        Assert.IsFalse(list.DescendantsAndSelf().Contains(panel), "the content is no part of the list");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ATabViewsNameNamesItsListOfTabs(bool keyed)
    {
        var name = new Signal<string>("Open files");
        using var ui = Fuju.Testing.UITest.Mount(() => Column(keyed
            ? TabView(() => new[] { "One", "Two" }, static s => s, static s => TabViewItem(s, () => Text(s)), () => "Two", static _ => { }).AccessibleName(() => name.Value)
            : TabView(() => 0, static _ => { }, TabViewItem("One", () => Text("One"))).AccessibleName(() => name.Value)), new Size(500, 200));
        _ = ui.FindAccessible(SemanticRole.TabList, "Open files");
        name.Value = "Files";
        ui.RunUntilIdle();
        _ = ui.FindAccessible(SemanticRole.TabList, "Files");
    }

    [TestMethod]
    public void APagersPagesAreRadioButtonsCheckedForTheCurrentPage()
    {
        var page = new Signal<int>(2);
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            PagerControl(12, () => page.Value, i => page.Value = i, displayMode: PagerControlDisplayMode.ButtonPanel)), new Size(700, 120));

        AccessibleElement current = ui.FindAccessible(SemanticRole.RadioButton, "3");
        Assert.IsTrue(current.Toggled);
        Assert.IsNull(current.Selected);
        Assert.AreEqual(3, current.PositionInSet);
        Assert.AreEqual(12, current.SizeOfSet);
        Assert.AreEqual(SemanticRole.RadioGroup, current.Parent!.Role);
        Assert.IsFalse(ui.FindAccessible(SemanticRole.RadioButton, "1").Toggled);
    }

    [TestMethod]
    public void ACalendarIsAGridOfWeekRowsUnderAHeaderRowOfWeekdays()
    {
        var selected = new Signal<DateOnly?>(new DateOnly(2025, 3, 15));
        using (var ui = Fuju.Testing.UITest.Mount(
            () => Column(CalendarView(() => selected.Value, d => selected.Value = d)), new Size(400, 420)))
        {
            // March 2025 starts on a Saturday: the 15th is in the third week, on its last day.
            AccessibleElement day = ui.FindAccessible(SemanticRole.GridCell, "March 15, 2025");
            Assert.AreEqual(true, day.Selected);
            Assert.AreEqual(false, ui.FindAccessible(SemanticRole.GridCell, "March 14, 2025").Selected);
            SemanticProperties cell = day.Node!.SemanticRecord!.Properties;
            Assert.AreEqual(3, cell.RowIndex);
            Assert.AreEqual(6, cell.ColumnIndex);

            AccessibleElement week = day.Parent!;
            Assert.AreEqual(SemanticRole.Row, week.Role);
            Assert.AreEqual(3, week.Node!.SemanticRecord!.Properties.RowIndex);
            Assert.HasCount(7, week.Children);
            AccessibleElement grid = week.Parent!;
            Assert.AreEqual(SemanticRole.Grid, grid.Role);
            Assert.AreEqual(7, grid.Node!.SemanticRecord!.Properties.RowCount);
            Assert.IsTrue(grid.Children.All(r => r.Role == SemanticRole.Row));

            AccessibleElement header = grid.Children[0];
            Assert.AreEqual(0, header.Node!.SemanticRecord!.Properties.RowIndex);
            CollectionAssert.AreEqual(
                new[] { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" },
                header.Children.Select(h => h.Role == SemanticRole.ColumnHeader ? h.Name : null).ToArray());
        }
    }

    [TestMethod]
    public void TodayInACalendarAndTheLastItemOfABreadcrumbAreCurrent()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        using (var ui = Fuju.Testing.UITest.Mount(() => Column(CalendarView(() => null, _ => { })), new Size(400, 420)))
        {
            // The month on show is this one: today is the one current day, and the others are not current.
            AccessibleElement[] current = [.. Cells(ui.Accessibility).Where(e => e.Current is not null)];
            Assert.HasCount(1, current);
            Assert.AreEqual(SemanticCurrent.Date, current[0].Current);
            StringAssert.Contains(current[0].Name, today.Year.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.IsGreaterThan(27, Cells(ui.Accessibility).Count(e => e.Role == SemanticRole.GridCell && e.Current is null));
        }

        using (var ui = Fuju.Testing.UITest.Mount(
            () => Column(BreadcrumbBar(() => new[] { "Home", "Documents", "Report" }, s => s, (_, _) => { })), new Size(600, 100)))
        {
            AccessibleElement page = Cells(ui.Accessibility).Single(e => e.Role == SemanticRole.Label && e.Value == "Report");
            Assert.AreEqual(SemanticCurrent.Page, page.Current);
            Assert.IsNull(ui.FindAccessible(SemanticRole.Button, "Documents").Current);
        }

        static IEnumerable<AccessibleElement> Cells(AccessibleElement root) =>
            root.Children.SelectMany(Cells).Prepend(root);
    }

    [TestMethod]
    public void ACheckableSecondaryCommandIsAMenuItemCheckBox()
    {
        var bold = new Signal<bool>(true);
        Node anchor = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => Column(
            anchor = Button("Edit", () => { }).CommandBarFlyout(
                [AppBarButton("Copy", () => { })],
                [AppBarToggleButton("Bold", () => bold.Value, v => bold.Value = v)])), new Size(400, 400));
        ui.Click(anchor);

        AccessibleElement item = ui.FindAccessible(SemanticRole.MenuItemCheckBox, "Bold");
        Assert.AreEqual(true, item.Toggled);
    }

    [TestMethod]
    public void ASplitViewsPaneIsANavigationLandmarkExpandedWhileOpen()
    {
        var open = new Signal<bool>(true);
        using var ui = Fuju.Testing.UITest.Mount(() => SplitView(() => open.Value, v => open.Value = v,
            Button("Inbox", () => { }), Text("Content"), displayMode: SplitViewDisplayMode.CompactInline), new Size(600, 400));

        AccessibleElement pane = ui.FindAccessible(SemanticRole.Button, "Inbox").Parent!;
        Assert.AreEqual(SemanticRole.Navigation, pane.Role);
        Assert.AreEqual(true, pane.Expanded);

        open.Value = false;
        ui.RunUntilIdle();
        pane = ui.FindAccessible(SemanticRole.Button, "Inbox").Parent!;
        Assert.AreEqual(false, pane.Expanded);
    }
}
