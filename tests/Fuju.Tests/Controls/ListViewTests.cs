using Fuju.Input;
using Fuju.Platform;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ListViewTests
{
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
            Tick(uiCode, 70);
            uiCode.Window.Press(Key.FromCodePoint('d'));
            Finish(uiCode);
            uiCode.Window.Press(Key.FromCodePoint('l'));
            Finish(uiCode);
            Assert.AreEqual("Downloads", listCode.CurrentItem.Key);
        }

        // A repeated character adds to the text like any other, as in WinUI, a key outside the BMP (two code units) too: no
        // item starts with it twice, so the current one stays until a new search starts.
        ListItem[] deseret = [new("\U00010400a"), new("\U00010400b"), new("x")];
        var (uiDeseret, listDeseret) = Open(() => deseret, l => l.TypeAheadText(x => x.Name));
        using (uiDeseret)
        {
            uiDeseret.Window.Tab();
            Finish(uiDeseret);
            uiDeseret.Window.Press(Key.FromCodePoint(0x10400));
            Finish(uiDeseret);
            Assert.AreEqual("\U00010400b", listDeseret.CurrentItem.Key);
            uiDeseret.Window.Press(Key.FromCodePoint(0x10400));
            Finish(uiDeseret);
            Assert.AreEqual("\U00010400b", listDeseret.CurrentItem.Key);
            Tick(uiDeseret, 70);
            uiDeseret.Window.Press(Key.FromCodePoint(0x10400));
            Finish(uiDeseret);
            Assert.AreEqual("\U00010400a", listDeseret.CurrentItem.Key);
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

    private static ListItem[] Numbered(int count) => [.. Enumerable.Range(0, count).Select(i => new ListItem("Item " + i))];

    [TestMethod]
    public void ADragHeldStillNearAnEndScrollsUntilItLeavesOrTheListEnds()
    {
        ListItem[] items = Numbered(60);
        var (ui, list) = Open(() => items, l => l.OnReorder(_ => { }));
        using (ui)
        {
            var (drag, data, start) = StartRowDrag(ui, RowOf(list, "Item 1"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            Tick(ui, 10);
            Assert.AreEqual(0, list.Items.CurrentOffsetUntracked.Y, "away from the ends nothing scrolls");

            ui.Window.DragOver(new Point(100, 239), drag.AllowedEffects);
            Tick(ui, 2);
            Assert.AreEqual(0, list.Items.CurrentOffsetUntracked.Y, "nor in the first 50 ms");
            Tick(ui, 40);
            float scrolled = list.Items.CurrentOffsetUntracked.Y;
            Assert.IsGreaterThan(500f, scrolled, "one position is enough");
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(new Point(100, 185), drag.AllowedEffects));
            Tick(ui, 40);
            Assert.IsLessThan(scrolled, list.Items.CurrentOffsetUntracked.Y - scrolled, "slower further from the end");

            ui.Window.DragOver(new Point(100, 239), drag.AllowedEffects);
            Tick(ui, 200);
            Assert.AreEqual((60 * 40) - 240, list.Items.CurrentOffsetUntracked.Y);
            ui.Window.DragOver(new Point(100, 1), drag.AllowedEffects);
            Tick(ui, 10);
            ui.Window.DragLeave();
            float left = list.Items.CurrentOffsetUntracked.Y;
            Tick(ui, 10);
            Assert.AreEqual(left, list.Items.CurrentOffsetUntracked.Y, "a drag that left scrolls nothing");
            ui.Window.EndDrag(DragEffects.None);
        }
    }

    [TestMethod]
    public void ADraggedSelectedItemTakesTheSelectionAndADragOfTheContentsOwnComesFirst()
    {
        var items = new StateList<ListItem>(Numbered(5));
        ListViewReorderEventArgs<ListItem>? moved = null;
        var selected = new Signal<IReadOnlySet<string>>(new HashSet<string> { "Item 0", "Item 1", "Item 3" });
        Node grip = null!;
        var (ui, list) = Open(() => items, l => l
            .Selects(SelectionMode.Multiple, () => selected.Value, s => selected.Value = s)
            .OnReorder(e =>
            {
                moved = e;
                foreach (ListItem item in e.Items)
                    items.Remove(item);
                for (int i = 0; i < e.Items.Count; i++)
                    items.Insert(e.ItemsTargetIndex + i, e.Items[i]);
            }, canDrag: x => x.Name != "Item 3")
            .ItemContainer((x, row) =>
            {
                if (x.Name == "Item 4")
                    row.DragSource(() => new DragContent { Text = () => x.Name });
            }));
        using (ui)
        {
            var (drag, data, start) = StartRowDrag(ui, RowOf(list, "Item 1"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            DragEffects dropped = ui.Window.DropAt(RowPoint(list, "Item 4", 0.5f, 0.2f), drag.AllowedEffects);
            ui.Window.EndDrag(dropped);
            Finish(ui);
            Assert.AreEqual("Item 0 Item 1", NamesOf(moved!.Items), "in order, without the one that cannot be dragged");
            Assert.AreEqual((3, 2), (moved.TargetIndex, moved.ItemsTargetIndex));
            Assert.AreEqual("Item 2 Item 3 Item 0 Item 1 Item 4", NamesOf(items));

            var (own, _, _) = StartRowDrag(ui, RowOf(list, "Item 4"));
            Assert.AreEqual("Item 4", own.Provide(DataFormat.Text), "the row's own drag takes the place of reordering");
            ui.Window.EndDrag(DragEffects.None);
        }

        ListItem? clicked = null;
        var (inner, other) = Open(() => items, l => l.OnReorder(_ => { }).OnItemInvoked(x => clicked = x)
            .ItemContainer((x, row) => grip = x.Name == "Item 2" ? Find<TextNode>(row).DragSource(() => new DragContent { Text = () => "grip" }) : grip));
        using (inner)
        {
            Point at = UITest.CenterOf(grip);
            inner.Window.Move(at);
            inner.Window.Down(at);
            inner.Window.Up(at);
            Finish(inner);
            Assert.AreEqual("Item 2", clicked?.Name, "a click on the part still is the row's");
            inner.Window.Down(at);
            inner.Window.Move(new Point(at.X + inner.Window.DragThreshold + 2, at.Y));
            Finish(inner);
            Assert.AreEqual("grip", inner.Window.ActiveDrag!.Provide(DataFormat.Text), "the innermost part pressed starts the drag");
            inner.Window.EndDrag(DragEffects.None);
        }
    }

    [TestMethod]
    public void TheSelectionIndicatorGrowsInAndFadesOut()
    {
        ListItem[] items = SampleItems();
        var (ui, list) = Open(() => items);
        using (ui)
        {
            Color accent = ui.Host.Theme.Get(ListViewStyles.SelectionIndicator);
            (float Length, float Alpha) Bar(string name)
            {
                float top = RowPoint(list, name, 0, 0).Y;
                foreach (Quad q in ui.Scene.Quads.ToArray())
                {
                    if (q.Bounds.Width == 3 && q.Bounds.Y >= top && q.Bounds.Y < top + 40)
                        return (q.Bounds.Height, q.Background.A / accent.A);
                }

                return default;
            }

            Point at = RowPoint(list, "Downloads", 0.5f, 0.5f);
            ui.Window.Move(at);
            ui.Window.Down(at);
            ui.Window.Up(at);
            Step(ui, 4);
            (float length, float alpha) = Bar("Downloads");
            Assert.IsTrue(length is > 0 and < 16 && alpha is > 0 and < 1, $"{length} px, {alpha}");
            Finish(ui);
            Assert.AreEqual((16f, 1f), Bar("Downloads"));

            ui.Window.Down(at);
            Finish(ui);
            Assert.AreEqual((10f, 1f), Bar("Downloads"), "shorter while pressed");
            ui.Window.Up(at);
            Finish(ui);
            Assert.AreEqual((16f, 1f), Bar("Downloads"));

            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual((16f, 1f), Bar("Invoices"));
            Assert.AreEqual(default, Bar("Downloads"));
        }
    }

    [TestMethod]
    public void EntrancesPlayForAnInsertedRowAndNotForOneScrolledIntoViewWhereverInTheRowTheyAre()
    {
        var items = new StateList<ListItem>(Numbered(100));
        ListViewNode<ListItem, string> list = null!;
        using Harness ui = Harness.Open(() => Column((list = ListView(() => items, x => x.Name, x => Text(x.Name).Enter(s => s.Opacity(0)))
            .ItemContainer((_, row) => row.Enter(s => s.Opacity(0)).Exit(s => s.Opacity(0)))).Grow()).AlignItems(Align.Stretch), 300, 240);

        static float OpacityOf(Node node) => node.StyleDataOrNull!.Current.Opacity;
        items.Insert(1, new ListItem("New"));
        Assert.IsTrue(ui.Window.Frame());
        ListRowNode added = RowOf(list, "New");
        Assert.IsLessThan(1f, OpacityOf(added));
        Step(ui, 1); // The content's starts once the row, transparent at first, is painted.
        Assert.IsLessThan(1f, OpacityOf(Find<TextNode>(added)));
        Finish(ui);
        ui.Window.Scroll(new Point(50, 50), 0, 400);
        Assert.IsTrue(ui.Window.Frame());
        foreach ((int _, Node row) in list.Items.Materialized)
        {
            Assert.AreEqual(1, OpacityOf(row));
            Assert.AreEqual(1, OpacityOf(Find<TextNode>(row)));
        }

        items.RemoveAt(list.Items.FirstVisibleIndex + 1);
        Assert.IsTrue(ui.Window.Frame());
        Assert.AreEqual(1, list.Items.ExitingCount, "the row plays its exit");
    }

    [TestMethod]
    public void ADragOutTakesTheSelectionAndSaysWhatBecameOfIt()
    {
        var items = new StateList<ListItem>(Numbered(5));
        List<(string Names, DragEffects Effect)> ended = [];
        var (ui, _) = Open(() => items, l => l
            .Selects(SelectionMode.Multiple, () => new HashSet<string> { "Item 3", "Item 1" }, _ => { })
            .DragItems(dragged => new DragContent { Text = () => NamesOf(dragged) }, (dragged, result) => ended.Add((NamesOf(dragged), result.Effect)))
            .OnReorder(e =>
            {
                foreach (ListItem item in e.Items)
                    items.Remove(item);
                for (int i = 0; i < e.Items.Count; i++)
                    items.Insert(e.ItemsTargetIndex + i, e.Items[i]);
            }));
        using (ui)
        {
            ListViewNode<ListItem, string> list = ControlTestSupport.Find<ListViewNode<ListItem, string>>(ui.Host.Root!);
            var (several, _, _) = StartRowDrag(ui, RowOf(list, "Item 3"));
            Assert.AreEqual("Item 1 Item 3", several.Provide(DataFormat.Text), "in the list's order");
            ui.Window.EndDrag(DragEffects.Move);
            Finish(ui);
            var (one, _, _) = StartRowDrag(ui, RowOf(list, "Item 2"));
            Assert.AreEqual("Item 2", one.Provide(DataFormat.Text), "one that is not selected goes alone");
            ui.Window.EndDrag(DragEffects.Copy);
            Finish(ui);

            var (within, data, start) = StartRowDrag(ui, RowOf(list, "Item 1"));
            ui.Window.DragEnter(data, start, within.AllowedEffects);
            DragEffects dropped = ui.Window.DropAt(RowPoint(list, "Item 4", 0.5f, 0.85f), within.AllowedEffects);
            ui.Window.EndDrag(dropped);
            Finish(ui);
            Assert.AreEqual("Item 0 Item 2 Item 4 Item 1 Item 3", NamesOf(items));
            CollectionAssert.AreEqual(new[] { ("Item 1 Item 3", DragEffects.Move), ("Item 2", DragEffects.Copy), ("Item 1 Item 3", DragEffects.None) }, ended,
                "those put elsewhere in the list have not left it");
        }
    }

    [TestMethod]
    public void RowsInViewSlideToTheirNewPlacesWhenTheItemsChange()
    {
        var items = new StateList<ListItem>(Numbered(40));
        var (ui, list) = Open(() => items, l => l);
        using (ui)
        {
            float Top(string name) => RowOf(list, name).PointToWindow(default).Y;
            Finish(ui);
            float first = Top("Item 0");

            // An insertion pushes the others down, from where they are.
            items.Insert(1, new ListItem("New"));
            Tick(ui);
            Assert.AreEqual(first, Top("Item 0"));
            Assert.AreEqual(first + 40, Top("Item 1"), "the first frame shows it where it was");
            Assert.AreEqual(first + 40, Top("New"), "what is new is in its place");
            Assert.IsLessThan(0.1f, RowOf(list, "New").StyleDataOrNull!.Current.Opacity, "not seen before the others made room");
            Tick(ui, 3);
            float under = Top("Item 1");
            Assert.IsTrue(under > first + 40 && under < first + 80, "on its way: " + under);

            // A change on the way goes on from there.
            items.RemoveAt(1);
            Tick(ui);
            Assert.AreEqual(under, Top("Item 1"), 12f);
            Finish(ui);
            Assert.AreEqual(first + 40, Top("Item 1"));
            Assert.IsFalse(list.Items.IsSliding);

            // Two rows change places; what comes from outside the viewport comes in from there.
            items.Move(0, 2);
            Tick(ui);
            Assert.AreEqual(first, Top("Item 0"));
            Assert.AreEqual(first + 40, Top("Item 1"));
            Finish(ui);
            Assert.AreEqual((first + 80, first), (Top("Item 0"), Top("Item 1")));
            items.RemoveRange(0, 5);
            Tick(ui);
            Assert.IsGreaterThanOrEqualTo(first + 240, Top("Item 10"));
            Finish(ui);
            Assert.AreEqual(first + 200, Top("Item 10"));

            // Scrolling with the change, and reduced motion, have everything in its place at once.
            items.Insert(0, new ListItem("Shown"));
            list.Items.ScrollToIndex(10);
            Tick(ui);
            Assert.IsFalse(list.Items.IsSliding);
            list.Items.ScrollToIndex(0);
            Finish(ui);
            ui.Host.Clock.ReducesMotion = true;
            items.Insert(0, new ListItem("Still"));
            Tick(ui);
            Assert.AreEqual(first + 40, Top("Shown"));
        }
    }

    [TestMethod]
    public void OneSelectedItemIsBoundAsItsKeyOrNull()
    {
        var chosen = new Signal<string?>(null);
        ListItem[] items = Numbered(4);
        var (ui, list) = Open(() => items, l => l.Selects(() => chosen.Value, k => chosen.Value = k));
        using (ui)
        {
            Assert.IsEmpty(list.SelectedKeys);
            Point at = UITest.CenterOf(RowOf(list, "Item 1"));
            foreach (KeyModifiers modifiers in new[] { KeyModifiers.None, ui.Host.Input.PrimaryModifier })
            {
                foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
                    ui.Window.Events.OnPointer(new PointerEvent(kind, at, PointerButton.Primary) { Modifiers = modifiers, ClickCount = 1 });
                Finish(ui);
                Assert.AreEqual(modifiers == KeyModifiers.None ? "Item 1" : null, chosen.Value);
            }

            chosen.Value = "Item 2";
            CollectionAssert.AreEqual(new[] { "Item 2" }, list.SelectedKeys.ToArray());
        }
    }

    [TestMethod]
    public void AltShiftAndAnArrowMovesTheSelectedItemsAndKeepsTheCurrentOneInView()
    {
        const KeyModifiers AltShift = KeyModifiers.Alt | KeyModifiers.Shift;
        var items = new StateList<ListItem>(Numbered(20));
        var (ui, list) = Open(() => items, l => l.Selects(SelectionMode.Multiple).OnReorder(e =>
        {
            foreach (ListItem item in e.Items)
                items.Remove(item);
            for (int i = 0; i < e.Items.Count; i++)
                items.Insert(e.ItemsTargetIndex + i, e.Items[i]);
        }, canDrag: x => x.Name != "Item 9"));
        using (ui)
        {
            string First(int count) => string.Join(' ', items.Take(count).Select(x => x.Name[5..]));
            ui.Window.Press(NamedKey.Tab);
            ui.Window.Press(NamedKey.ArrowDown);
            ui.Window.Press(NamedKey.ArrowDown, KeyModifiers.Shift);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Item 1", "Item 2" }, list.SelectedKeys.ToArray());

            ui.Window.Press(NamedKey.ArrowDown, AltShift);
            Finish(ui);
            Assert.AreEqual("0 3 1 2 4", First(5));
            Assert.AreEqual("Item 2, Moved to position 4 of 20", ui.Window.Accessibility!.Announcements.Single().Message);
            ui.Window.Press(NamedKey.ArrowUp, AltShift);
            ui.Window.Press(NamedKey.ArrowUp, AltShift);
            ui.Window.Press(NamedKey.ArrowUp, AltShift);
            Finish(ui);
            Assert.AreEqual("1 2 0 3 4", First(5), "nothing is before the first");
            Assert.AreEqual("Item 2", list.CurrentItem.Key);

            for (int i = 0; i < 12; i++)
                ui.Window.Press(NamedKey.ArrowDown, AltShift);
            Finish(ui);
            Assert.AreEqual(13, items.ToList().FindIndex(x => x.Name == "Item 2"));
            Assert.AreEqual(14 * 40 - 240, list.Items.CurrentOffsetUntracked.Y, 4.01f, "the moved item is followed");

            list.MoveCurrent("Item 9");
            string before = First(20);
            int announced = ui.Window.Accessibility!.Announcements.Count;
            ui.Window.Press(NamedKey.ArrowDown, AltShift);
            Finish(ui);
            Assert.AreEqual(before, First(20), "it cannot be moved");
            Assert.HasCount(announced, ui.Window.Accessibility!.Announcements);
        }
    }
}
