using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TreeViewReorderTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    private sealed class MutableFolder(string name, params MutableFolder[] children)
    {
        public string Name { get; } = name;

        public StateList<MutableFolder> Children { get; } = new(children);

        public override string ToString() => Name;
    }

    private sealed class ValueNode(int id, params int[] childIds)
    {
        public int Id { get; } = id;

        public StateList<int> Children { get; } = new(childIds);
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

    private static (IPlatformDragSource Drag, TestDragData Data, Point Start) StartRowDrag(Harness ui, TreeRowNode row, bool settle = true)
    {
        Point start = WindowPoint(row, row.Size.Width * 0.6f, row.Size.Height * 0.5f);
        ui.Window.Move(start);
        ui.Window.Down(start);
        if (settle)
            Finish(ui);
        else
            Step(ui, 2);
        ui.Window.Move(new Point(start.X + ui.Window.DragThreshold + 2, start.Y));
        if (settle)
            Finish(ui);
        else
            Step(ui, 2);
        IPlatformDragSource drag = ui.Window.ActiveDrag ?? throw new AssertFailedException("Expected row drag to start.");
        var data = new TestDragData(drag);
        return (drag, data, start);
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
            Assert.IsFalse(music.IsFocused);
        }
    }

    [TestMethod]
    public void CustomDragSourceInsideRowContentStillLetsClickSelectRow()
    {
        var roots = SampleRoots();
        int customDragStarts = 0;
        TreeViewNode<MutableFolder, string> tree = null!;
        using var ui = Harness.Open(() => Column(
            (tree = TreeView(() => roots, f => f.Name, f => f.Children, f =>
                Text(f.Name).DragSource(() =>
                {
                    customDragStarts++;
                    return new DragContent { Text = () => f.Name };
                }))).Grow()).AlignItems(Align.Stretch), width: 300, height: 300);

        TreeRowNode pictures = RowOf(tree, "Pictures");
        Click(ui, pictures);
        CollectionAssert.AreEquivalent(new[] { "Pictures" }, tree.SelectedKeys.ToArray());
        Assert.AreEqual(0, customDragStarts);

        Point start = RowPoint(tree, "Documents", 0.5f, xFraction: 0.25f);
        ui.Window.Move(start);
        ui.Window.Down(start);
        ui.Window.Move(new Point(start.X + ui.Window.DragThreshold + 2, start.Y));
        Finish(ui);
        Assert.AreEqual(1, customDragStarts);
        Assert.AreEqual(1, ui.Window.BeginDragCalls);
        CollectionAssert.AreEquivalent(new[] { "Pictures" }, tree.SelectedKeys.ToArray(), "Starting a drag cancels selection click.");
        ui.Window.EndDrag(DragEffects.None);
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

    [TestMethod]
    public void UITestDragAndDropWorksEndToEndAndSupportsValueTypeItems()
    {
        var nodes = new Dictionary<int, ValueNode>
        {
            [0] = new ValueNode(0, 1, 2),
            [1] = new ValueNode(1),
            [2] = new ValueNode(2),
            [3] = new ValueNode(3),
        };
        var roots = new StateList<int>([0, 3]);
        TreeViewReorderEventArgs<int>? last = null;
        TreeViewNode<int, int> tree = null!;

        using var ui = UITest.Mount(() => Column(
            (tree = TreeView(
                () => roots,
                static id => id,
                id => nodes[id].Children,
                id => Text(id.ToString()))
                .OnReorder(e =>
                {
                    last = e;
                    StateList<int> src = e.HasSourceParent ? nodes[e.SourceParent].Children : roots;
                    StateList<int> dst = e.HasTargetParent ? nodes[e.TargetParent].Children : roots;
                    src.RemoveAt(e.SourceIndex);
                    dst.Insert(e.Position == TreeViewDropPosition.Into ? dst.Count : e.TargetIndex, e.Item);
                })).Grow()).AlignItems(Align.Stretch), new Size(300, 300));

        TreeRowNode row3 = tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>().Single(r => (int)r.Item == 3);
        TreeRowNode row0 = tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>().Single(r => (int)r.Item == 0);

        // Drag root 3 into root 0 (center of row 0 -> TreeViewDropPosition.Into): HasSourceParent=false, HasTargetParent=true, TargetParent=0!
        DragEffects result = ui.DragAndDrop(row3, row0);
        Assert.AreEqual(DragEffects.Move, result);
        Assert.IsNotNull(last);
        Assert.IsFalse(last.HasSourceParent);
        Assert.IsTrue(last.HasTargetParent);
        Assert.AreEqual(0, last.TargetParent);
        Assert.AreEqual(TreeViewDropPosition.Into, last.Position);
        CollectionAssert.AreEqual(new[] { 0 }, roots.ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, nodes[0].Children.ToArray());
    }

    // ---- 3. Refusal rules (self, descendant, no-op, predicates, cross-tree, placeholder) ----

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
    public void CanDragCanDropAndCrossTreeAndPlaceholderRulesAreEnforced()
    {
        var rootsA = SampleRoots();
        var rootsB = SampleRoots();
        int dropA = 0;
        int dropB = 0;
        TreeViewNode<MutableFolder, string> treeA = null!;
        TreeViewNode<MutableFolder, string> treeB = null!;

        using var ui = Harness.Open(() => Row(
            (treeA = TreeView(() => rootsA, f => f.Name, f => f.Children, f => Text(f.Name))
                .OnReorder(
                    _ => dropA++,
                    canDrag: f => f.Name != "Documents",
                    canDrop: e => e.Position != TreeViewDropPosition.Into || e.Target.Name != "Pictures")).Width(200).Height(250),
            (treeB = TreeView(() => rootsB, f => f.Name, f => f.Children, f => Text(f.Name))
                .OnReorder(_ => dropB++)).Width(200).Height(250)),
            width: 420, height: 260);

        // canDrag returns false for Documents: drag never starts and click selects on release.
        TreeRowNode docsA = RowOf(treeA, "Documents");
        Point docsPoint = WindowPoint(docsA, docsA.Size.Width * 0.5f, docsA.Size.Height * 0.5f);
        ui.Window.Move(docsPoint);
        ui.Window.Down(docsPoint);
        ui.Window.Move(new Point(docsPoint.X + 20, docsPoint.Y));
        Finish(ui);
        Assert.AreEqual(0, ui.Window.BeginDragCalls);
        ui.Window.Up(new Point(docsPoint.X + 20, docsPoint.Y));
        Finish(ui);
        CollectionAssert.AreEquivalent(new[] { "Documents" }, treeA.SelectedKeys.ToArray());

        // Drag Music on treeA: center of Pictures cannot take Into (canDrop rejects Into Pictures), so middle falls back to 2-zone After!
        var (dragMusic, dataMusic, startMusic) = StartRowDrag(ui, RowOf(treeA, "Music"));
        ui.Window.DragEnter(dataMusic, startMusic, dragMusic.AllowedEffects);
        Point picturesMiddle = RowPoint(treeA, "Pictures", 0.55f);
        Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(picturesMiddle, dragMusic.AllowedEffects));

        // Moving onto treeB is refused (cross-tree drags are not allowed).
        Point musicInB = RowPoint(treeB, "Music", 0.50f);
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(musicInB, dragMusic.AllowedEffects));
        Assert.AreEqual(DragEffects.None, ui.Window.DropAt(musicInB, dragMusic.AllowedEffects));
        ui.Window.EndDrag(DragEffects.None);
        Assert.AreEqual(0, dropA);
        Assert.AreEqual(0, dropB);

        // Placeholder row under an async-loading node rejects drops.
        var pending = new TaskCompletionSource<IEnumerable<MutableFolder>>();
        var asyncRoots = new StateList<MutableFolder>([new MutableFolder("Remote"), new MutableFolder("Local")]);
        TreeViewNode<MutableFolder, string> asyncTree = null!;
        int asyncDrops = 0;
        using var asyncUi = Harness.Open(() => Column(
            (asyncTree = TreeView(() => asyncRoots, f => f.Name,
                (MutableFolder _, CancellationToken _) => pending.Task, f => Text(f.Name))
                .OnReorder(_ => asyncDrops++)).Grow()).AlignItems(Align.Stretch), 300, 300);

        asyncUi.Window.Click(RowOf(asyncTree, "Remote").Plate.Chevron);
        Step(asyncUi, 3);
        Assert.IsTrue(asyncTree.Rows[1].IsPlaceholder);
        TreeLoadingRow loadingRow = Find<TreeLoadingRow>(asyncTree);
        var (dragLocal, dataLocal, startLocal) = StartRowDrag(asyncUi, RowOf(asyncTree, "Local"), settle: false);
        asyncUi.Window.DragEnter(dataLocal, startLocal, dragLocal.AllowedEffects);
        Point overLoading = WindowPoint(loadingRow, loadingRow.Size.Width * 0.5f, loadingRow.Size.Height * 0.5f);
        Assert.AreEqual(DragEffects.None, asyncUi.Window.DragOver(overLoading, dragLocal.AllowedEffects));
        asyncUi.Window.EndDrag(DragEffects.None);
        Assert.AreEqual(0, asyncDrops);
        pending.TrySetCanceled();
    }

    // ---- 4. Visual indicator in LTR, RTL, AlwaysBeside scrollbars & retained paint ----

    [TestMethod]
    public void DropIndicatorGeometryMirrorsInRtlAndMatchesFullRepaint()
    {
        var (ui, tree, _) = OpenMutable(width: 300, height: 300);
        using (ui)
        {
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            // Documents(0), Letters(1), Invoices(2), Music(3), Pictures(4)
            Color accent = ui.Host.Theme.Get(TreeViewStyles.DropIndicator);

            // LTR: drag Pictures over Before Letters (depth 1 -> indented 4 + 16 = 20 px from left).
            var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "Pictures"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            Point beforeLetters = RowPoint(tree, "Letters", 0.10f);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(beforeLetters, drag.AllowedEffects));
            Finish(ui);

            Quad[] ltrQuads = ui.Scene.Quads.ToArray();
            Quad lineLtr = ltrQuads.Last(q => q.Background == accent && q.Bounds.Height == 2 && q.Bounds.Width > 100);
            Quad capLtr = ltrQuads.Last(q => q.Background == accent && q.Bounds.Width == 6 && q.Bounds.Height == 6);
            Assert.AreEqual(20f, lineLtr.Bounds.X);
            Assert.AreEqual(276f, lineLtr.Bounds.Width);
            Assert.AreEqual(31f, lineLtr.Bounds.Y);
            Assert.AreEqual(20f, capLtr.Bounds.X);
            AssertSameAsFullRepaint(ui, "LTR Before indicator");

            // LTR: hover Into Music -> draws 2 px outline around Music backplate (inset 4, 2).
            Point intoMusic = RowPoint(tree, "Music", 0.50f);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(intoMusic, drag.AllowedEffects));
            Finish(ui);
            TreeRowNode musicRow = RowOf(tree, "Music");
            Quad intoQuad = ui.Scene.Quads.ToArray().Last(q => q.BorderColor == accent && q.BorderWidths == new Edges(2, 2, 2, 2));
            Assert.AreEqual(new Rect(musicRow.Position.X + 4, musicRow.Position.Y + 2, musicRow.Size.Width - 8, musicRow.Size.Height - 4), intoQuad.Bounds);
            AssertSameAsFullRepaint(ui, "LTR Into outline");

            // Leave clears indicator cleanly.
            ui.Window.DragLeave();
            Finish(ui);
            Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.BorderColor == accent && q.BorderWidths == new Edges(2, 2, 2, 2)));
            Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Background == accent && q.Bounds.Height == 2 && q.Bounds.Width > 100));
            AssertSameAsFullRepaint(ui, "after DragLeave");

            // RTL: switch to right-to-left layout -> indicator line & cap mirror cleanly from the right edge.
            ui.Host.Direction = LayoutDirection.RightToLeft;
            Finish(ui);

            Point beforeLettersRtl = RowPoint(tree, "Letters", 0.10f);
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(beforeLettersRtl, drag.AllowedEffects));
            Finish(ui);

            Quad[] rtlQuads = ui.Scene.Quads.ToArray();
            Quad lineRtl = rtlQuads.Last(q => q.Background == accent && q.Bounds.Height == 2 && q.Bounds.Width > 100);
            Quad capRtl = rtlQuads.Last(q => q.Background == accent && q.Bounds.Width == 6 && q.Bounds.Height == 6);
            Assert.AreEqual(4f, lineRtl.Bounds.X, "RTL line ends 4 px from left edge.");
            Assert.AreEqual(276f, lineRtl.Bounds.Width, "RTL line starts 20 px from right edge.");
            Assert.AreEqual(274f, capRtl.Bounds.X, "RTL cap sits on the right start edge of the line.");
            AssertSameAsFullRepaint(ui, "RTL Before indicator");

            ui.Window.EndDrag(DragEffects.None);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "RTL after EndDrag cancel");
        }
    }

    [TestMethod]
    public void DropIndicatorRespectsAlwaysBesideScrollBarInRtl()
    {
        var roots = new StateList<MutableFolder>();
        for (int i = 0; i < 20; i++)
            roots.Add(new MutableFolder("Folder " + i));

        TreeViewNode<MutableFolder, string> tree = null!;
        using var ui = Harness.Open(
            () => Column((tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name))
                .OnReorder(e => ApplyMove(roots, e))).Grow()).AlignItems(Align.Stretch),
            width: 300,
            height: 200,
            configure: platform => platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = ScrollBarMode.AlwaysBeside });

        ui.Host.Direction = LayoutDirection.RightToLeft;
        Finish(ui);

        TreeRowNode folder1 = RowOf(tree, "Folder 1");
        Assert.IsGreaterThan(0f, folder1.Position.X, "AlwaysBeside RTL reserves space on the left for the scroll bar.");
        float barLeft = folder1.Position.X;
        float rowWidth = folder1.Size.Width;

        Color accent = ui.Host.Theme.Get(TreeViewStyles.DropIndicator);
        var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "Folder 0"));
        ui.Window.DragEnter(data, start, drag.AllowedEffects);
        Point after1 = RowPoint(tree, "Folder 1", 0.90f);
        Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(after1, drag.AllowedEffects));
        Finish(ui);

        Quad[] quads = ui.Scene.Quads.ToArray();
        Quad line = quads.Last(q => q.Background == accent && q.Bounds.Height == 2 && q.Bounds.Width > 100);
        Quad cap = quads.Last(q => q.Background == accent && q.Bounds.Width == 6 && q.Bounds.Height == 6);
        Assert.AreEqual(barLeft + 4f, line.Bounds.X);
        Assert.AreEqual(rowWidth - 8f, line.Bounds.Width);
        Assert.AreEqual(barLeft + rowWidth - 4f - 6f, cap.Bounds.X);
        AssertSameAsFullRepaint(ui, "RTL AlwaysBeside indicator");

        ui.Window.EndDrag(DragEffects.None);
        Finish(ui);
    }

    // ---- 5. Steady hover zero allocation ----

    [TestMethod]
    public void SteadyDragOverHoverAllocatesNothing()
    {
        var (ui, tree, _) = OpenMutable();
        using (ui)
        {
            var (drag, data, start) = StartRowDrag(ui, RowOf(tree, "Documents"));
            ui.Window.DragEnter(data, start, drag.AllowedEffects);
            Point overMusicTop = RowPoint(tree, "Music", 0.10f);
            Point overMusicMid = RowPoint(tree, "Music", 0.50f);

            for (int w = 0; w < 3; w++)
            {
                ui.Window.DragOver(overMusicTop, drag.AllowedEffects);
                Finish(ui);
                ui.Window.DragOver(overMusicMid, drag.AllowedEffects);
                Finish(ui);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 30; i++)
            {
                ui.Window.DragOver(overMusicTop, drag.AllowedEffects);
                Finish(ui);
                ui.Window.DragOver(overMusicMid, drag.AllowedEffects);
                Finish(ui);
            }

            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            ui.Window.EndDrag(DragEffects.None);
            Finish(ui);
            Assert.AreEqual(0, bytes, "Steady DragOver hover between targets allocates nothing.");
        }
    }
}
