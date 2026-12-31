using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TreeViewReorderTests
{
    private sealed class MutableFolder(string name, params MutableFolder[] children)
    {
        public string Name { get; } = name;

        public StateList<MutableFolder> Children { get; } = new(children);

        public override string ToString() => Name;
    }

    private static StateList<MutableFolder> SampleRoots() => new(
    [
        new MutableFolder("Documents",
            new MutableFolder("Letters", new MutableFolder("Draft")),
            new MutableFolder("Invoices")),
        new MutableFolder("Music",
            new MutableFolder("Albums"),
            new MutableFolder("Mixes")),
        new MutableFolder("Pictures"),
    ]);

    private static void ApplyMove(StateList<MutableFolder> roots, TreeViewReorderEventArgs<MutableFolder> e)
    {
        StateList<MutableFolder> src = e.HasSourceParent ? e.SourceParent!.Children : roots;
        StateList<MutableFolder> dst = e.HasTargetParent ? e.TargetParent!.Children : roots;
        if (ReferenceEquals(src, dst))
        {
            int insertIndex = e.Position == TreeViewDropPosition.Into
                ? Math.Max(0, src.Count - 1)
                : e.TargetIndex;
            src.Move(e.SourceIndex, insertIndex);
            return;
        }

        src.RemoveAt(e.SourceIndex);
        int targetIndex = e.Position == TreeViewDropPosition.Into ? dst.Count : Math.Clamp(e.TargetIndex, 0, dst.Count);
        dst.Insert(targetIndex, e.Item);
    }

    private static (Harness Ui, TreeViewNode<MutableFolder, string> Tree, StateList<MutableFolder> Roots) OpenMutable(
        Func<TreeViewNode<MutableFolder, string>, TreeViewNode<MutableFolder, string>>? configure = null,
        float width = 300,
        float height = 300)
    {
        StateList<MutableFolder> roots = SampleRoots();
        TreeViewNode<MutableFolder, string> tree = null!;
        Harness ui = Harness.Open(() =>
        {
            tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name))
                .OnReorder(e => ApplyMove(roots, e));
            if (configure is not null)
                tree = configure(tree);
            return Column(tree.Grow()).AlignItems(Align.Stretch);
        }, width, height);
        return (ui, tree, roots);
    }

    private static string Rows(TreeViewNode<MutableFolder, string> tree) =>
        string.Join(" ", Enumerable.Range(0, tree.Rows.Count).Select(i =>
            new string('.', tree.Rows[i].Depth) + (tree.Rows[i].IsPlaceholder ? "…" : tree.Rows[i].Item.Name)));

    private static TreeRowNode RowOf(TreeViewNode<MutableFolder, string> tree, string name) =>
        tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>().Single(r => ((MutableFolder)r.Item).Name == name);

    private static Point WindowPoint(Node node, float localX, float localY)
    {
        float x = localX;
        float y = localY;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static Point RowPoint(TreeViewNode<MutableFolder, string> tree, string name, float yFraction, float xFraction = 0.6f)
    {
        TreeRowNode row = RowOf(tree, name);
        return WindowPoint(row, row.Size.Width * xFraction, row.Size.Height * yFraction);
    }

    private static (IPlatformDragSource Drag, TestDragData Data, Point Start) StartRowDrag(Harness ui, TreeRowNode row)
    {
        Point start = WindowPoint(row, row.Size.Width * 0.6f, row.Size.Height * 0.5f);
        ui.Window.Move(start);
        ui.Window.Down(start);
        Finish(ui);
        ui.Window.Move(new Point(start.X + ui.Window.DragThreshold + 2, start.Y));
        Finish(ui);
        IPlatformDragSource drag = ui.Window.ActiveDrag ?? throw new AssertFailedException("Expected row drag to start.");
        var data = new TestDragData(drag);
        return (drag, data, start);
    }

    // ---- Dragging out ----

    [TestMethod]
    public void TheSelectedItemsAreDraggedOutTogetherAndStillReorder()
    {
        (string Items, DragEffects Effect)? ended = null;
        TreeViewReorderEventArgs<MutableFolder>? moved = null;
        var (ui, tree, _) = OpenMutable(t => t.Selects(SelectionMode.Multiple)
            .DragItems(items => new DragContent { Text = () => string.Join(' ', items.Select(f => f.Name)) },
                (items, result) => ended = (string.Join(' ', items.Select(f => f.Name)), result.Effect))
            .OnReorder(e => moved = e));
        using (ui)
        {
            ui.Window.Click(RowOf(tree, "Pictures"));
            Finish(ui);
            Point first = RowPoint(tree, "Documents", 0.5f);
            foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
                ui.Window.Events.OnPointer(new PointerEvent(kind, first, PointerButton.Primary) { ClickCount = 1, Modifiers = ui.Host.Input.PrimaryModifier });
            Finish(ui);

            IPlatformDragSource drag = StartRowDrag(ui, RowOf(tree, "Pictures")).Drag;
            Assert.AreEqual("Documents Pictures", drag.Provide(DataFormat.Text));
            ui.Window.EndDrag(DragEffects.Copy);
            Assert.AreEqual(("Documents Pictures", DragEffects.Copy), ended);

            (drag, TestDragData data, Point start) = StartRowDrag(ui, RowOf(tree, "Music"));
            Assert.AreEqual("Music", drag.Provide(DataFormat.Text), "not one of those selected");
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            ui.Window.EndDrag(ui.Window.DropAt(RowPoint(tree, "Documents", 0.1f), drag.AllowedEffects));
            Assert.AreEqual("Music", moved?.Item.Name);
            Assert.AreEqual(("Music", DragEffects.None), ended, "it is still in the tree");
            Assert.IsEmpty(ui.Window.Accessibility!.Announcements, "the application left it where it was");
        }
    }

    [TestMethod]
    public void OneSelectedItemIsBoundAsItsKeyOrNull()
    {
        var chosen = new Signal<string?>("Music");
        var (ui, tree, _) = OpenMutable(t => t.Selects(() => chosen.Value, k => chosen.Value = k));
        using (ui)
        {
            CollectionAssert.AreEqual(new[] { "Music" }, tree.SelectedKeys.ToArray());
            ui.Window.Click(RowOf(tree, "Pictures"));
            Finish(ui);
            Assert.AreEqual("Pictures", chosen.Value);
            chosen.Value = null;
            Assert.IsEmpty(tree.SelectedKeys);
        }
    }

    // ---- 1. Click selection decoupled from IPointerTracker ----

    [TestMethod]
    public void ClickSelectsWithModifiersAndChevronExpandsWhenOnReorderIsAttached()
    {
        MutableFolder? invoked = null;
        var (ui, tree, _) = OpenMutable(t => t.Selects(SelectionMode.Multiple).OnItemInvoked(f => invoked = f));
        using (ui)
        {
            // Short movement inside drag threshold still selects and fires OnItemInvoked without starting a drag.
            TreeRowNode music = RowOf(tree, "Music");
            Point center = WindowPoint(music, music.Size.Width * 0.6f, music.Size.Height * 0.5f);
            ui.Window.Move(center);
            ui.Window.Down(center);
            ui.Window.Move(new Point(center.X + 1, center.Y + 1));
            ui.Window.Up(new Point(center.X + 1, center.Y + 1));
            Finish(ui);

            Assert.AreEqual(0, ui.Window.BeginDragCalls);
            CollectionAssert.AreEquivalent(new[] { "Music" }, tree.SelectedKeys.ToArray());
            Assert.AreEqual("Music", invoked?.Name);

            // Shift-click range selection preserves press modifiers.
            Point docsCenter = RowPoint(tree, "Documents", 0.5f);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, docsCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.Shift,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, docsCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Documents", "Music" }, tree.SelectedKeys.ToArray());

            // Control-click toggles selection off.
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, docsCenter, PointerButton.Primary)
            {
                Modifiers = primary,
                ClickCount = 1,
            });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, docsCenter, PointerButton.Primary)
            {
                Modifiers = KeyModifiers.None,
                ClickCount = 1,
            });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Music" }, tree.SelectedKeys.ToArray());

            // Chevron click expands without selecting and without starting a drag.
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree));
            Assert.AreEqual(0, ui.Window.BeginDragCalls);
            CollectionAssert.AreEquivalent(new[] { "Music" }, tree.SelectedKeys.ToArray());

            // Tree remains a single Tab stop; rows are not individually focusable.
            Assert.IsTrue(ui.Window.Tab());
            Finish(ui);
            Assert.IsTrue(tree.IsFocused);
        }
    }

    // ---- 2. Reorder operations & target geometry ----

    [TestMethod]
    public void DragBeforeAfterIntoAndExpandedBoundaryMoveItemsCorrectly()
    {
        var events = new List<TreeViewReorderEventArgs<MutableFolder>>();
        StateList<MutableFolder> roots = null!;
        var opened = OpenMutable(t => t.OnReorder(e =>
        {
            events.Add(e);
            ApplyMove(roots, e);
        }));
        var ui = opened.Ui;
        var tree = opened.Tree;
        roots = opened.Roots;

        using (ui)
        {
            // 1. Move root Documents (0) After Pictures (2) -> targetIndex should be post-removal 2.
            var (drag1, data1, start1) = StartRowDrag(ui, RowOf(tree, "Documents"));
            Point afterPictures = RowPoint(tree, "Pictures", 0.90f);
            ui.Window.DragEnter(data1, start1, drag1.AllowedEffects);
            DragEffects over1 = ui.Window.DragOver(afterPictures, drag1.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, over1);
            DragEffects drop1 = ui.Window.DropAt(afterPictures, drag1.AllowedEffects);
            ui.Window.EndDrag(drop1);
            Finish(ui);

            Assert.AreEqual(DragEffects.Move, drop1);
            Assert.AreEqual("Music Pictures Documents", Rows(tree));
            TreeViewReorderEventArgs<MutableFolder> e1 = events[^1];
            Assert.IsFalse(e1.HasSourceParent);
            Assert.IsFalse(e1.HasTargetParent);
            Assert.AreEqual(0, e1.SourceIndex);
            Assert.AreEqual(TreeViewDropPosition.After, e1.Position);
            Assert.AreEqual("Pictures", e1.Target.Name);
            Assert.AreEqual(2, e1.TargetIndex);

            // 2. Move Pictures Into collapsed Documents.
            var (drag2, data2, start2) = StartRowDrag(ui, RowOf(tree, "Pictures"));
            Point intoDocs = RowPoint(tree, "Documents", 0.50f);
            ui.Window.DragEnter(data2, start2, drag2.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(intoDocs, drag2.AllowedEffects));
            DragEffects drop2 = ui.Window.DropAt(intoDocs, drag2.AllowedEffects);
            ui.Window.EndDrag(drop2);
            Finish(ui);

            Assert.AreEqual(DragEffects.Move, drop2);
            Assert.AreEqual("Music Documents", Rows(tree));
            TreeViewReorderEventArgs<MutableFolder> e2 = events[^1];
            Assert.AreEqual(TreeViewDropPosition.Into, e2.Position);
            Assert.IsTrue(e2.HasTargetParent);
            Assert.AreEqual("Documents", e2.TargetParent!.Name);
            Assert.AreEqual(0, e2.TargetIndex);

            // Expand Music and Documents so we can test expanded children, Into expanded parent, and boundary conversion.
            Click(ui, RowOf(tree, "Music").Plate.Chevron);
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            Assert.AreEqual("Music .Albums .Mixes Documents .Letters .Invoices .Pictures", Rows(tree));

            // 3. Hover bottom edge of expanded Music while dragging Invoices -> converts to Before Albums (TargetParent=Music, TargetIndex=0).
            var (drag3, data3, start3) = StartRowDrag(ui, RowOf(tree, "Invoices"));
            Point afterExpandedMusic = RowPoint(tree, "Music", 0.90f);
            ui.Window.DragEnter(data3, start3, drag3.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(afterExpandedMusic, drag3.AllowedEffects));
            DragEffects drop3 = ui.Window.DropAt(afterExpandedMusic, drag3.AllowedEffects);
            ui.Window.EndDrag(drop3);
            Finish(ui);

            Assert.AreEqual("Music .Invoices .Albums .Mixes Documents .Letters .Pictures", Rows(tree));
            TreeViewReorderEventArgs<MutableFolder> e3 = events[^1];
            Assert.AreEqual("Documents", e3.SourceParent!.Name);
            Assert.AreEqual(1, e3.SourceIndex);
            Assert.AreEqual("Albums", e3.Target.Name);
            Assert.AreEqual(TreeViewDropPosition.Before, e3.Position);
            Assert.AreEqual("Music", e3.TargetParent!.Name);
            Assert.AreEqual(0, e3.TargetIndex);

            // 4. Move Letters Into expanded Music -> TargetIndex equals existing child count (3).
            var (drag4, data4, start4) = StartRowDrag(ui, RowOf(tree, "Letters"));
            Point intoMusic = RowPoint(tree, "Music", 0.50f);
            ui.Window.DragEnter(data4, start4, drag4.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(intoMusic, drag4.AllowedEffects));
            DragEffects drop4 = ui.Window.DropAt(intoMusic, drag4.AllowedEffects);
            ui.Window.EndDrag(drop4);
            Finish(ui);

            Assert.AreEqual("Music .Invoices .Albums .Mixes .Letters Documents .Pictures", Rows(tree));
            Assert.AreEqual(3, events[^1].TargetIndex);

            // 5. Move Pictures out of Documents to the empty area below the last row -> promotes to root after Documents.
            TreeRowNode pictures = RowOf(tree, "Pictures");
            Point belowTree = WindowPoint(pictures, pictures.Size.Width * 0.5f, pictures.Size.Height + 16);
            var (drag5, data5, start5) = StartRowDrag(ui, pictures);
            ui.Window.DragEnter(data5, start5, drag5.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(belowTree, drag5.AllowedEffects));
            DragEffects drop5 = ui.Window.DropAt(belowTree, drag5.AllowedEffects);
            ui.Window.EndDrag(drop5);
            Finish(ui);

            Assert.AreEqual("Music .Invoices .Albums .Mixes .Letters Documents Pictures", Rows(tree));
            TreeViewReorderEventArgs<MutableFolder> e5 = events[^1];
            Assert.IsFalse(e5.HasTargetParent);
            Assert.AreEqual("Documents", e5.Target.Name);
            Assert.AreEqual(TreeViewDropPosition.After, e5.Position);
            Assert.AreEqual(2, e5.TargetIndex);
        }
    }

    // ---- 3. Refusal rules (self, descendant, no-op) ----

    [TestMethod]
    public void InvalidAndNoOpDropsAreRefusedWithoutCallingReorder()
    {
        int dropCount = 0;
        StateList<MutableFolder> roots = null!;
        var opened = OpenMutable(t => t.OnReorder(e =>
        {
            dropCount++;
            ApplyMove(roots, e);
        }));
        var ui = opened.Ui;
        var tree = opened.Tree;
        roots = opened.Roots;

        using (ui)
        {
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            Click(ui, RowOf(tree, "Letters").Plate.Chevron);
            // Documents .Letters ..Draft .Invoices Music Pictures
            Assert.AreEqual("Documents .Letters ..Draft .Invoices Music Pictures", Rows(tree));

            // Drag expanded Documents over self, direct child Letters, and grandchild Draft -> all refused.
            var (dragDocs, dataDocs, startDocs) = StartRowDrag(ui, RowOf(tree, "Documents"));
            ui.Window.DragEnter(dataDocs, startDocs, dragDocs.AllowedEffects);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Documents", 0.50f), dragDocs.AllowedEffects));
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Letters", 0.10f), dragDocs.AllowedEffects));
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Draft", 0.50f), dragDocs.AllowedEffects));
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Draft", 0.90f), dragDocs.AllowedEffects));
            // Hovering Before Music (sibling right after Documents) is also a no-op -> refused.
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Music", 0.10f), dragDocs.AllowedEffects));
            Assert.AreEqual(DragEffects.None, ui.Window.DropAt(RowPoint(tree, "Letters", 0.50f), dragDocs.AllowedEffects));
            ui.Window.EndDrag(DragEffects.None);
            Finish(ui);
            Assert.AreEqual(0, dropCount);

            // Drag child Invoices onto Into its own current parent Documents -> refused.
            var (dragInv, dataInv, startInv) = StartRowDrag(ui, RowOf(tree, "Invoices"));
            ui.Window.DragEnter(dataInv, startInv, dragInv.AllowedEffects);
            // Bottom edge of Documents converts to Before Letters (Documents' first child), moving Invoices before Letters -> allowed.
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(RowPoint(tree, "Documents", 0.90f), dragInv.AllowedEffects));
            // Bottom edge of expanded Letters converts to Before Draft (moving Invoices into Letters -> allowed).
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(RowPoint(tree, "Letters", 0.90f), dragInv.AllowedEffects));
            ui.Window.EndDrag(DragEffects.None);

            // Once Letters is collapsed, After Letters is a no-op for Invoices (Invoices immediately follows Letters).
            Click(ui, RowOf(tree, "Letters").Plate.Chevron);
            (dragInv, dataInv, startInv) = StartRowDrag(ui, RowOf(tree, "Invoices"));
            ui.Window.DragEnter(dataInv, startInv, dragInv.AllowedEffects);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Letters", 0.90f), dragInv.AllowedEffects));
            ui.Window.EndDrag(DragEffects.None);

            // Drag Letters (first child of Documents): center of Documents refuses Into own parent (2-zone bottom half becomes Before Letters -> no-op).
            var (dragLetters, dataLetters, startLetters) = StartRowDrag(ui, RowOf(tree, "Letters"));
            ui.Window.DragEnter(dataLetters, startLetters, dragLetters.AllowedEffects);
            Assert.AreEqual(DragEffects.None, ui.Window.DragOver(RowPoint(tree, "Documents", 0.75f), dragLetters.AllowedEffects));
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(RowPoint(tree, "Documents", 0.15f), dragLetters.AllowedEffects));
            ui.Window.EndDrag(DragEffects.None);
            Assert.AreEqual(0, dropCount);
        }
    }

    [TestMethod]
    public void ADragHeldOverACollapsedItemExpandsItAfterASecondAndOneAtTheEndScrolls()
    {
        var (ui, tree, _) = OpenMutable();
        using (ui)
        {
            var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "Music"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            ui.Window.DragOver(RowPoint(tree, "Documents", 0.5f), drag.AllowedEffects);
            int collapsed = tree.Rows.Count;
            Tick(ui, 55);
            Assert.AreEqual(collapsed, tree.Rows.Count);
            Tick(ui, 10);
            Assert.IsGreaterThan(collapsed, tree.Rows.Count, "Documents is expanded");
            ui.Window.DragLeave();
            ui.Window.EndDrag(DragEffects.None);

            tree.Height(60);
            Finish(ui);
            var (again, _, from) = StartRowDrag(ui, RowOf(tree, "Documents"));
            ui.Window.DragEnter(data, from, again.AllowedEffects);
            ui.Window.DragOver(WindowPoint(tree, 100, 58), again.AllowedEffects);
            Tick(ui, 20);
            Assert.IsGreaterThan(0f, tree.Rows.CurrentOffsetUntracked.Y);
            ui.Window.EndDrag(DragEffects.None);
        }
    }

    [TestMethod]
    public void ADraggedSelectionMovesOnceEachWithoutWhatItsMembersCarry()
    {
        MutableFolder a = new("a"), b = new("b"), c = new("c"), d = new("d");
        MutableFolder[] roots = [a, b, c, d];
        a.Children.Add(new MutableFolder("a1"));
        TreeViewReorderEventArgs<MutableFolder>? moved = null;
        TreeViewNode<MutableFolder, string> tree = null!;
        IReadOnlySet<string> selected = new HashSet<string> { "a", "a1", "c" };
        using Harness ui = Harness.Open(() => Column((tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name))
            .Selects(SelectionMode.Multiple, () => selected, _ => { })
            .OnReorder(e => moved = e)).Height(300)).AlignItems(Align.Stretch), 300, 320);
        tree.Rows.SetExpanded(a, true);
        Finish(ui);

        var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "c"));
        ui.Window.DragEnter(data, start, drag.AllowedEffects);
        ui.Window.EndDrag(ui.Window.DropAt(RowPoint(tree, "d", 0.9f), drag.AllowedEffects));
        Assert.AreEqual("a c", string.Join(" ", moved!.Items.Select(f => f.Name)), "a1 goes with a");
        Assert.AreEqual((3, 2), (moved.TargetIndex, moved.ItemsTargetIndex));
        Finish(ui);

        (drag, data, start) = StartRowDrag(ui, RowOf(tree, "c"));
        ui.Window.DragEnter(data, start, drag.AllowedEffects);
        ui.Window.EndDrag(ui.Window.DropAt(RowPoint(tree, "a", 0.5f), drag.AllowedEffects));
        Assert.AreEqual(TreeViewDropPosition.Into, moved.Position);
        Assert.AreEqual("a1", string.Join(" ", moved.Items.Where(f => f.Name != "c").Select(f => f.Name)), "a cannot go into itself");
    }

    [TestMethod]
    public void ListsOfTheApplicationsOwnRowsReorderToo()
    {
        MutableFolder a = new("a"), b = new("b"), c = new("c");
        var roots = new StateList<MutableFolder>([a, b, c]);
        ListViewReorderEventArgs<MutableFolder>? flat = null;
        TreeViewReorderEventArgs<MutableFolder>? nested = null;
        var parts = new Dictionary<string, Node>();
        using Harness ui = Harness.Open(() => Column(
            List(() => roots, f => f.Name, f => parts["list-" + f.Name] = Text(f.Name).Height(40)).OnReorder(e => flat = e).Height(150),
            HierarchyList(() => roots, f => f.Name, f => f.Children, r => parts["tree-" + r.Item.Name] = Text(r.Item.Name).Height(40)).OnReorder(e => nested = e).Height(150)).AlignItems(Align.Stretch), 300, 320);

        void Drag(string from, string to, float fraction)
        {
            Node source = parts[from], target = parts[to];
            Point start = UITest.CenterOf(source);
            ui.Window.Move(start);
            ui.Window.Down(start);
            ui.Window.Move(new Point(start.X + ui.Window.DragThreshold + 2, start.Y));
            IPlatformDragSource drag = ui.Window.ActiveDrag!;
            ui.Window.DragEnter(new TestDragData(drag), start, drag.AllowedEffects);
            ui.Window.EndDrag(ui.Window.DropAt(WindowPoint(target, 50, 40 * fraction), drag.AllowedEffects));
            Finish(ui);
        }

        Drag("list-a", "list-c", 0.9f);
        Assert.AreEqual((0, 2, "a"), (flat!.SourceIndex, flat.TargetIndex, flat.Items.Single().Name));
        Drag("tree-a", "tree-b", 0.5f);
        Assert.AreEqual((TreeViewDropPosition.Into, "b"), (nested!.Position, nested.TargetParent!.Name));
    }

    [TestMethod]
    public void AltShiftAndAnArrowMovesAnItemAmongItsSiblingsAndCollapsesIt()
    {
        const KeyModifiers AltShift = KeyModifiers.Alt | KeyModifiers.Shift;
        var (ui, tree, roots) = OpenMutable();
        using (ui)
        {
            tree.Rows.SetExpanded(roots[0], true);
            tree.Rows.SetExpanded(roots[1], true);
            Finish(ui);
            ui.Window.Press(NamedKey.Tab);
            ui.Window.Press(NamedKey.ArrowDown, AltShift);
            Finish(ui);
            Assert.AreEqual("Music .Albums .Mixes Documents Pictures", Rows(tree));

            tree.MoveCurrent("Mixes");
            ui.Window.Press(NamedKey.ArrowDown, AltShift);
            Finish(ui);
            Assert.AreEqual("Music .Albums .Mixes Documents Pictures", Rows(tree), "it is the last of its siblings");
            ui.Window.Press(NamedKey.ArrowUp, AltShift);
            Finish(ui);
            Assert.AreEqual("Music .Mixes .Albums Documents Pictures", Rows(tree));
            Assert.AreEqual("Mixes", tree.CurrentItem.Key);

            var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "Albums"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            ui.Window.EndDrag(ui.Window.DropAt(RowPoint(tree, "Documents", 0.5f), drag.AllowedEffects));
            Finish(ui);
            Assert.AreEqual("Music .Mixes Documents Pictures", Rows(tree), "into a collapsed item");
            Assert.AreEqual(
                "Documents, Moved to position 2 of 3|Mixes, Moved to position 1 of 2|Albums, Moved to position 3 of 3",
                string.Join('|', ui.Window.Accessibility!.Announcements.Select(a => a.Message)));
        }
    }
}
