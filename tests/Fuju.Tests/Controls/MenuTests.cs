using Fuju.Graphics;
using Fuju.Input;
using Fuju.Testing;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Menus and context menus on the fake platform: opening, keyboard, check and radio items, submenus.</summary>
[TestClass]
public sealed class MenuTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Model
    {
        public readonly Signal<bool> Wrap = new(false);
        public readonly Signal<int> Zoom = new(0);
        public readonly List<string> Invoked = [];
        public readonly Signal<bool> PasteEnabled = new(false);
    }

    private static MenuEntry[] Entries(Model m) =>
    [
        MenuFlyoutItem("Cut", () => m.Invoked.Add("cut"), Glyphs.Close, "Ctrl+X"),
        MenuFlyoutItem("Copy", () => m.Invoked.Add("copy"), accelerator: "Ctrl+C"),
        MenuFlyoutItem("Paste", () => m.Invoked.Add("paste"), isEnabled: () => m.PasteEnabled.Value),
        MenuFlyoutSeparator(),
        ToggleMenuFlyoutItem("Word wrap", () => m.Wrap.Value, v => m.Wrap.Value = v),
        MenuFlyoutSubItem("Zoom",
            RadioMenuFlyoutItem("Small", () => m.Zoom.Value == 0, () => m.Zoom.Value = 0),
            RadioMenuFlyoutItem("Large", () => m.Zoom.Value == 1, () => m.Zoom.Value = 1)),
        MenuFlyoutItem("Delete", () => m.Invoked.Add("delete")),
    ];

    private static WindowHost Level(Harness ui, int depth) => depth == 0 ? ui.Host.OpenPopupHosts[0] : Level(ui, depth - 1).OpenPopupHosts[0];

    private static IEnumerable<TextNode> Texts(Node node) =>
        node is TextNode text ? [text] : node.Children.ToArray().SelectMany(Texts);

    private static Node? ById(Node node, string id) =>
        node.TestIdentifier == id ? node : node.Children.ToArray().Select(c => ById(c, id)).FirstOrDefault(n => n is not null);

    private static MenuLevel LevelOf(WindowHost host) => (MenuLevel)host.Root!.InteractionState!.Semantics!;

    [TestMethod]
    public void AMenuButtonOpensBelowWithTheFirstItemFocusedAndTheArrowsSkipDisabledItems()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Edit").MenuFlyout(Entries(m))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        Assert.AreEqual(PopupSide.Below, popup.Placement.Side);
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);
        Assert.AreEqual(level.Items[0], menu.FocusedNode);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(level.Items[1], menu.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(level.Items[3], menu.FocusedNode, "the disabled Paste and the separator are skipped");
        ui.Window.Press(Key.FromNamed(NamedKey.End));
        Assert.AreEqual(level.Items[5], menu.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(level.Items[0], menu.FocusedNode, "wraps");

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.KeyDown(Key.Enter);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "copy" }, m.Invoked);
        Assert.IsEmpty(ui.Window.Popups, "invoking closes the menu");
    }

    [TestMethod]
    public void CheckItemsToggleAndSubmenusOpenWithTheArrowAndCloseBackToTheirItem()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(Entries(m))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);
        level.Items[4].Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        WindowHost sub = Level(ui, 1);
        Assert.AreEqual(LevelOf(sub).Items[0], sub.FocusedNode, "the submenu's first item has focus");
        Assert.AreEqual(PopupSide.Right, ui.Window.Popups[0].Popups[0].Placement.Side);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        Assert.IsEmpty(menu.OpenPopupHosts);
        Assert.AreEqual(level.Items[4], menu.FocusedNode, "back on the submenu's item");

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        sub = Level(ui, 1);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.KeyDown(Key.Space);
        ui.Window.KeyUp(Key.Space);
        ui.Pump();
        Assert.AreEqual(1, m.Zoom.Value);
        Assert.IsEmpty(ui.Window.Popups, "the whole menu closes");

        ui.Window.Click(button);
        ui.Pump();
        level = LevelOf(Level(ui, 0));
        ui.Window.Popups[0].Click(level.Items[3]);
        ui.Pump();
        Assert.IsTrue(m.Wrap.Value);
    }

    [TestMethod]
    public void ASubmenuOpensUnderThePointerAfterTheDelayAndClosesWhenThePointerRestsElsewhere()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(Entries(m))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        MenuLevel level = LevelOf(Level(ui, 0));
        Point zoom = UITest.CenterOf(level.Items[4]);
        popup.Move(zoom.X, zoom.Y);
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        ui.Pump();
        Assert.IsEmpty(popup.Popups);
        popup.Wait(TimeSpan.FromMilliseconds(400));
        ui.Pump();
        Assert.HasCount(1, popup.Popups, "open after 400 ms");

        Point delete = UITest.CenterOf(level.Items[5]);
        popup.Move(delete.X, delete.Y);
        popup.Wait(TimeSpan.FromMilliseconds(500));
        ui.Pump();
        Assert.IsEmpty(popup.Popups, "closed after the pointer rested on another item");
    }

    [TestMethod]
    public void AContextMenuOpensAtThePointerOnPressOrOnReleaseAsThePlatformDoes()
    {
        foreach (bool onRelease in new[] { false, true })
        {
            var m = new Model();
            StackLayout area = null!;
            using var ui = Harness.Open(() => Column(area = Stack(Text("Area")).Width(300).Height(200).ContextMenu(Entries(m))), 400, 400,
                configure: p => p.OpensContextMenuOnRelease = onRelease);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(50, 60), PointerButton.Secondary));
            ui.Pump();
            Assert.AreEqual(onRelease ? 0 : 1, ui.Window.Popups.Count, "press, on release " + onRelease);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(50, 60), PointerButton.Secondary));
            ui.Pump();
            Assert.HasCount(1, ui.Window.Popups);
            TestPopup popup = ui.Window.Popups[0];
            Assert.AreEqual(new Rect(50, 60, 0, 0), popup.Request.Anchor);
            Assert.AreEqual(new Point(50, 60), new Point(popup.Placement.Bounds.X, popup.Placement.Bounds.Y), "its top-start corner at the pointer");
        }
    }

    private static void AskForMenu(Harness ui, Point at)
    {
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, at, PointerButton.Secondary));
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, at, PointerButton.Secondary));
        ui.Pump();
    }

    private static string[] Labels(Harness ui, int depth = 0) => [.. Texts(Level(ui, depth).Root!).Select(t => t.Content)];

    [TestMethod]
    public void AContextMenuMadeForItsRequestKnowsWhereItWasAskedAndLeavesARequestItHasNothingForToItsAncestors()
    {
        var requests = new List<(ContextRequestSource Source, Point? Position)>();
        StackLayout area = null!;
        using var ui = Harness.Open(() => Column(
            area = Stack(Button("Focus", () => { })).Width(300).Height(200).ContextMenu(e =>
            {
                requests.Add((e.Source, e.Position));
                return e.Position is { X: > 150 } ? [] : [MenuFlyoutItem(e.Position is null ? "Keyboard" : "Pointer", () => { })];
            })).ContextMenu(MenuFlyoutItem("Outer", () => { })), 400, 400);

        AskForMenu(ui, new Point(50, 60));
        CollectionAssert.AreEqual(new[] { "Pointer" }, Labels(ui));
        Assert.HasCount(1, requests, "asked once for one opening");
        Assert.AreEqual((ContextRequestSource.Pointer, (Point?)new Point(50, 60)), requests[0]);
        ui.Window.Press(Key.Escape);
        ui.Pump();

        AskForMenu(ui, new Point(200, 60));
        CollectionAssert.AreEqual(new[] { "Outer" }, Labels(ui), "no entries here, so the node around it answers");
        ui.Window.Press(Key.Escape);
        ui.Pump();

        ui.Window.Tab();
        ui.Window.Press(NamedKey.ContextMenu);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "Keyboard" }, Labels(ui));
        Assert.AreEqual(new Rect(area.BoundsInWindow.X, area.BoundsInWindow.Bottom, 0, 0), ui.Window.Popups[0].Request.Anchor);
    }

    [TestMethod]
    public void ASubmenuMadeByAFunctionHasTheEntriesOfTheMomentItOpens()
    {
        var recent = new List<string> { "a.txt" };
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("File").MenuFlyout(
            MenuFlyoutSubItem("Recent", () => [.. recent.Select(name => MenuFlyoutItem(name, () => { }))]))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        recent.Add("b.txt"); // Plain state: nothing tracks it.
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "a.txt", "b.txt" }, Labels(ui, 1));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        recent.RemoveAt(0);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "b.txt" }, Labels(ui, 1));
    }

    [TestMethod]
    public void TheTextOfEveryKindOfItemFollowsItsFunctionWhileTheMenuIsOpen()
    {
        var language = new Signal<string>("en");
        Func<string> Word(string word) => () => word + " " + language.Value;
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(
            ToggleMenuFlyoutItem(Word("check"), () => true, _ => { }),
            RadioMenuFlyoutItem(Word("radio"), () => true, () => { }),
            MenuFlyoutSubItem(Word("sub"), MenuFlyoutItem("x", () => { })))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        language.Value = "zh";
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "check zh", "radio zh", "sub zh" }, Labels(ui));
    }

    [TestMethod]
    public void AnEntryShowsAnyContentAndIconIsFoundByItsNameAndLetsTheApplicationChangeItsRow()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Colours").MenuFlyout(
            MenuFlyoutItem("First", () => { }),
            MenuFlyoutItem(Slot(() => Row(Stack().Width(16).Height(16), Text("#f00")), "Red"), () => { }, Slot(() => Text("R")))
                .ItemContainer(row => row.TestId("red").Enabled(true)),
            MenuFlyoutItem("Gone", () => { }).ItemContainer(static row => row.Enabled(static () => false)),
            MenuFlyoutItem("Last", () => { }))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);
        Assert.AreEqual("red", level.Items[1].TestIdentifier, "the container is the row");
        CollectionAssert.AreEqual(new[] { "First", "R", "#f00", "Gone", "Last" }, Labels(ui));
        Assert.AreEqual("Red", ControlTestSupport.Semantics(ui, level.Items[1]).Name);
        ui.Window.Press('r', KeyModifiers.None);
        Assert.AreEqual(level.Items[1], menu.FocusedNode, "typing finds content by its name");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(level.Items[3], menu.FocusedNode, "past the row the application disabled");
    }

    [TestMethod]
    public void AMenusEntriesInsideAnotherPopupKeepTheirKeysAndSubmenusAndLetTheArrowsOut()
    {
        var m = new Model();
        StackLayout button = null!, above = null!;
        using var ui = Harness.Open(() =>
        {
            Scope? owner = Scope.Current;
            button = Button("Edit").Width(80);
            return Column(button.Flyout(() => Column(
                above = Button("Above", () => { }),
                MenuContent(Entries(m), () => FlyoutBehaviour.Of(button)!.Close(), owner, step => step < 0 && above.Focus()))));
        }, 400, 600);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost popup = Level(ui, 0);
        var level = (MenuLevel)above.Parent!.Children[1].InteractionState!.Semantics!;
        level.Items[0].Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.AreEqual(above, popup.FocusedNode, "out at the start");
        level.Items[0].Focus();
        ui.Window.Press('z', KeyModifiers.None);
        Assert.AreEqual(level.Items[4], popup.FocusedNode, "type-ahead");
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "Small", "Large" }, Labels(ui, 1));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.Press(Key.Enter);
        ui.Pump();
        ControlTestSupport.Finish(ui);
        Assert.AreEqual(1, m.Zoom.Value);
        Assert.IsFalse(FlyoutBehaviour.Of(button)!.IsOpen, "choosing an entry closes the popup around it");
    }

    private sealed class MarkingMenus : FluentMenuPresenter
    {
        public Style Closed => ItemStyle;

        public Style Open => OpenItemStyle;

        public override Node Surface(ScrollViewNode scroll, ColumnLayout entries) => base.Surface(scroll, entries).MaxWidth(120).TestId("narrow");
    }

    [TestMethod]
    public void AMenusOwnPresenterAndPlacementServeItAndItsSubmenusAndAnOpenSubmenusItemStaysMarked()
    {
        var marking = new MarkingMenus();
        MenuFlyoutSubItemEntry more = MenuFlyoutSubItem("More", MenuFlyoutItem("Inner", () => { }));
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Spacer().Height(200), button = Button("File").Width(300).MenuFlyout(
            () => [more, MenuFlyoutItem("Last", () => { })],
            new MenuFlyoutOptions { Placement = FlyoutPlacement.TopEnd, Presenter = marking })), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        Assert.AreEqual(PopupSide.Above, ui.Window.Popups[0].Request.Side);
        Assert.AreEqual(PopupAlignment.Trailing, ui.Window.Popups[0].Request.Alignment);
        Assert.IsNotNull(ById(Level(ui, 0).Root!, "narrow"));
        Assert.IsFalse(more.IsOpen);

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        Assert.IsNotNull(ById(Level(ui, 1).Root!, "narrow"), "a submenu is drawn by its menu's presenter");
        Assert.IsTrue(more.IsOpen);
        Assert.AreNotEqual(marking.Closed.BackgroundValue, marking.Open.BackgroundValue);
        Assert.AreEqual(marking.Closed.HoverLayer!.BackgroundValue, marking.Open.BackgroundValue, "the look under the pointer, at rest");

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        Assert.IsFalse(more.IsOpen);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        MenuBehaviour.Of(button)!.Close();
        ui.Pump();
        ControlTestSupport.Finish(ui);
        Assert.IsFalse(more.IsOpen, "closed with the whole menu");
    }

    [TestMethod]
    public void TheMenuFlyoutAndTheContextMenuOfOneNodeAreFoundApart()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("File")
            .MenuFlyout(MenuFlyoutItem("Click", () => { }))
            .ContextMenu(MenuFlyoutItem("Context", () => { }))), 400, 400);
        Assert.IsFalse(MenuBehaviour.FlyoutOf(button)!.IsContextMenu);
        MenuBehaviour context = MenuBehaviour.ContextOf(button)!;
        Assert.IsTrue(context.IsContextMenu);
        context.OpenAt(new Point(10, 20));
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "Context" }, Labels(ui));
    }

    [TestMethod]
    public void ThePointerOverASubmenusShadowHoversTheParentsItemBeneath()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(Entries(m))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        MenuLevel level = LevelOf(Level(ui, 0));
        level.Items[4].Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        TestPopup sub = popup.Popups[0];

        // A point of the submenu's margin that lies over the parent's Delete item.
        Node delete = level.Items[5];
        Point inParent = UITest.CenterOf(delete);
        Rect placed = sub.Placement.Bounds;
        float margin = sub.Request.Margin;
        var inSub = new Point(inParent.X - placed.X + margin, inParent.Y - placed.Y + margin);
        Assert.IsLessThan(margin, inSub.X, "the point is in the submenu's margin");
        sub.Move(inSub.X, inSub.Y);
        Assert.IsTrue(delete.InteractionState!.IsHovered, "the move went to the parent menu");
    }

    [TestMethod]
    public void AHeaderNamesWhatFollowsAndTakesNoFocus()
    {
        var m = new Model();
        var heading = new Signal<string>("Clipboard");
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Edit").MenuFlyout(
        [
            MenuFlyoutHeader(Slot(() => heading.Value)),
            MenuFlyoutItem("Cut", () => m.Invoked.Add("cut")),
            MenuFlyoutItem("Copy", () => m.Invoked.Add("copy")),
        ])), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);

        TextNode header = Texts(menu.Root!).First(t => t.Content == "Clipboard");
        Assert.IsFalse(header.IsFocusable, "a header is not a tab stop");
        heading.Value = "Selection";
        ui.Pump();
        Assert.AreEqual("Selection", header.Content, "it follows state while the menu is open");
        Assert.AreEqual(level.Items[0], menu.FocusedNode, "the first item takes focus, not the header");

        ui.Window.Press(Key.FromNamed(NamedKey.ArrowUp));
        Assert.AreEqual(level.Items[1], menu.FocusedNode, "wrapping skips the header too");
    }

    private sealed class GroupedDesign : Design
    {
        public readonly GroupedMenus Grouped = new();

        public override MenuPresenter Menus => Grouped;
    }

    private sealed class GroupedMenus : MenuPresenter
    {
        public readonly List<(int Index, int Count, int Entries)> Groups = [];

        public override Node Group(ColumnLayout entries, int index, int count)
        {
            Groups.Add((index, count, entries.Children.ToArray().Length));
            return Stack(entries).Padding(2).TestId("group" + index);
        }
    }

    [TestMethod]
    public void APresenterWrapsEachGroupBetweenSeparatorsKnowingWhichAndHowManyAndTheMenuStillWorksAsOne()
    {
        var design = new GroupedDesign();
        Design previous = AppTheme.Design;
        AppTheme.Design = design;
        try
        {
            CheckGroups(design);
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }

    private static void CheckGroups(GroupedDesign design)
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Edit").MenuFlyout(
        [
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Cut", () => m.Invoked.Add("cut")),
            MenuFlyoutItem("Copy", () => m.Invoked.Add("copy")),
            MenuFlyoutSeparator(),
            MenuFlyoutSeparator(),
            MenuFlyoutHeader("Paste as"),
            MenuFlyoutItem("Text", () => m.Invoked.Add("text")),
            MenuFlyoutSeparator(),
        ])), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);

        // Empty runs between separators are no groups: two groups, counted before the first is made.
        CollectionAssert.AreEqual(new[] { (0, 2, 2), (1, 2, 1) }, design.Grouped.Groups);
        Assert.IsTrue(ById(menu.Root!, "group0")!.IsAncestorOrSelf(level.Items[0]));
        Assert.IsTrue(ById(menu.Root!, "group1")!.IsAncestorOrSelf(level.Items[2]));

        Assert.AreEqual(level.Items[0], menu.FocusedNode);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowDown));
        Assert.AreEqual(level.Items[2], menu.FocusedNode, "the arrows cross from one group to the next");
        ui.Window.Press(Key.FromNamed(NamedKey.Enter));
        CollectionAssert.AreEqual(new[] { "text" }, m.Invoked);
    }

    private sealed class SurfacedDesign : Design
    {
        public override MenuPresenter Menus { get; } = new SurfacedGroups();
    }

    /// <summary>A presenter that draws no surface of its own and gives each group one, with its own shadow.</summary>
    private sealed class SurfacedGroups : MenuPresenter
    {
        public static readonly Color Fill = Color.Hex(0x3366CC);

        public override Node Surface(ScrollViewNode scroll, ColumnLayout entries) => Stack(scroll).AlignItems(Align.Stretch);

        public override Node Group(ColumnLayout entries, int index, int count) =>
            Stack(entries).Background(Fill).Elevation(ThemeElevation.Popup).TestId("group" + index);

        public override Node Separator() => Stack().Height(2);
    }

    private static IEnumerable<Node> Descendants(Node node) => node.Children.ToArray().SelectMany(c => Descendants(c).Prepend(c));

    private static Rect ClipOf(Scene scene, uint clip) =>
        clip == 0 ? new Rect(-1e6f, -1e6f, 2e6f, 2e6f) : scene.Clips[(int)clip].Bounds;

    [TestMethod]
    public void EachGroupsOwnShadowShowsAroundItAndRowsScrolledAwayStayInTheView()
    {
        Design previous = AppTheme.Design;
        AppTheme.Design = new SurfacedDesign();
        try
        {
            var entries = new List<MenuEntry>();
            for (int g = 0; g < 4; g++)
            {
                if (g > 0)
                    entries.Add(MenuFlyoutSeparator());
                for (int i = 0; i < 8; i++)
                    entries.Add(MenuFlyoutItem($"Item {g}.{i}", () => { }));
            }

            StackLayout button = null!;
            using var ui = Harness.Open(() => Column(button = Button("Open").MenuFlyout([.. entries])), 400, 400,
                configure: p => p.Screens.Add(new TestScreen(new Rect(0, 0, 400, 400), new Rect(0, 0, 400, 400), 1)));
            ui.Window.Click(button);
            ui.Pump();
            WindowHost menu = Level(ui, 0);
            ScrollViewNode scroll = Descendants(menu.Root!).OfType<ScrollViewNode>().Single();
            Rect view = UITest.BoundsOf(scroll);
            Assert.IsGreaterThan(0f, scroll.MaxScrollOffset.Y, "the menu is taller than the screen and scrolls");

            Rect first = UITest.BoundsOf(ById(menu.Root!, "group0")!);
            Rect GroupClip()
            {
                Scene scene = menu.Scene;
                foreach (ShadowPrimitive shadow in scene.Shadows)
                {
                    if (shadow.Inset == 0 && Math.Abs(shadow.ShapeBounds.X - first.X) < 2 && Math.Abs(shadow.ShapeBounds.Y - first.Y) < 8)
                        return ClipOf(scene, shadow.Clip);
                }

                throw new AssertFailedException("the first group casts a shadow");
            }

            Rect clip = GroupClip();
            Assert.IsLessThan(first.X - 8, clip.X, "the shadow shows at the group's start");
            Assert.IsGreaterThan(first.Right + 8, clip.Right, "and at its end");
            Assert.IsLessThan(first.Y - 8, clip.Y, "and above the first group");

            scroll.ScrollTo(0, 40);
            ui.Pump();
            Scene scrolled = menu.Scene;
            int rows = 0;
            foreach (Quad quad in scrolled.Quads)
            {
                if (quad.Background != SurfacedGroups.Fill)
                    continue;
                rows++;
                Rect at = ClipOf(scrolled, quad.Clip);
                Assert.IsGreaterThanOrEqualTo(view.Y - 0.5f, at.Y, "what is scrolled away does not show above the view");
                Assert.IsLessThanOrEqualTo(view.Bottom + 0.5f, at.Bottom, "nor what is still below it");
                Assert.IsLessThan(view.X - 8, at.X, "the sides keep the room for the shadows");
            }

            Assert.IsGreaterThan(0, rows);

            scroll.ScrollTo(0, 0);
            ui.Pump();
            Assert.IsLessThan(first.Y - 8, GroupClip().Y, "back at the top, the first group's shadow shows above it again");
        }
        finally
        {
            AppTheme.Design = previous;
        }
    }
}
