using System.Globalization;
using System.Text.Json;
using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Web;

namespace Fuju.Web.Tests.Accessibility;

[TestClass]
public sealed class WebAccessibilityTests
{
    [TestMethod]
    public void SerializesWindowAccessibilitySnapshotToJsonWithFocusAndStates()
    {
        var platform = new StubPlatform();
        var app = new TestApp(() => UI.Column(
            UI.Text("Title Header").Heading(1),
            UI.Text("Submit").Clickable(() => { }).Role(SemanticRole.Button),
            UI.Text("Agree").Checkable(() => true, _ => { }).Role(SemanticRole.CheckBox)
        ));

        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Window!.Accessibility?.Tree.RequestActivation();
        platform.Window!.Events.OnFrame(TimeSpan.Zero);

        AccessibilityTree tree = platform.Window!.Accessibility?.Tree
            ?? throw new AssertFailedException("Expected window to connect accessibility.");
        AccessibleElement? root = tree.ReadRoot();
        Assert.IsNotNull(root);

        ulong buttonId = root!.DescendantsAndSelf().First(e => e.Role == SemanticRole.Button).Id;
        string json = WebAccessibility.SerializeTree(root, buttonId);

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement rootEl = doc.RootElement;
        Assert.AreEqual("region", Attr(rootEl, "role"));
        Assert.AreEqual("Accessible Demo", Attr(rootEl, "aria-label"));

        List<JsonElement> all = Collect(rootEl).ToList();
        Assert.IsTrue(all.Any(e => e.GetProperty("tag").GetString() == "h1" && e.GetProperty("text").GetString() == "Title Header"));
        Assert.IsTrue(all.Any(e =>
            e.GetProperty("tag").GetString() == "button" &&
            e.TryGetProperty("focused", out var f) && f.GetBoolean() &&
            e.TryGetProperty("click", out var c) && c.GetBoolean()));
        Assert.IsTrue(all.Any(e =>
            e.TryGetProperty("type", out var t) && t.GetString() == "checkbox" &&
            e.TryGetProperty("checked", out var c) && c.GetBoolean()));
    }

    [TestMethod]
    public void SerializesBoundsRelativeToTheParentElement()
    {
        // The mirror nests each element in its parent's, positioned absolutely: a child at the window's (40, 30) inside a
        // group at (24, 20) is written at (16, 10), or a screen reader would see it at (64, 50).
        var platform = new StubPlatform();
        var app = new TestApp(() => UI.Column(
                UI.Column(UI.Text("Inner").Clickable(() => { }).Role(SemanticRole.Button))
                    .Padding(start: 16, top: 10)
                    .Role(SemanticRole.Group)
                    .AccessibleName("Group"))
            .Padding(start: 24, top: 20));

        using AppSession session = App.Start(app, platform);
        session.OpenMainWindow();
        platform.Window!.Accessibility?.Tree.RequestActivation();
        platform.Window!.Events.OnFrame(TimeSpan.Zero);

        AccessibleElement root = platform.Window!.Accessibility!.Tree.ReadRoot()!;
        AccessibleElement group = root.DescendantsAndSelf().First(e => e.Role == SemanticRole.Group);
        AccessibleElement button = root.DescendantsAndSelf().First(e => e.Role == SemanticRole.Button);
        Assert.AreEqual(40f, button.Bounds.X);
        Assert.AreEqual(30f, button.Bounds.Y);

        using JsonDocument doc = JsonDocument.Parse(WebAccessibility.SerializeTree(root, 0));
        JsonElement groupEl = Collect(doc.RootElement).First(e => Attr(e, "role") == "group");
        JsonElement buttonEl = Collect(groupEl).First(e => e.GetProperty("tag").GetString() == "button");
        Assert.AreEqual(group.Bounds.X, groupEl.GetProperty("bounds")[0].GetDouble(), 0.05);
        Assert.AreEqual(group.Bounds.Y, groupEl.GetProperty("bounds")[1].GetDouble(), 0.05);
        Assert.AreEqual(16, buttonEl.GetProperty("bounds")[0].GetDouble(), 0.05);
        Assert.AreEqual(10, buttonEl.GetProperty("bounds")[1].GetDouble(), 0.05);
    }

    [TestMethod]
    public void WritesEachStateOnlyWhereItsRoleHasIt()
    {
        // WAI-ARIA 1.2's supported states: a toggled button is pressed (aria-checked is a check box's), a button that
        // is selected has no aria-selected (it is the current one), a native check box carries its state itself (ARIA
        // in HTML forbids aria-checked on it), and a range's text goes to aria-valuetext while a native slider's
        // number is its value, between min and max, at any step.
        JsonElement root = Serialize(() => UI.Column(
            UI.Text("Bold").Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.Toggled(true)).TestId("toggle"),
            UI.Text("Page 2").Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.Selected(true)).TestId("page"),
            UI.Text("Agree").Checkable(() => true, _ => { }).Role(SemanticRole.CheckBox).Semantics(s => s.Toggled(null)).TestId("agree"),
            UI.Stack().Role(SemanticRole.Slider).Semantics(s => s.Name("Rating").Range(3, 0, 5).Value("3 of 5 stars")).TestId("rating"),
            UI.Text("Phase").Role(SemanticRole.Group).Semantics(s => s.StateDescription("Paused").Expanded(true)).TestId("phase"),
            UI.Text("Wi-Fi").Clickable(() => { }).Role(SemanticRole.Switch).Semantics(s => s.Toggled(true).StateDescription("On")).TestId("wifi"),
            UI.PasswordBox("secret").AccessibleName("Password").TestId("password")));

        JsonElement toggle = ByTestId(root, "toggle");
        Assert.AreEqual("button", toggle.GetProperty("tag").GetString());
        Assert.AreEqual("true", Attr(toggle, "aria-pressed"));
        Assert.IsNull(Attr(toggle, "aria-checked"));
        Assert.IsNull(Attr(toggle, "role"), "<button> is a button already");

        JsonElement page = ByTestId(root, "page");
        Assert.IsNull(Attr(page, "aria-selected"));
        Assert.AreEqual("true", Attr(page, "aria-current"));

        JsonElement agree = ByTestId(root, "agree");
        Assert.AreEqual("checkbox", agree.GetProperty("type").GetString());
        Assert.IsNull(Attr(agree, "aria-checked"));
        Assert.IsNull(Attr(agree, "role"));
        Assert.IsTrue(agree.GetProperty("indeterminate").GetBoolean());

        JsonElement rating = ByTestId(root, "rating");
        Assert.AreEqual("range", rating.GetProperty("type").GetString());
        Assert.AreEqual("3", rating.GetProperty("value").GetString());
        Assert.AreEqual("0", Attr(rating, "min"));
        Assert.AreEqual("5", Attr(rating, "max"));
        Assert.AreEqual("any", Attr(rating, "step"));
        Assert.AreEqual("3 of 5 stars", Attr(rating, "aria-valuetext"));
        Assert.IsNull(Attr(rating, "aria-valuenow"));

        JsonElement phase = ByTestId(root, "phase");
        Assert.IsNull(Attr(phase, "aria-valuetext"), "a group has no value");
        Assert.IsNull(Attr(phase, "aria-expanded"), "a group does not expand");
        Assert.AreEqual("Paused", Attr(phase, "aria-description"));

        JsonElement wifi = ByTestId(root, "wifi");
        Assert.AreEqual("switch", Attr(wifi, "role"));
        Assert.AreEqual("true", Attr(wifi, "aria-checked"));
        Assert.IsNull(Attr(wifi, "aria-description"), "the switch says on itself");

        JsonElement password = ByTestId(root, "password");
        Assert.AreEqual("password", password.GetProperty("type").GetString());
        Assert.IsNull(Attr(password, "role"), "ARIA in HTML allows no role on a password field");
        Assert.AreEqual("Password", Attr(password, "aria-label"));
        Assert.IsTrue(password.GetProperty("editable").GetBoolean());
    }

    [TestMethod]
    public void GivesItemsThatAreSelectedOrExpandedTheContainerTheirRoleNeeds()
    {
        // ARIA's list items have no selection and do not expand: items that are selected are a list box's options,
        // items that expand a tree's items, and their container takes the role.
        JsonElement root = Serialize(() => UI.Column(
            UI.Column(
                    UI.Text("Apple").Role(SemanticRole.ListItem).Semantics(s => s.Selected(true)),
                    UI.Text("Banana").Role(SemanticRole.ListItem).Semantics(s => s.Selected(false)))
                .Role(SemanticRole.List).AccessibleName("Fruits").TestId("fruits"),
            UI.Column(
                    UI.Text("Home").Role(SemanticRole.ListItem).Semantics(s => s.Selected(true).Expanded(false)),
                    UI.Text("Settings").Role(SemanticRole.ListItem))
                .Role(SemanticRole.List).AccessibleName("Pages").TestId("pages"),
            UI.Column(UI.Text("One").Role(SemanticRole.ListItem), UI.Text("Two").Role(SemanticRole.ListItem))
                .Role(SemanticRole.List).AccessibleName("Plain").TestId("plain"),
            UI.ListView(() => s_letters, l => l, l => UI.Text(l)).Selects(SelectionMode.Single).AccessibleName("Letters")
                .TestId("letters").Height(100)));

        JsonElement fruits = ByTestId(root, "fruits");
        Assert.AreEqual("listbox", Attr(fruits, "role"));
        JsonElement[] options = [.. fruits.GetProperty("children").EnumerateArray()];
        Assert.AreEqual("option", Attr(options[0], "role"));
        Assert.AreEqual("true", Attr(options[0], "aria-selected"));
        Assert.AreEqual("false", Attr(options[1], "aria-selected"));
        Assert.AreEqual("Apple", options[0].GetProperty("text").GetString(), "an option is named by its content");

        JsonElement pages = ByTestId(root, "pages");
        Assert.AreEqual("tree", Attr(pages, "role"));
        JsonElement[] items = [.. pages.GetProperty("children").EnumerateArray()];
        Assert.AreEqual("treeitem", Attr(items[0], "role"));
        Assert.AreEqual("false", Attr(items[0], "aria-expanded"));
        Assert.AreEqual("treeitem", Attr(items[1], "role"));

        // A list view's items are inside its scroll view, which becomes generic: the list view is the list box.
        JsonElement letters = ByTestId(root, "letters");
        Assert.AreEqual("listbox", Attr(letters, "role"));
        JsonElement[] inside = [.. Collect(letters).Skip(1)];
        Assert.AreEqual(2, inside.Count(e => Attr(e, "role") == "option"));
        Assert.IsTrue(inside.All(e => Attr(e, "role") is null or "option"), "nothing but generic elements between the list box and its options");

        JsonElement plain = ByTestId(root, "plain");
        Assert.AreEqual("list", Attr(plain, "role"));
        foreach (JsonElement item in plain.GetProperty("children").EnumerateArray())
        {
            Assert.AreEqual("listitem", Attr(item, "role"));
            Assert.IsNull(Attr(item, "aria-selected"));
        }
    }

    [TestMethod]
    public void NamesByContentOrLabelAndMovesControlsOutOfElementsThatCannotHoldThem()
    {
        // Text without a role is the text itself (aria-label is prohibited on it); a description that only repeats
        // the name is not written; a control inside a button (whose content is presentational, and which HTML allows
        // no interactive content in) follows the button instead.
        JsonElement root = Serialize(() => UI.Column(
            UI.Text("Hello").TestId("hello"),
            UI.Column(UI.Text("Guten Tag").TestId("same")).Language("de").AccessibleName("Deutsch").TestId("german"),
            UI.Row(UI.Text("Report"), UI.Stack().Width(8).Height(8).Clickable(() => { }).AccessibleName("Close tab").TestId("close"))
                .Clickable(() => { }).Role(SemanticRole.Tab).AccessibleName("Report").AccessibleDescription("Report").TestId("tab"),
            UI.TextField("draft").AccessibleName("Notes").AccessibleDescription("Saved as you type").TestId("notes")));

        JsonElement hello = ByTestId(root, "hello");
        Assert.AreEqual("span", hello.GetProperty("tag").GetString());
        Assert.AreEqual("Hello", hello.GetProperty("text").GetString());
        Assert.IsNull(Attr(hello, "aria-label"));
        Assert.IsNull(Attr(hello, "lang"), "none stated");
        Assert.AreEqual("de", Attr(ByTestId(root, "german"), "lang"));
        Assert.IsNull(Attr(ByTestId(root, "same"), "lang"), "inherited from the element around it");

        JsonElement tab = ByTestId(root, "tab");
        Assert.IsFalse(tab.TryGetProperty("children", out _), "the close button is not inside the tab");
        Assert.AreEqual("Report", tab.GetProperty("text").GetString());
        Assert.IsNull(Attr(tab, "aria-description"));
        JsonElement[] siblings = [.. Collect(root).First(e => e.TryGetProperty("children", out JsonElement c) &&
            c.EnumerateArray().Any(x => Attr(x, "data-testid") == "tab")).GetProperty("children").EnumerateArray()];
        int at = Array.FindIndex(siblings, e => Attr(e, "data-testid") == "tab");
        Assert.AreEqual("close", Attr(siblings[at + 1], "data-testid"));

        JsonElement notes = ByTestId(root, "notes");
        Assert.AreEqual("Notes", Attr(notes, "aria-label"));
        Assert.AreEqual("Saved as you type", Attr(notes, "aria-description"));
        Assert.AreEqual("draft", notes.GetProperty("value").GetString());
        Assert.IsFalse(notes.TryGetProperty("text", out _), "a field's text is its value");
    }

    [TestMethod]
    public void WritesMultipleSelectionRowAndColumnPlacesAndColumnHeaders()
    {
        // A list box or grid that takes several items says so; a grid's rows and cells say where they are among all the
        // source's (1-based, as ARIA counts), which matters where only the rows shown are elements, and the grid says
        // how many there are; the header row's cells are column headers.
        int[] rows = [.. Enumerable.Range(0, 500)];
        JsonElement root = Serialize(() => UI.Column(
            UI.ListView(() => s_letters, l => l, l => UI.Text(l)).Selects(SelectionMode.Multiple).AccessibleName("Many")
                .TestId("many").Height(60),
            UI.ListView(() => s_letters, l => l, l => UI.Text(l)).Selects(SelectionMode.Single).AccessibleName("One")
                .TestId("one").Height(60),
            UI.TableView(() => rows, r => r,
                    UI.TableViewColumn<int>("Number", r => UI.Text(r.ToString(CultureInfo.InvariantCulture))),
                    UI.TableViewColumn<int>("Square", r => UI.Text((r * r).ToString(CultureInfo.InvariantCulture))))
                .Selects(SelectionMode.Multiple).AccessibleName("Numbers").TestId("numbers").Height(200)), new Size(600, 600));

        Assert.AreEqual("true", Attr(ByTestId(root, "many"), "aria-multiselectable"));
        Assert.IsNull(Attr(ByTestId(root, "one"), "aria-multiselectable"));

        JsonElement grid = ByTestId(root, "numbers");
        Assert.AreEqual("grid", Attr(grid, "role"));
        Assert.AreEqual("true", Attr(grid, "aria-multiselectable"));
        Assert.AreEqual("501", Attr(grid, "aria-rowcount"), "the header row and every row of the source");
        Assert.AreEqual("2", Attr(grid, "aria-colcount"));
        JsonElement[] gridRows = [.. Collect(grid).Where(e => Attr(e, "role") == "row")];
        Assert.IsLessThan(100, gridRows.Length, "only the rows shown are elements");
        JsonElement header = gridRows[0];
        Assert.AreEqual("1", Attr(header, "aria-rowindex"));
        JsonElement[] headers = [.. Collect(header).Where(e => Attr(e, "role") == "columnheader")];
        Assert.AreEqual(2, headers.Length);
        Assert.AreEqual("Number", headers[0].GetProperty("text").GetString());
        Assert.AreEqual("1", Attr(headers[0], "aria-colindex"));
        Assert.AreEqual("2", Attr(headers[1], "aria-colindex"));

        JsonElement first = gridRows[1];
        Assert.AreEqual("2", Attr(first, "aria-rowindex"));
        JsonElement[] cells = [.. Collect(first).Where(e => Attr(e, "role") == "gridcell")];
        Assert.AreEqual("0", cells[0].GetProperty("text").GetString());
        Assert.AreEqual("2", Attr(cells[0], "aria-rowindex"));
        Assert.AreEqual("1", Attr(cells[0], "aria-colindex"));
        Assert.AreEqual("2", Attr(cells[1], "aria-colindex"));
    }

    [TestMethod]
    public void WritesBoundsThatAreNotFiniteAsZero()
    {
        // A list in a row has no width to fill and lays out infinitely wide, which puts what follows it at infinity: the
        // mirror is still written (JSON has no infinity, and a failed write would stop the application).
        JsonElement root = Serialize(() => UI.Row(
            UI.ListView(() => s_letters, l => l, l => UI.Text(l)).Selects(SelectionMode.Single).AccessibleName("Letters").Height(60),
            UI.Text("After").Clickable(() => { }).Role(SemanticRole.Button).TestId("after")));

        JsonElement after = ByTestId(root, "after");
        Assert.AreEqual(0, after.GetProperty("bounds")[0].GetDouble());
        Assert.IsTrue(Collect(root).All(e => e.GetProperty("bounds").EnumerateArray().All(v => double.IsFinite(v.GetDouble()))));
    }

    [TestMethod]
    public void PointsAnElementAtTheElementItControls()
    {
        // aria-controls names the controlled element's mirror by its id, which the mirror writes on that element only.
        Node panel = UI.Column(UI.Text("Details")).Role(SemanticRole.Region).AccessibleName("Panel").TestId("panel");
        JsonElement root = Serialize(() => UI.Column(
            UI.Text("Show").Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.Expanded(true).Controls(panel)).TestId("show"),
            panel,
            UI.Text("Other").Clickable(() => { }).Role(SemanticRole.Button).TestId("other")));

        JsonElement show = ByTestId(root, "show");
        string? controls = Attr(show, "aria-controls");
        Assert.IsNotNull(controls);
        Assert.AreEqual(controls, Attr(ByTestId(root, "panel"), "id"));
        Assert.IsNull(Attr(ByTestId(root, "other"), "id"));
    }

    [TestMethod]
    public void GivesEveryRoleAnAriaRoleUnlessItIsGenericOnPurpose()
    {
        // Generic in HTML too: a container without meaning, plain text (whose text is its parent's content), a text run.
        SemanticRole[] generic = [SemanticRole.None, SemanticRole.GenericContainer, SemanticRole.Label, SemanticRole.TextRun];
        foreach (SemanticRole role in Enum.GetValues<SemanticRole>())
        {
            (string tag, string? aria, _) = WebAccessibility.MapRole(role, 2);
            if (Array.IndexOf(generic, role) >= 0)
                Assert.IsNull(aria, role.ToString());
            else
                Assert.IsNotNull(aria, role + " has no ARIA role");
            Assert.IsFalse(string.IsNullOrEmpty(tag));
        }
    }

    [TestMethod]
    public void WritesRelationsCurrentSortAndCustomActionsAsAriaAttributes()
    {
        Node first = UI.Text("Given"), last = UI.Text("name"), error = UI.Text("Required"), next = UI.Text("Next").Clickable(() => { }).Role(SemanticRole.Button);
        JsonElement root = Serialize(() => UI.Column(first, last, error, next,
            UI.Text("Field").Focusable().Role(SemanticRole.TextInput).LabelledBy(first, last).ErrorMessage(error).FlowsTo(next)
                .Semantics(s => s.Invalid()).TestId("field"),
            UI.Text("Home").Clickable(() => { }).Role(SemanticRole.Link).AccessibleCurrent(SemanticCurrent.Page).TestId("home"),
            UI.Text("Name").Role(SemanticRole.ColumnHeader).Semantics(s => s.Sort(SortDirection.Ascending)).TestId("header"),
            UI.Text("Message").TestId("row").AccessibleAction("Archive", () => { }).AccessibleAction("Delete", () => { })));

        JsonElement field = ByTestId(root, "field");
        string[] labels = Attr(field, "aria-labelledby")!.Split(' ');
        Assert.HasCount(2, labels);
        Assert.IsNotNull(Attr(field, "aria-errormessage"));
        Assert.AreEqual("true", Attr(field, "aria-invalid"));
        string flow = Attr(field, "aria-flowto")!;
        Assert.AreEqual("Next", Collect(root).Single(e => Attr(e, "id") == flow).GetProperty("text").GetString());
        Assert.AreEqual("page", Attr(ByTestId(root, "home"), "aria-current"));
        Assert.AreEqual("ascending", Attr(ByTestId(root, "header"), "aria-sort"));

        JsonElement row = ByTestId(root, "row");
        string[] actions = Attr(row, "aria-actions")!.Split(' ');
        CollectionAssert.AreEqual(new[] { "Archive", "Delete" },
            actions.Select(id => Collect(root).Single(e => Attr(e, "id") == id)).Select(e => e.GetProperty("text").GetString()).ToArray());
        foreach (string id in actions)
        {
            JsonElement button = Collect(root).Single(e => Attr(e, "id") == id);
            Assert.AreEqual("button", button.GetProperty("tag").GetString());
            ulong mirror = button.GetProperty("lo").GetUInt32() | (ulong)button.GetProperty("hi").GetUInt32() << 32;
            Assert.IsTrue(WebAccessibility.TryReadActionMirrorId(mirror, out ulong element, out int action));
            Assert.IsLessThan(0, action, "an application's actions have negative identifiers");
            Assert.AreEqual(element, (ulong)row.GetProperty("lo").GetUInt32() | (ulong)row.GetProperty("hi").GetUInt32() << 32);
        }
    }

    private sealed class TwoLinesInView : SemanticText
    {
        private readonly TextSource _source = new Paragraphs();

        public override TextSource Source => _source;

        protected override (int First, int Last) ExposedParagraphs => (1, 3);

        protected override Rect LineBounds(int paragraph, int line) => new(0, (paragraph - 1) * 10, 50, 10);

        protected override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end) => (0, 5);

        private sealed class Paragraphs : TextSource
        {
            public override int ParagraphCount => 100;

            public override int ParagraphStart(int paragraph) => paragraph * 2;

            public override ReadOnlySpan<char> ParagraphText(int paragraph) => "x";

            public override int SeparatorLength(int paragraph) => paragraph < 99 ? 1 : 0;
        }
    }

    [TestMethod]
    public void AFieldThatExposesOnlyItsLinesInViewHoldsThemReadOnly()
    {
        // A document of a hundred lines with two in view: the mirror's field holds those two, and does not take a value
        // the page would set the whole document to.
        JsonElement root = Serialize(() => UI.Row().Width(100).Height(40).Focusable().SemanticText(new TwoLinesInView())
            .Role(SemanticRole.MultilineTextInput).AccessibleName("Code").TestId("code"));
        JsonElement code = ByTestId(root, "code");
        Assert.AreEqual("textarea", code.GetProperty("tag").GetString());
        Assert.AreEqual("x\nx\n", code.GetProperty("value").GetString());
        Assert.IsNotNull(Attr(code, "readonly"));
    }

    private sealed class Checked : SemanticText
    {
        private readonly TextSource _source = new Words();

        public override TextSource Source => _source;

        protected override Rect LineBounds(int paragraph, int line) => new(0, 0, 90, 10);

        protected override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end) => (start * 5, (end - start) * 5);

        protected override int GetAnnotations(int paragraph, Span<TextAnnotation> annotations)
        {
            if (annotations.Length >= 2)
            {
                annotations[0] = new TextAnnotation(5, 8, TextAnnotationKind.SpellingError);
                annotations[1] = new TextAnnotation(9, 12, TextAnnotationKind.Error, "No such name");
            }

            return 2;
        }

        private sealed class Words : TextSource
        {
            public override int ParagraphCount => 1;

            public override int ParagraphStart(int paragraph) => 0;

            public override ReadOnlySpan<char> ParagraphText(int paragraph) => "call teh foo now";

            public override int SeparatorLength(int paragraph) => 0;
        }
    }

    [TestMethod]
    public void AFieldsAnnotationsAreAListItNamesAsItsDetails()
    {
        // The page's field holds plain text, and ARIA marks no range of it: the annotations follow the field as a list.
        Node help = UI.Text("About this field");
        JsonElement root = Serialize(() => UI.Column(help, UI.Row().Width(100).Height(40).Focusable().SemanticText(new Checked())
            .Role(SemanticRole.MultilineTextInput).AccessibleName("Code").Semantics(s => s.Details(help)).TestId("code")));
        JsonElement code = ByTestId(root, "code");
        Assert.AreEqual("call teh foo now", code.GetProperty("value").GetString(), "the text is whole, whatever cut its runs");
        Assert.IsFalse(code.TryGetProperty("children", out _), "a field holds nothing");

        string[] details = Attr(code, "aria-details")!.Split(' ');
        Assert.HasCount(2, details, "the element's own details, then its annotations");
        JsonElement list = Collect(root).Single(e => Attr(e, "id") == details[1]);
        Assert.AreEqual("list", Attr(list, "role"));
        Assert.AreEqual("Annotations", Attr(list, "aria-label"));
        JsonElement[] items = [.. list.GetProperty("children").EnumerateArray()];
        CollectionAssert.AreEqual(new[] { "Spelling error: teh", "Error: foo (No such name)" }, items.Select(i => i.GetProperty("text").GetString()).ToArray());
        Assert.IsTrue(items.All(i => Attr(i, "role") == "listitem"));

        // Each has an identifier of its own, which is no element's and no action's.
        ulong[] ids = [.. items.Append(list).Append(code).Select(e => e.GetProperty("lo").GetUInt32() | (ulong)e.GetProperty("hi").GetUInt32() << 32)];
        Assert.HasCount(4, ids.Distinct().ToArray());
        Assert.IsFalse(ids.Any(id => WebAccessibility.TryReadActionMirrorId(id, out _, out _)));
    }

    [TestMethod]
    public void WritesAShortcutAsAriaKeyShortcutsWithThePagesPrimaryModifier()
    {
        JsonElement root = Serialize(() => UI.Column(
            UI.Text("Save").Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.KeyboardShortcut("Ctrl+S")).TestId("save"),
            UI.Text("Help").Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.KeyboardShortcut("press the big key")).TestId("help")));
        Assert.AreEqual("Control+S", Attr(ByTestId(root, "save"), "aria-keyshortcuts"));
        Assert.IsNull(Attr(ByTestId(root, "help"), "aria-keyshortcuts"), "a text that is no key combination is not written");
        Assert.IsNull(Attr(ByTestId(root, "save"), "accesskey"), "the browser would act on an access key itself");

        // Ctrl is the primary modifier (Command on an Apple system); modifiers come first, then the key by its name.
        Assert.AreEqual("Meta+S", WebAccessibility.AriaKeyShortcuts("Ctrl+S", applePlatform: true));
        Assert.AreEqual("Control+Alt+Shift+W", WebAccessibility.AriaKeyShortcuts("shift+alt+ctrl+w", applePlatform: false));
        Assert.AreEqual("Shift+Meta+S", WebAccessibility.AriaKeyShortcuts("⇧⌘S", applePlatform: true));
        Assert.AreEqual("Control+Plus", WebAccessibility.AriaKeyShortcuts("Ctrl++", applePlatform: false));
        Assert.AreEqual("Alt+ArrowLeft", WebAccessibility.AriaKeyShortcuts("Alt+Left", applePlatform: false));
        Assert.AreEqual("F5", WebAccessibility.AriaKeyShortcuts("F5", applePlatform: false));
        Assert.AreEqual("Delete", WebAccessibility.AriaKeyShortcuts("Delete", applePlatform: false));
        Assert.AreEqual("Backspace", WebAccessibility.AriaKeyShortcuts("Delete", applePlatform: true), "the key that deletes backwards, as a Mac's menus read it");
        Assert.AreEqual("Control+Space", WebAccessibility.AriaKeyShortcuts("Control+Space", applePlatform: true));
    }

    [TestMethod]
    public void AnActionButtonsIdentifierCarriesItsElementAndActionAndNothingThatDoesNotFit()
    {
        foreach (int action in new[] { 0, 1, -1, (1 << 30) - 1, -(1 << 30) })
        {
            ulong id = WebAccessibility.ActionMirrorId(123_456, action);
            Assert.IsTrue(WebAccessibility.TryReadActionMirrorId(id, out ulong element, out int read));
            Assert.AreEqual(123_456UL, element);
            Assert.AreEqual(action, read);
        }

        Assert.IsFalse(WebAccessibility.TryReadActionMirrorId(123_456, out _, out _), "an element's own identifier is not an action's");
        Assert.AreEqual(0UL, WebAccessibility.ActionMirrorId(1UL << 32, 0), "an element beyond 32 bits");
        Assert.AreEqual(0UL, WebAccessibility.ActionMirrorId(5, 1 << 30), "an action beyond 31 bits");
    }

    [TestMethod]
    public void PutsNavigationItemsInTheirListBoxTreeOrTabListAndASwitchSaysItsStateOnce()
    {
        NavigationEntry[] flat = [FluentUI.NavigationViewItem("home", "Home"), FluentUI.NavigationViewItem("music", "Music")];
        NavigationEntry[] nested = [FluentUI.NavigationViewItem("docs", "Docs", children: [FluentUI.NavigationViewItem("intro", "Intro")]),
            FluentUI.NavigationViewItem("blog", "Blog")];

        JsonElement left = Serialize(() => FluentUI.NavigationView(() => "home", _ => { }, flat, () => UI.Text("Page"),
            paneMode: NavigationPaneMode.Left), new Size(1200, 600));
        AssertItemsIn(left, "listbox", "option", ["Home", "Music"]);

        JsonElement tree = Serialize(() => FluentUI.NavigationView(() => "blog", _ => { }, nested, () => UI.Text("Page"),
            paneMode: NavigationPaneMode.Left), new Size(1200, 600));
        AssertItemsIn(tree, "tree", "treeitem", ["Docs", "Blog"]);

        JsonElement top = Serialize(() => FluentUI.NavigationView(() => "home", _ => { }, flat, () => UI.Text("Page"),
            paneMode: NavigationPaneMode.Top), new Size(1200, 600));
        AssertItemsIn(top, "tablist", "tab", ["Home", "Music"]);

        // The switch is the element the call returns, named by its header; its "On" is its checked state, not said again.
        JsonElement root = Serialize(() => FluentUI.ToggleSwitch("Wi-Fi", () => true, _ => { }).TestId("wifi"));
        JsonElement wifi = ByTestId(root, "wifi");
        Assert.AreEqual("switch", Attr(wifi, "role"));
        Assert.AreEqual("true", Attr(wifi, "aria-checked"));
        Assert.AreEqual("Wi-Fi", Attr(wifi, "aria-label") ?? wifi.GetProperty("text").GetString());
        Assert.IsNull(Attr(wifi, "aria-description"));
        Assert.IsFalse(Collect(wifi).Skip(1).Any(e => e.TryGetProperty("text", out JsonElement t) && t.GetString() == "On"), "On is not read as content");
    }

    [TestMethod]
    public void WritesAMenusHeaderAsTheNameOfAGroupInsideTheMenu()
    {
        // As the drawn menu describes it: a menu around a scroll view of its entries, among them a group named by its
        // header. ARIA's menu owns items, groups and separators, so the scroll view is generic, not a region.
        JsonElement root = Serialize(() => UI.Column(
            UI.ScrollView(UI.Column(
                UI.Text("Undo").Clickable(() => { }).Role(SemanticRole.MenuItem),
                UI.Column(
                        UI.Text("Cut").Clickable(() => { }).Role(SemanticRole.MenuItem),
                        UI.Text("Copy").Clickable(() => { }).Role(SemanticRole.MenuItem))
                    .Role(SemanticRole.Group).AccessibleName("Clipboard").TestId("clipboard")))
        ).Role(SemanticRole.Menu).TestId("menu"));

        JsonElement menu = ByTestId(root, "menu");
        Assert.AreEqual("menu", Attr(menu, "role"));
        JsonElement clipboard = ByTestId(root, "clipboard");
        Assert.AreEqual("group", Attr(clipboard, "role"));
        Assert.AreEqual("Clipboard", Attr(clipboard, "aria-label"));
        CollectionAssert.AreEqual(new[] { "menuitem", "menuitem" },
            clipboard.GetProperty("children").EnumerateArray().Select(e => Attr(e, "role")).ToArray());
        JsonElement[] between = [.. Collect(menu).Skip(1).TakeWhile(e => Attr(e, "data-testid") != "clipboard")
            .Where(e => Attr(e, "role") is not "menuitem")];
        Assert.IsTrue(between.All(e => Attr(e, "role") is null), "nothing but generic elements between the menu and its items and groups");
    }

    [TestMethod]
    public void MovesAPopupOutOfTheControlThatOpenedItWhole()
    {
        // A popup is the child of the element that opened it: a button's open menu follows the button, its groups and
        // items inside it (lifting only the items would leave the groups empty and the items outside the menu).
        JsonElement root = Serialize(() => UI.Column(
            UI.Row(
                    UI.Text("Edit"),
                    UI.Column(
                            UI.Column(
                                    UI.Text("Cut").Clickable(() => { }).Role(SemanticRole.MenuItem),
                                    UI.Text("Copy").Clickable(() => { }).Role(SemanticRole.MenuItem))
                                .Role(SemanticRole.Group).AccessibleName("Clipboard").TestId("clipboard"))
                        .Role(SemanticRole.Menu).TestId("menu"))
                .Clickable(() => { }).Role(SemanticRole.Button).Semantics(s => s.Expanded(true)).TestId("edit")));

        JsonElement edit = ByTestId(root, "edit");
        Assert.IsFalse(edit.TryGetProperty("children", out _), "nothing inside the button");
        JsonElement menu = ByTestId(root, "menu");
        JsonElement clipboard = ByTestId(menu, "clipboard");
        CollectionAssert.AreEqual(new[] { "Cut", "Copy" },
            clipboard.GetProperty("children").EnumerateArray().Select(e => e.GetProperty("text").GetString()).ToArray());
        Assert.AreEqual(2, Collect(root).Count(e => Attr(e, "role") == "menuitem"), "the items are the menu's only");
    }

    [TestMethod]
    public void WritesASelectOnlyComboBoxsValueOnce()
    {
        // A select-only combo box writes its value as its content: the text it draws it with is not written again.
        JsonElement picker = Serialize(() => FluentUI.CalendarDatePicker(new DateOnly(2025, 3, 15)).AccessibleName("Date").TestId("date"));
        JsonElement date = ByTestId(picker, "date");
        Assert.AreEqual("combobox", Attr(date, "role"));
        Assert.AreEqual("Date", Attr(date, "aria-label"));
        Assert.IsFalse(date.TryGetProperty("children", out _), "the value is not written twice");
        Assert.AreEqual(1, Collect(picker).Count(e => e.TryGetProperty("text", out JsonElement t) && t.GetString()!.Contains("2025", StringComparison.Ordinal)));
    }

    // The items, in order, are the container's (through generic elements only), and nothing else of that role is.
    private static void AssertItemsIn(JsonElement root, string container, string item, string[] names)
    {
        JsonElement[] containers = [.. Collect(root).Where(e => Attr(e, "role") == container)];
        Assert.HasCount(1, containers, container);
        var inside = new List<string>();
        Items(containers[0], item, inside);
        CollectionAssert.AreEqual(names, inside.Take(names.Length).ToArray(), container);
        Assert.AreEqual(inside.Count, Collect(root).Count(e => (Attr(e, "role") ?? ImplicitRole(e)) == item), "every " + item + " is the " + container + "'s");
    }

    private static void Items(JsonElement element, string item, List<string> names)
    {
        if (!element.TryGetProperty("children", out JsonElement children))
            return;
        foreach (JsonElement child in children.EnumerateArray())
        {
            string? role = Attr(child, "role") ?? ImplicitRole(child);
            if (role == item)
                names.Add(Attr(child, "aria-label") ?? child.GetProperty("text").GetString()!);
            if (role is null || role == item || role == "group")
                Items(child, item, names);
        }
    }

    private static string? ImplicitRole(JsonElement element) => element.GetProperty("tag").GetString() == "button" ? "button" : null;

    private static readonly string[] s_letters = ["A", "B"];

    private static JsonElement Serialize(Func<Node> content) => Serialize(content, new Size(800, 600));

    private static JsonElement Serialize(Func<Node> content, Size size)
    {
        var platform = new StubPlatform { Size = size };
        using AppSession session = App.Start(new TestApp(content), platform);
        session.OpenMainWindow();
        platform.Window!.Accessibility?.Tree.RequestActivation();
        platform.Window!.Events.OnFrame(TimeSpan.Zero);
        AccessibleElement root = platform.Window!.Accessibility!.Tree.ReadRoot()!;
        string json = WebAccessibility.SerializeTree(root, 0);
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static JsonElement ByTestId(JsonElement root, string id) =>
        Collect(root).Single(e => Attr(e, "data-testid") == id);

    private static string? Attr(JsonElement element, string name) =>
        element.TryGetProperty("attrs", out JsonElement attrs) && attrs.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;

    private sealed class TestApp(Func<Node> content) : App
    {
        protected override Window MainWindow() => Window("Accessible Demo", content);
    }

    private static IEnumerable<JsonElement> Collect(JsonElement node)
    {
        yield return node;
        if (node.TryGetProperty("children", out JsonElement children))
        {
            foreach (JsonElement child in children.EnumerateArray())
            {
                foreach (JsonElement nested in Collect(child))
                    yield return nested;
            }
        }
    }

    private sealed class StubPlatform : IPlatform
    {
        public StubWindow? Window { get; private set; }
        public ITextSystem TextSystem { get; } = new StubTextSystem();
        public Size? Size { get; init; }

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
            Window = new StubWindow(Size ?? options.Size, events);

        public void Run(Action onReady) => onReady();
        public void Quit() { }
        public void Post(Action action) => action();
    }

    private sealed class StubWindow(Size size, IWindowEvents events) : IPlatformWindow
    {
        public StubAccessibility? Accessibility { get; private set; }
        public IWindowEvents Events => events;
        public Size Size => size;
        public float Scale => 1f;
        public PixelSize PixelSize => new((int)size.Width, (int)size.Height);
        public IRenderer Renderer { get; } = new StubRenderer();
        public void RequestFrame() { }
        public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree) => Accessibility = new StubAccessibility(tree);
        public void Close() => events.OnClosed();
        public void Dispose() { }
    }

    private sealed class StubAccessibility(AccessibilityTree tree) : IPlatformAccessibility
    {
        public AccessibilityTree Tree => tree;
        public void TreeChanged() { }
        public void Dispose() { }
    }

    private sealed class StubRenderer : IRenderer
    {
        private uint _nextId = 1;
        public int MaxTextureSize => 4096;
        public void Resize(PixelSize size) { }
        public void Render(Scene scene, Color clear) { }
        public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) { }
        public TextureId CreateTexture(PixelSize size, TextureFormat format) => new(_nextId++);
        public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) { }
        public void DestroyTexture(TextureId texture) { }
        public void Dispose() { }
    }

    private sealed class StubTextSystem : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor) => new(1);

        public FontMetrics GetFontMetrics(FontId font, float size) =>
            new(size * 0.8f, size * 0.2f, 0, size * 0.1f, 1f, size * 0.3f, 1f);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
        {
            float advance = run.Size * 0.5f;
            float total = 0f;
            int end = run.Start + run.Length;
            for (int i = run.Start; i < end; i++)
            {
                output.Add(new ShapedGlyph { Font = run.Font, Glyph = (ushort)(i + 1), X = total, Y = 0, Cluster = i });
                total += advance;
            }
            output.EndRun(total);
        }

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) =>
            default;
    }
}
