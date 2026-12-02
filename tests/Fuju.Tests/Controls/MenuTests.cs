using Fuju.Testing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Menus and context menus on the fake platform: opening, keyboard, check and radio items, submenus, type-ahead, mirroring.</summary>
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
    public void TheSubmenuDelayFollowsTheSystemsMenuShowDelay()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(Entries(m))), 400, 400);
        ui.Platform.Appearance = new Platform.SystemAppearance(IsDark: false) { MenuShowDelayMilliseconds = 1500 };
        ui.Pump();
        ui.Window.Click(button);
        ui.Pump();
        TestPopup popup = ui.Window.Popups[0];
        MenuLevel level = LevelOf(Level(ui, 0));
        Point zoom = UITest.CenterOf(level.Items[4]);
        popup.Move(zoom.X, zoom.Y);
        popup.Wait(TimeSpan.FromMilliseconds(1200));
        ui.Pump();
        Assert.IsEmpty(popup.Popups, "not before the system's 1500 ms");
        popup.Wait(TimeSpan.FromMilliseconds(500));
        ui.Pump();
        Assert.HasCount(1, popup.Popups);
    }

    [TestMethod]
    public void TypeAheadMovesToTheNextMatchingItem()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Edit").MenuFlyout(Entries(m))), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        MenuLevel level = LevelOf(menu);
        ui.Window.Press(Key.FromCodePoint('c'));
        Assert.AreEqual(level.Items[1], menu.FocusedNode, "from Cut, the next item starting with 'c' is Copy");
        ui.Window.Press(Key.FromCodePoint('d'));
        Assert.AreEqual(level.Items[1], menu.FocusedNode, "'cd' matches nothing: focus stays");
        ui.Window.Popups[0].Wait(TimeSpan.FromMilliseconds(1100));
        level.Items[0].Host!.InvalidatePaint();
        ui.Pump(); // A frame, so that the window's clock has moved on.
        ui.Window.Press(Key.FromCodePoint('d'));
        Assert.AreEqual(level.Items[5], menu.FocusedNode, "after a second, a new search");
        ui.Window.Press(Key.FromCodePoint('e'));
        Assert.AreEqual(level.Items[5], menu.FocusedNode, "'de' continues on Delete");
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

    [TestMethod]
    public void TheMenuKeyShiftF10ControlClickAndALongPressOpenIt()
    {
        var m = new Model();
        StackLayout area = null!;
        int clicks = 0;
        using var ui = Harness.Open(() => Column(area = Stack(Text("Area")).Width(300).Height(200).Clickable(() => clicks++).ContextMenu(Entries(m))), 400, 400);
        area.Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ContextMenu));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreEqual(new Rect(0, 200, 0, 0), ui.Window.Popups[0].Request.Anchor, "below the start corner");
        ui.Window.Press(Key.Escape);
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.F10), KeyModifiers.Shift);
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups);
        ui.Window.Press(Key.Escape);
        ui.Pump();

        ui.Platform.PrimaryModifier = KeyModifiers.Meta;
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(20, 20), PointerButton.Primary) { Modifiers = KeyModifiers.Control });
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(20, 20), PointerButton.Primary) { Modifiers = KeyModifiers.Control });
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups, "Control-click on Apple systems");
        Assert.AreEqual(0, clicks, "and it clicks nothing");
        ui.Window.Press(Key.Escape);
        ui.Pump();
        ui.Platform.PrimaryModifier = KeyModifiers.Control;

        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, new Point(30, 30), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = 7 });
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        ui.Pump();
        Assert.HasCount(1, ui.Window.Popups, "a long press");
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, new Point(30, 30), PointerButton.Primary) { PointerType = PointerType.Touch, PointerId = 7 });
        Assert.AreEqual(0, clicks, "the long press clicks nothing when it lifts");
    }

    [TestMethod]
    public void InRightToLeftLayoutSubmenusOpenToTheLeftAndTheLeftArrowOpensThem()
    {
        var m = new Model();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("View").MenuFlyout(Entries(m))).Direction(LayoutDirection.RightToLeft), 400, 400);
        ui.Window.Click(button);
        ui.Pump();
        WindowHost menu = Level(ui, 0);
        LevelOf(menu).Items[4].Focus();
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Pump();
        Assert.HasCount(1, menu.OpenPopupHosts);
        Assert.AreEqual(PopupSide.Left, ui.Window.Popups[0].Popups[0].Placement.Side);
        ui.Window.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.Pump();
        Assert.IsEmpty(menu.OpenPopupHosts);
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
}
