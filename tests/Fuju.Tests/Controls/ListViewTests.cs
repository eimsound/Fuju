using System.Globalization;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ListViewTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    private sealed class ListItem(string name, string code = "")
    {
        public string Name { get; } = name;

        public string Code { get; } = code.Length > 0 ? code : name;

        public override string ToString() => Name;
    }

    private static ListItem[] SampleItems() =>
    [
        new("Documents", "docs"),
        new("Downloads", "dl"),
        new("Invoices", "inv"),
        new("Music", "mus"),
        new("Mixes", "mix"),
        new("Pictures", "pic"),
    ];

    private static (Harness Ui, ListViewNode<ListItem, string> List) Open(
        Func<IEnumerable<ListItem>> items,
        Func<ListViewNode<ListItem, string>, ListViewNode<ListItem, string>>? configure = null,
        Orientation orientation = Orientation.Vertical,
        float width = 300,
        float height = 240)
    {
        ListViewNode<ListItem, string> list = null!;
        Harness ui = Harness.Open(() =>
        {
            list = ListView(items, x => x.Name, x => Text(x.Name), orientation);
            if (configure is not null)
                list = configure(list);
            return Column(list.Grow()).AlignItems(Align.Stretch);
        }, width, height);
        return (ui, list);
    }

    private static ListRowNode RowOf(ListViewNode<ListItem, string> list, string name) =>
        list.Items.Materialized.Select(m => m.Node).OfType<ListRowNode>().Single(r => ((ListItem)r.Item).Name == name);

    private static Point WindowPoint(Node node, float x, float y)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static Point RowPoint(ListViewNode<ListItem, string> list, string name, float xFraction, float yFraction)
    {
        ListRowNode row = RowOf(list, name);
        return WindowPoint(row, row.Size.Width * xFraction, row.Size.Height * yFraction);
    }

    private static (IPlatformDragSource Drag, TestDragData Data, Point Start) StartRowDrag(Harness ui, ListRowNode row)
    {
        Point start = WindowPoint(row, row.Size.Width * 0.5f, row.Size.Height * 0.5f);
        ui.Window.Move(start);
        ui.Window.Down(start);
        Finish(ui);
        ui.Window.Move(new Point(start.X + ui.Window.DragThreshold + 2, start.Y));
        Finish(ui);
        IPlatformDragSource drag = ui.Window.ActiveDrag ?? throw new AssertFailedException("Expected row drag to start.");
        return (drag, new TestDragData(drag), start);
    }

    private static string NamesOf(IEnumerable<ListItem> items) => string.Join(" ", items.Select(x => x.Name));

    [TestMethod]
    public void VirtualizesLargeCollectionsMovesCurrentIntoViewAndScrollsAllocationFree()
    {
        ListItem[] many = Enumerable.Range(0, 5000)
            .Select(i => new ListItem("Item " + i.ToString(CultureInfo.InvariantCulture)))
            .ToArray();

        var (ui, list) = Open(() => many);
        using (ui)
        {
            Assert.AreEqual(5000, list.Items.Count);
            Assert.IsLessThan(20, list.Items.MaterializedCount, "Only the visible viewport plus buffer rows should materialize.");
            Assert.AreEqual(ListViewNode.DefaultItemHeight, RowOf(list, "Item 0").Size.Height);

            list.MoveCurrent("Item 3000");
            Finish(ui);
            Assert.IsTrue(list.CurrentItem.HasItem);
            Assert.AreEqual("Item 3000", list.CurrentItem.Key);
            Assert.AreEqual("Item 3000", ((ListItem)RowOf(list, "Item 3000").Item).Name);

            ui.Window.Scroll(100, 100, 0, 15);
            Finish(ui);
            long bytes = Allocations(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    ui.Window.Scroll(100, 100, 0, 10);
                    ui.Window.Frame();
                    ui.Window.Scroll(100, 100, 0, -10);
                    ui.Window.Frame();
                }
            }, warmups: 10);
            Assert.AreEqual(0, bytes);
        }
    }

    [TestMethod]
    public void SelectionModesSingleMultipleNoneAndBoundSelectionWork()
    {
        ListItem[] items = SampleItems();
        ListItem? lastInvoked = null;
        var (ui, list) = Open(() => items, l => l.Selects(SelectionMode.Multiple).OnItemInvoked(x => lastInvoked = x));
        using (ui)
        {
            Click(ui, RowOf(list, "Documents"));
            CollectionAssert.AreEquivalent(new[] { "Documents" }, list.SelectedKeys.ToArray());
            Assert.AreEqual("Documents", lastInvoked?.Name);

            // Shift-click extends range from anchor.
            lastInvoked = null;
            Point musicCenter = RowPoint(list, "Music", 0.5f, 0.5f);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, musicCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.Shift,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, musicCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Documents", "Downloads", "Invoices", "Music" }, list.SelectedKeys.ToArray());
            Assert.IsNull(lastInvoked, "Range selection click does not fire OnItemInvoked.");

            // Control-click toggles item off without invoking.
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            Point invCenter = RowPoint(list, "Invoices", 0.5f, 0.5f);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, invCenter, PointerButton.Primary)
            {
                Modifiers = primary,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, invCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Documents", "Downloads", "Music" }, list.SelectedKeys.ToArray());
            Assert.IsNull(lastInvoked);

            // Ctrl+A selects all in Multiple mode.
            ui.Window.Tab();
            Finish(ui);
            ui.Window.Press(Key.FromCodePoint('a'), primary);
            Finish(ui);
            Assert.HasCount(items.Length, list.SelectedKeys);

            // Switching to Single constrains subsequent clicks/Shift-clicks to at most one item.
            list.SelectionKind = SelectionMode.Single;
            Click(ui, RowOf(list, "Documents"));
            Point picCenter = RowPoint(list, "Pictures", 0.5f, 0.5f);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, picCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.Shift,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, picCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Pictures" }, list.SelectedKeys.ToArray());

            // Switching to None leaves existing selection alone and ignores selection clicks/Ctrl+A while still invoking and moving CurrentItem.
            list.SelectionKind = SelectionMode.None;
            Click(ui, RowOf(list, "Downloads"));
            CollectionAssert.AreEquivalent(new[] { "Pictures" }, list.SelectedKeys.ToArray());
            Assert.AreEqual("Downloads", lastInvoked?.Name, "None selection mode still invokes clicked item.");
            Assert.AreEqual("Downloads", list.CurrentItem.Key);
            ui.Window.Press(Key.FromCodePoint('a'), primary);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Pictures" }, list.SelectedKeys.ToArray());
        }

        // Bound selection round-trips through external state.
        var externalSelected = new Signal<IReadOnlySet<string>>(new HashSet<string> { "Music" });
        ListViewNode<ListItem, string> bound = null!;
        using var uiBound = Harness.Open(() => Column((bound = ListView(() => items, x => x.Name, x => Text(x.Name))
            .Selects(SelectionMode.Multiple, () => externalSelected.Value, s => externalSelected.Value = s)).Grow()).AlignItems(Align.Stretch),
            width: 300, height: 240);
        CollectionAssert.AreEquivalent(new[] { "Music" }, bound.SelectedKeys.ToArray());
        Click(uiBound, RowOf(bound, "Downloads"));
        CollectionAssert.AreEquivalent(new[] { "Downloads" }, externalSelected.Value.ToArray());
    }

    [TestMethod]
    public void VerticalHorizontalAndRtlKeyboardNavigationAndInvokeWork()
    {
        ListItem[] items = SampleItems();
        ListItem? invoked = null;
        var (ui, list) = Open(() => items, l => l.Selects(SelectionMode.Multiple).OnItemInvoked(x => invoked = x), height: 160);
        using (ui)
        {
            Assert.IsTrue(ui.Window.Tab());
            Finish(ui);
            Assert.IsTrue(list.IsFocused);
            Assert.AreEqual("Documents", list.CurrentItem.Key);

            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual("Downloads", list.CurrentItem.Key);
            CollectionAssert.AreEquivalent(new[] { "Downloads" }, list.SelectedKeys.ToArray());

            PressKey(ui, NamedKey.End);
            Assert.AreEqual("Pictures", list.CurrentItem.Key);
            CollectionAssert.AreEquivalent(new[] { "Pictures" }, list.SelectedKeys.ToArray());

            PressKey(ui, NamedKey.Home);
            Assert.AreEqual("Documents", list.CurrentItem.Key);

            PressKey(ui, NamedKey.PageDown);
            string afterPageDown = list.CurrentItem.Key;
            Assert.AreNotEqual("Documents", afterPageDown);

            PressKey(ui, NamedKey.PageUp);
            Assert.AreEqual("Documents", list.CurrentItem.Key);

            // Ctrl+Arrow moves current without altering selection until Space.
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            PressKey(ui, NamedKey.ArrowDown, primary);
            Assert.AreEqual("Downloads", list.CurrentItem.Key);
            CollectionAssert.AreEquivalent(new[] { "Documents" }, list.SelectedKeys.ToArray());

            ui.Window.Press(Key.Space, primary);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Documents", "Downloads" }, list.SelectedKeys.ToArray());
            Assert.IsNull(invoked);

            // Shift+Arrow extends selection range.
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { "Downloads", "Invoices" }, list.SelectedKeys.ToArray());

            // Enter invokes the current item.
            PressKey(ui, NamedKey.Enter);
            Assert.AreEqual("Invoices", invoked?.Name);
        }

        // Horizontal LTR and RTL navigation.
        ListViewNode<ListItem, string> horiz = null!;
        using var uiHoriz = Harness.Open(
            () => Row((horiz = ListView(() => items, x => x.Name, x => Text(x.Name), Orientation.Horizontal)
                .ItemHeight(90)
                .Height(56)).Grow()).AlignItems(Align.Stretch),
            width: 300, height: 100);
        uiHoriz.Window.Tab();
        Finish(uiHoriz);
        PressKey(uiHoriz, NamedKey.ArrowRight);
        Assert.AreEqual("Downloads", horiz.CurrentItem.Key);
        PressKey(uiHoriz, NamedKey.ArrowLeft);
        Assert.AreEqual("Documents", horiz.CurrentItem.Key);

        horiz.Direction(LayoutDirection.RightToLeft);
        Finish(uiHoriz);
        PressKey(uiHoriz, NamedKey.ArrowLeft);
        Assert.AreEqual("Downloads", horiz.CurrentItem.Key, "Horizontal RTL ArrowLeft advances forward.");
        PressKey(uiHoriz, NamedKey.ArrowRight);
        Assert.AreEqual("Documents", horiz.CurrentItem.Key, "Horizontal RTL ArrowRight moves backward.");
    }

    [TestMethod]
    public void TypeAheadMatchesPrefixesWrapsAroundAndHonoursCustomText()
    {
        ListItem[] items = SampleItems();
        var (ui, list) = Open(() => items, l => l.TypeAheadText(x => x.Name));
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);

            ui.Window.Press(Key.FromCodePoint('m'));
            Finish(ui);
            Assert.AreEqual("Music", list.CurrentItem.Key);

            ui.Window.Press(Key.FromCodePoint('i'));
            Finish(ui);
            Assert.AreEqual("Mixes", list.CurrentItem.Key);

            // Waiting past TypeAheadTimeout starts a new query and wraps around.
            Tick(ui, 70);
            ui.Window.Press(Key.FromCodePoint('i'));
            Finish(ui);
            Assert.AreEqual("Invoices", list.CurrentItem.Key);
        }

        var (uiCode, listCode) = Open(() => items, l => l.TypeAheadText(x => x.Code));
        using (uiCode)
        {
            uiCode.Window.Tab();
            Finish(uiCode);
            uiCode.Window.Press(Key.FromCodePoint('p'));
            Finish(uiCode);
            Assert.AreEqual("Pictures", listCode.CurrentItem.Key);
            uiCode.Window.Press(Key.FromCodePoint('d'));
            Finish(uiCode);
            Tick(uiCode, 70);
            uiCode.Window.Press(Key.FromCodePoint('d'));
            Finish(uiCode);
            uiCode.Window.Press(Key.FromCodePoint('l'));
            Finish(uiCode);
            Assert.AreEqual("Downloads", listCode.CurrentItem.Key);
        }
    }

    [TestMethod]
    public void DragReorderMovesItemsValidatesPredicatesPaintsIndicatorAndPreservesShortClicks()
    {
        var items = new StateList<ListItem>(
        [
            new("Alpha"),
            new("Beta"),
            new("Gamma"),
            new("Pinned"),
        ]);
        var events = new List<ListViewReorderEventArgs<ListItem>>();
        ListItem? invoked = null;

        var (ui, list) = Open(
            () => items,
            l => l.Selects(SelectionMode.Single)
                .OnItemInvoked(x => invoked = x)
                .OnReorder(
                    e =>
                    {
                        events.Add(e);
                        items.RemoveAt(e.SourceIndex);
                        items.Insert(e.TargetIndex, e.Item);
                    },
                    canDrag: x => x.Name != "Pinned",
                    canDrop: e => e.Target.Name != "Pinned"));

        using (ui)
        {
            // 1. Short move within DragThreshold clicks & selects without starting drag.
            ListRowNode beta = RowOf(list, "Beta");
            Point center = WindowPoint(beta, beta.Size.Width * 0.5f, beta.Size.Height * 0.5f);
            ui.Window.Move(center);
            ui.Window.Down(center);
            ui.Window.Move(new Point(center.X + 1, center.Y + 1));
            ui.Window.Up(new Point(center.X + 1, center.Y + 1));
            Finish(ui);
            Assert.AreEqual(0, ui.Window.BeginDragCalls);
            Assert.AreEqual("Beta", invoked?.Name);
            CollectionAssert.AreEquivalent(new[] { "Beta" }, list.SelectedKeys.ToArray());

            // Deselect Beta so SelectionIndicator accent doesn't collide when checking the 2 px DropIndicator quad.
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, center, PointerButton.Primary)
            {
                Modifiers = primary,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, center, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            Assert.IsEmpty(list.SelectedKeys);

            // 2. Drag Alpha (index 0) after Gamma (index 2) -> post-removal TargetIndex 2.
            var (drag1, data1, start1) = StartRowDrag(ui, RowOf(list, "Alpha"));
            Point afterGamma = RowPoint(list, "Gamma", 0.5f, 0.85f);
            ui.Window.DragEnter(data1, start1, drag1.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(afterGamma, drag1.AllowedEffects));
            Finish(ui);

            Color dropColor = ui.Host.Theme.Get(ListViewStyles.DropIndicator);
            Assert.IsTrue(
                ui.Scene.Quads.ToArray().Any(q => q.Background == dropColor && q.Bounds.Height == 2f),
                "Drop indicator line should paint while hovering a valid target.");
            AssertSameAsFullRepaint(ui, "vertical-drop-indicator");

            // Dropping before Beta (source + 1) is an adjacent no-op.
            Point beforeBeta = RowPoint(list, "Beta", 0.5f, 0.15f);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(beforeBeta, drag1.AllowedEffects));

            // Dropping onto Pinned is rejected by canDrop.
            Point beforePinned = RowPoint(list, "Pinned", 0.5f, 0.15f);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(beforePinned, drag1.AllowedEffects));

            // Complete valid drop after Gamma.
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(afterGamma, drag1.AllowedEffects));
            DragEffects dropped = ui.Window.DropAt(afterGamma, drag1.AllowedEffects);
            ui.Window.EndDrag(dropped);
            Finish(ui);

            Assert.AreEqual(DragEffects.Move, dropped);
            Assert.AreEqual("Beta Gamma Alpha Pinned", NamesOf(items));
            Assert.HasCount(1, events);
            Assert.AreEqual(0, events[0].SourceIndex);
            Assert.AreEqual("Gamma", events[0].Target.Name);
            Assert.AreEqual(ListViewDropPosition.After, events[0].Position);
            Assert.AreEqual(2, events[0].TargetIndex);
            Assert.IsFalse(
                ui.Scene.Quads.ToArray().Any(q => q.Background == dropColor && q.Bounds.Height == 2f),
                "Drop indicator must clear after drop.");

            // 3. Drag Alpha up before Beta -> SourceIndex 2, TargetIndex 0, Position Before.
            var (drag2, data2, start2) = StartRowDrag(ui, RowOf(list, "Alpha"));
            Point beforeBeta2 = RowPoint(list, "Beta", 0.5f, 0.15f);
            ui.Window.DragEnter(data2, start2, drag2.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(beforeBeta2, drag2.AllowedEffects));
            DragEffects drop2 = ui.Window.DropAt(beforeBeta2, drag2.AllowedEffects);
            ui.Window.EndDrag(drop2);
            Finish(ui);

            Assert.AreEqual("Alpha Beta Gamma Pinned", NamesOf(items));
            Assert.AreEqual(ListViewDropPosition.Before, events[1].Position);
            Assert.AreEqual(0, events[1].TargetIndex);

            // 4. Pinned cannot start a drag (canDrag returns false).
            int callsBefore = ui.Window.BeginDragCalls;
            ListRowNode pinned = RowOf(list, "Pinned");
            Point pinnedStart = WindowPoint(pinned, pinned.Size.Width * 0.5f, pinned.Size.Height * 0.5f);
            ui.Window.Move(pinnedStart);
            ui.Window.Down(pinnedStart);
            ui.Window.Move(new Point(pinnedStart.X + ui.Window.DragThreshold + 4, pinnedStart.Y));
            Finish(ui);
            ui.Window.Up(new Point(pinnedStart.X + ui.Window.DragThreshold + 4, pinnedStart.Y));
            Finish(ui);
            Assert.AreEqual(callsBefore, ui.Window.BeginDragCalls);
        }

        // Horizontal RTL reorder: After Gamma means visually left of Gamma (< 0.5 xFraction).
        var rtlItems = new StateList<ListItem>([new("One"), new("Two"), new("Three")]);
        ListViewNode<ListItem, string> rtlList = null!;
        using var uiRtl = Harness.Open(
            () => Row((rtlList = ListView(() => rtlItems, x => x.Name, x => Text(x.Name), Orientation.Horizontal)
                .ItemHeight(80)
                .Height(56)
                .Direction(LayoutDirection.RightToLeft)
                .OnReorder(e =>
                {
                    rtlItems.RemoveAt(e.SourceIndex);
                    rtlItems.Insert(e.TargetIndex, e.Item);
                })).Grow()).AlignItems(Align.Stretch),
            width: 300, height: 100);

        var (dragRtl, dataRtl, startRtl) = StartRowDrag(uiRtl, RowOf(rtlList, "One"));
        Point leftOfThree = RowPoint(rtlList, "Three", 0.15f, 0.5f);
        uiRtl.Window.DragEnter(dataRtl, startRtl, dragRtl.AllowedEffects);
        Assert.AreEqual(DragEffects.Move, uiRtl.Window.DragOver(leftOfThree, dragRtl.AllowedEffects));
        DragEffects dropRtl = uiRtl.Window.DropAt(leftOfThree, dragRtl.AllowedEffects);
        uiRtl.Window.EndDrag(dropRtl);
        Finish(uiRtl);
        Assert.AreEqual("Two Three One", NamesOf(rtlItems));
    }

    [TestMethod]
    public void AccessibilityExposesListItemsPositionInSetAndSelectionAction()
    {
        ListItem[] items = SampleItems();
        var (ui, list) = Open(() => items, l => l.Selects(SelectionMode.Multiple));
        using (ui)
        {
            SemanticTree tree = ui.Host.Semantics!;
            tree.Activate();
            ui.Settle();

            SemanticRecord listRecord = FindElement(tree, SemanticRole.List);
            Assert.AreNotEqual(0, (int)(listRecord.Properties.Flags & SemanticFlags.Multiselectable));

            SemanticRecord docs = FindElement(tree, SemanticRole.ListItem, "Documents");
            Assert.AreEqual(1, docs.Properties.PositionInSet);
            Assert.AreEqual(items.Length, docs.Properties.SizeOfSet);
            Assert.AreEqual(SemanticProperties.False, docs.Properties.Selected);

            tree.Perform(docs.Id, new SemanticActionRequest(SemanticAction.Click));
            ui.Settle();

            CollectionAssert.AreEquivalent(new[] { "Documents" }, list.SelectedKeys.ToArray());
            docs = FindElement(ui.Host.Semantics!, SemanticRole.ListItem, "Documents");
            Assert.AreEqual(SemanticProperties.True, docs.Properties.Selected);
        }
    }

    [TestMethod]
    public void RendersLightDarkHighContrastAndRtlConsistentWithFullRepaint()
    {
        ListItem[] items = SampleItems();
        var variant = new Signal<ThemeVariant>(ThemeVariant.Light);
        ListViewNode<ListItem, string> list = null!;

        using var ui = Harness.Open(
            () => Column((list = ListView(() => items, x => x.Name, x => Text(x.Name)).Selects(SelectionMode.Multiple)).Grow())
                .AlignItems(Align.Stretch)
                .Theme(() => variant.Value),
            width: 300, height: 240);

        Click(ui, RowOf(list, "Documents"));
        AssertSameAsFullRepaint(ui, "light-selected");

        Hover(ui, RowOf(list, "Downloads"));
        AssertSameAsFullRepaint(ui, "light-hovered");

        ui.Window.Tab();
        Finish(ui);
        AssertSameAsFullRepaint(ui, "light-focus-visible");

        variant.Value = ThemeVariant.Dark;
        Finish(ui);
        AssertSameAsFullRepaint(ui, "dark-selected");

        list.Direction(LayoutDirection.RightToLeft);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "dark-rtl");

        ThemeMode previous = AppTheme.Mode;
        try
        {
            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            AssertSameAsFullRepaint(ui, "high-contrast");
        }
        finally
        {
            AppTheme.Mode = previous;
        }
    }
}
