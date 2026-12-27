using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// Selection through a lazy list: positions held by item, highlights coming back on rebuilt items, copying items that
/// are not built, the fast path, select-all, the source changing, the pointer and keys through the list, nested lists,
/// what the copy builds and leaves behind, costs, and the other lazy containers inside an area.
/// </summary>
[TestClass]
public sealed class SelectionListTests
{
    private static string Title(int key) => "title " + key.ToString(CultureInfo.InvariantCulture);

    private static string Body(int key) => "body of " + key.ToString(CultureInfo.InvariantCulture);

    /// <summary>A list of items of two texts (28 high) filling a 200 by 200 window, in an area; counts the items built and their scopes ended.</summary>
    private sealed class Fixture : IDisposable
    {
        public readonly Harness Ui;
        public readonly StateList<int> Items = new();
        public ListNode<int, int> List = null!;
        public int Built;
        public int Ended;

        public Fixture(int count = 200, Func<int, Node>? template = null, Action? click = null)
        {
            for (int i = 0; i < count; i++)
                Items.Add(i);
            Ui = Harness.Open(() =>
            {
                List = List(() => Items, i => i, i =>
                {
                    Built++;
                    Scope.CurrentScope!.CancellationToken.Register(() => Ended++);
                    return template?.Invoke(i) ?? Column(Text(Title(i)), Text(Body(i)));
                });
                Node area = Column(List.Grow()).AlignItems(Align.Stretch).SelectionArea();
                return click is null ? area : Column(area.Grow()).AlignItems(Align.Stretch).Clickable(click);
            }, 200, 200);
        }

        public SelectionArea Area => SelectionArea.Of(List)!;

        /// <summary>The text at a slot of a built item.</summary>
        public TextNode TextOf(int index, int slot) => (TextNode)List.LiveItemNode(index)!.Children[slot];

        public void Show(int index)
        {
            List.ScrollToIndex(index);
            Ui.Settle();
        }

        public void Dispose() => Ui.Dispose();
    }

    private static Point At(TextNode text, int index)
    {
        Rect bounds = text.BoundsInWindow;
        Rect caret = SelectableText.CaretRect(text, index);
        return new Point(bounds.X + caret.X + 0.5f, bounds.Y + caret.Y + (caret.Height / 2));
    }

    private static void Drag(Harness ui, Point from, Point to, KeyModifiers modifiers = KeyModifiers.None)
    {
        ui.Window.Move(from);
        ui.Window.Down(from, modifiers: modifiers);
        ui.Window.Move(to);
        ui.Window.Up(to, modifiers: modifiers);
        ui.Settle();
    }

    private static (int, int) Part(TextNode text) =>
        text.Behavior is SelectableText part ? (part.SelectionStart, part.SelectionEnd) : (0, 0);

    /// <summary>
    /// What the items in an order copy as from (item, slot, offset) to (item, slot, offset): each item's title and
    /// body, a line break between two texts.
    /// </summary>
    private static string Expected(IReadOnlyList<int> order, (int Item, int Slot, int Offset) from, (int Item, int Slot, int Offset) to)
    {
        var text = new StringBuilder();
        bool emitted = false;
        for (int i = from.Item; i <= to.Item; i++)
        {
            for (int slot = 0; slot < 2; slot++)
            {
                if ((i == from.Item && slot < from.Slot) || (i == to.Item && slot > to.Slot))
                    continue;
                string content = slot == 0 ? Title(order[i]) : Body(order[i]);
                int start = i == from.Item && slot == from.Slot ? from.Offset : 0;
                int end = i == to.Item && slot == to.Slot ? to.Offset : content.Length;
                if (emitted)
                    text.Append('\n');
                emitted = true;
                text.Append(content, start, end - start);
            }
        }

        return text.ToString();
    }

    private static (int, int, int) Position(SelectionEndpoint at) => (at.Index, at.Slot, at.Offset);

    [TestMethod]
    public void ASelectionInAListOutlivesItsItemsAndComesBackOnThemWhenTheyAreBuiltAgain()
    {
        using var f = new Fixture();
        Drag(f.Ui, At(f.TextOf(1, 0), 2), At(f.TextOf(3, 1), 4));
        string selected = Expected(f.Items, (1, 0, 2), (3, 1, 4));
        Assert.AreEqual(selected, f.Area.GetText());

        f.Show(150);
        Assert.IsNull(f.List.LiveItemNode(2), "the items are gone");
        Assert.IsTrue(f.Area.HasSelection, "the selection is not");
        Assert.AreEqual(selected, f.Area.GetText());

        f.Show(0);
        Assert.AreEqual((2, 7), Part(f.TextOf(1, 0)), "the start item's part, from its position");
        Assert.AreEqual((0, 9), Part(f.TextOf(1, 1)));
        Assert.AreEqual((0, 7), Part(f.TextOf(2, 0)), "items between the ends wholly");
        Assert.AreEqual((0, 9), Part(f.TextOf(2, 1)));
        Assert.AreEqual((0, 7), Part(f.TextOf(3, 0)));
        Assert.AreEqual((0, 4), Part(f.TextOf(3, 1)), "the end item's part, to its position");
        Assert.AreEqual((0, 0), Part(f.TextOf(4, 0)));
        Assert.AreEqual((0, 0), Part(f.TextOf(0, 1)));
    }

    [TestMethod]
    public void CopyingReadsTheItemsThatAreNotBuiltAndLeavesNothingBehind()
    {
        using var f = new Fixture();
        Drag(f.Ui, At(f.TextOf(2, 0), 3), At(f.TextOf(2, 0), 5));
        f.Show(100);
        f.Ui.Window.Move(At(f.TextOf(105, 1), 4));
        Drag(f.Ui, At(f.TextOf(105, 1), 4), At(f.TextOf(105, 1), 4), KeyModifiers.Shift);
        f.Show(190);
        Assert.IsNull(f.List.LiveItemNode(2));
        Assert.IsNull(f.List.LiveItemNode(50));
        Assert.IsNull(f.List.LiveItemNode(105));

        int built = f.Built;
        f.Ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual(Expected(f.Items, (2, 0, 3), (105, 1, 4)), f.Ui.Platform.TestClipboard.Text);
        Assert.AreEqual(104, f.Built - built, "each selected item built once for the copy");
        Assert.AreEqual(f.Built - f.List.MaterializedCount, f.Ended, "and its scope ended after");
        f.Ui.Settle();
        Assert.IsNull(f.List.LiveItemNode(50), "nothing built for the copy is materialised");
    }

    [TestMethod]
    public void TheItemContentPathGivesTheFormatsOfItemsOutOfViewAsTheBuiltItemsDo()
    {
        static string Html(int i) => "<p>" + i.ToString(CultureInfo.InvariantCulture) + "</p>";

        // Each built item supplies its text and adds its HTML; item 7 has no text of its own.
        static Node Template(int i) =>
            Column(Text(Title(i)), Text(Body(i))).SelectionContent((part, content) =>
            {
                if (!part.IsWhole)
                    return false;
                if (i != 7)
                    content.Append(Title(i) + " / " + Body(i));
                content.Set("text/html", content.Get("text/html") + Html(i));
                return true;
            });

        var built = new SelectionContent();
        using (var f = new Fixture(40, template: Template))
        {
            int live = f.Built;
            f.Area.SelectAll();
            f.Area.GetContent(built);
            Assert.IsGreaterThan(live, f.Built, "without the path, the items out of view are built for the copy");
        }

        using var fast = new Fixture(40, template: Template);
        fast.List.SelectionItemContent((i, content) =>
        {
            if (i != 7)
                content.Append(Title(i) + " / " + Body(i));
            content.Set("text/html", content.Get("text/html") + Html(i));
        });
        int before = fast.Built;
        fast.Area.SelectAll();
        var copied = new SelectionContent();
        fast.Area.GetContent(copied);
        Assert.AreEqual(before, fast.Built, "nothing is built");
        Assert.AreEqual(built.GetText(), copied.GetText());
        Assert.AreEqual(built.Get("text/html"), copied.Get("text/html"));
        Assert.Contains("title 6 / body of 6\ntitle 8 / body of 8", copied.GetText(), "an item that gives no text leaves no empty line");
        Assert.StartsWith("<p>0</p><p>1</p>", copied.Get("text/html")!);
        Assert.EndsWith("<p>39</p>", copied.Get("text/html")!);

        fast.Area.Copy();
        fast.Ui.Settle();
        Assert.AreEqual(copied.Get("text/html"), fast.Ui.Platform.TestClipboard.GetFormat("text/html"), "the clipboard is given the formats");
    }

    private static Fixture Selected()
    {
        var f = new Fixture(20);
        Drag(f.Ui, At(f.TextOf(2, 0), 3), At(f.TextOf(5, 1), 4));
        return f;
    }

    [TestMethod]
    public void AReverseSelectionFollowsRollingRowsAndReportsOnlyLossInsideIt()
    {
        static string Line(int i) => Title(i) + "\t中🙂文 done";

        using var f = new Fixture(template: i => Column(Text(Line(i))));
        f.List.SelectionText(Line);
        var changes = new List<(SelectionChangeReason Reason, SelectionRange? Selection)>();
        f.Area.SelectionChanged += change => changes.Add((change.Reason, f.Area.Selection));

        f.Show(90);
        int anchor = Line(90).Length - 5;
        Point from = At(f.TextOf(90, 0), anchor);
        Drag(f.Ui, from, from);
        f.Show(20);
        Point to = At(f.TextOf(22, 0), 6);
        Drag(f.Ui, to, to, KeyModifiers.Shift);
        Assert.IsNull(f.List.LiveItemNode(90));
        int built = f.Built;
        SelectionRange range = f.Area.Selection!.Value;
        Assert.AreEqual(built, f.Built, "reading the endpoints does not build the anchor");
        Assert.AreEqual(SelectionChangeReason.User, changes.Single().Reason);
        Assert.IsTrue(range.IsReversed);
        Assert.IsFalse(range.IsIncomplete);
        Assert.AreEqual(90, range.Anchor.ItemKey);
        Assert.AreEqual(anchor, range.Anchor.Offset);
        Assert.AreEqual(22, range.Focus.ItemKey);
        Assert.AreEqual(6, range.Focus.Offset);
        string expected = Line(22)[6..] + "\n" + string.Join("\n", Enumerable.Range(23, 67).Select(Line)) + "\n" + Line(90)[..anchor];
        Assert.AreEqual(expected, f.Area.GetText());

        f.Ui.Window.Scroll(50, 50, 0, 5);
        f.Ui.Settle();
        float y = f.TextOf(22, 0).BoundsInWindow.Y;
        for (int i = 0; i < 4; i++)
        {
            f.Items.Add(200 + i);
            f.Items.RemoveRange(0, 3);
            f.Ui.Settle();
        }
        Assert.AreEqual(y, f.TextOf(f.List.IndexOf(22), 0).BoundsInWindow.Y);
        Assert.AreEqual(range, f.Area.Selection);
        Assert.HasCount(1, changes);
        Assert.AreEqual(expected, f.Area.GetText());

        f.Items.Add(204);
        f.Items.RemoveRange(0, 12);
        f.Ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes[1].Reason);
        SelectionRange rest = changes[1].Selection!.Value;
        Assert.IsTrue(rest.IsIncomplete);
        Assert.IsTrue(rest.IsReversed);
        Assert.AreEqual(range.Anchor, rest.Anchor);
        Assert.AreEqual(24, rest.Focus.ItemKey);
        Assert.AreEqual(0, rest.Focus.Offset);
        Assert.AreEqual(string.Join("\n", Enumerable.Range(24, 66).Select(Line)) + "\n" + Line(90)[..anchor], f.Area.GetText());

        f.Items.Remove(50);
        f.Ui.Settle();
        Assert.AreEqual((SelectionChangeReason.Evicted, (SelectionRange?)rest), changes[2], "even an interior loss is reported");
        f.Items.RemoveRange(0, f.List.IndexOf(90) + 1);
        f.Items.Add(205);
        f.Ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes[3].Reason);
        Assert.IsNull(changes[3].Selection);
        Assert.IsFalse(f.Area.HasSelection);
        Assert.AreEqual("", f.Area.GetText());
        Assert.AreEqual((0, 0), Part(f.TextOf(0, 0)));

        built = f.Built;
        f.Area.SelectAll();
        Assert.AreEqual(SelectionChangeReason.Programmatic, changes[4].Reason);
        Assert.IsTrue(changes[4].Selection is { IsIncomplete: false, Focus: { ItemKey: 205, IsItemEnd: true } });
        Assert.AreEqual(built, f.Built);
        f.Area.Clear();
        Assert.AreEqual(SelectionChangeReason.Cleared, changes[5].Reason);
        Assert.IsNull(changes[5].Selection);
    }

    [TestMethod]
    public void AnEndWhoseItemIsRemovedMovesToTheNearestItemInside()
    {
        using (Fixture f = Selected())
        {
            f.Items.Remove(2);
            f.Ui.Settle();
            Assert.AreEqual(Expected(f.Items, (2, 0, 0), (4, 1, 4)), f.Area.GetText(), "the start, to the next item's start");
            f.Items.Remove(5);
            f.Ui.Settle();
            Assert.AreEqual(Expected(f.Items, (2, 0, 0), (3, 1, Body(4).Length)), f.Area.GetText(), "the end, to the previous item's end");
            Assert.AreEqual((0, 9), Part(f.TextOf(3, 1)));
        }

        using (Fixture f = Selected())
        {
            f.Items.RemoveRange(2, 4);
            f.Items.Move(2, 0); // The two neighbours now appear in the opposite order.
            f.Ui.Settle();
            Assert.IsFalse(f.Area.HasSelection, "nothing left between the ends");
            Assert.AreEqual((0, 0), Part(f.TextOf(2, 0)));
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CancellingASelectionDragStopsItWithoutClickingTheAncestor(bool evict)
    {
        int clicks = 0;
        using var f = new Fixture(click: () => clicks++);
        f.Ui.Window.Down(At(f.TextOf(1, 0), 2));
        f.Ui.Window.Move(At(f.TextOf(4, 1), 4));
        Assert.IsTrue(f.Area.HasSelection);
        if (evict)
            f.Items.RemoveRange(0, 3);
        else
            f.Area.Clear();
        f.Ui.Settle();
        Point next = At(f.TextOf(5, 1), 2);
        f.Ui.Window.Move(next);
        f.Ui.Window.Up(next);
        f.Ui.Settle();
        Assert.AreEqual(evict ? Expected(f.Items, (0, 0, 0), (1, 1, 4)) : "", f.Area.GetText());
        Assert.AreEqual(0, clicks);
        Drag(f.Ui, next, next);
        Assert.AreEqual(1, clicks, "a subsequent click still reaches the ancestor");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void RemovingEitherSideOfASelectedLineBreakLeavesNoSelection(int remove)
    {
        using var f = new Fixture();
        Drag(f.Ui, At(f.TextOf(1, 1), Body(1).Length), At(f.TextOf(2, 0), 0));
        Assert.AreEqual("\n", f.Area.GetText());
        var changes = new List<SelectionChange>();
        f.Area.SelectionChanged += changes.Add;
        f.Show(100);
        int built = f.Built;
        f.Items.Remove(remove);
        f.Ui.Settle();
        Assert.AreEqual(built, f.Built);
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        Assert.IsNull(f.Area.Selection);
    }

    [TestMethod]
    public void DraggingHeldBelowTheListSelectsAcrossItemsThatComeAndGo()
    {
        using var f = new Fixture();
        f.Ui.Window.Down(At(f.TextOf(1, 0), 0));
        f.Ui.Window.Move(new Point(190, 260));
        Assert.IsTrue(f.Area.IsEdgeScrolling);
        for (int i = 0; i < 2000 && f.List.FirstVisibleIndex < 60; i++)
            f.Ui.Window.Frame();
        Assert.IsGreaterThanOrEqualTo(60, f.List.FirstVisibleIndex);
        Assert.IsNull(f.List.LiveItemNode(1), "the start item was destroyed on the way");
        f.Ui.Window.Up(new Point(190, 260));
        f.Ui.Settle();
        SelectionEndpoint focus = f.Area.Focus;
        Assert.IsGreaterThan(60, focus.Index);
        Assert.AreEqual(Expected(f.Items, (1, 0, 0), Position(focus)), f.Area.GetText());
    }

    [TestMethod]
    public void ShiftWithTheKeysCrossesIntoItemsThatAreNotBuiltAndScrollsToThem()
    {
        using var f = new Fixture();
        f.List.OverscanExtent = 0;
        f.Ui.Settle();
        int last = f.List.Materialized.Where(m => m.Node.BoundsInWindow.Bottom <= 200).Max(m => m.Index);
        Drag(f.Ui, At(f.TextOf(last, 1), 9), At(f.TextOf(last, 1), 9));
        f.Ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual((last + 1, 0, 0), Position(f.Area.Focus), "into the next item, built or not");
        f.Ui.Settle();
        f.Ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        f.Ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual("\nti", f.Area.GetText());
        Assert.IsNotNull(f.List.LiveItemNode(last + 1));

        f.Ui.Window.KeyDown(NamedKey.End, KeyModifiers.Shift | KeyModifiers.Control);
        f.Ui.Settle();
        Assert.IsNotNull(f.List.LiveItemNode(199), "the document end is scrolled to");
        Assert.AreEqual(Expected(f.Items, (last, 1, 9), (199, 1, Body(199).Length)), f.Area.GetText());
        f.Ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Shift);
        Assert.AreEqual((199, 1, Body(199).Length - 1), Position(f.Area.Focus), "and moves on from there");
    }

    [TestMethod]
    public void AListNestedInAnItemSelectsAndCopiesThrough()
    {
        var groups = new StateList<int>();
        for (int i = 0; i < 40; i++)
            groups.Add(i);
        ListNode<int, int> outer = null!;
        int innerBuilt = 0, innerEnded = 0;
        var rows = new StateList<int>(Enumerable.Range(0, 6));
        using Harness ui = Harness.Open(() => Column((outer = List(() => groups, g => g, g => Column(
                Text("group " + g.ToString(CultureInfo.InvariantCulture)),
                List(() => g == 1 ? rows : Enumerable.Range(0, 6), j => j, j =>
                {
                    innerBuilt++;
                    Scope.CurrentScope!.CancellationToken.Register(() => innerEnded++);
                    return Text("g" + g.ToString(CultureInfo.InvariantCulture) + " item " + j.ToString(CultureInfo.InvariantCulture));
                }).Height(60)))).Grow())
            .AlignItems(Align.Stretch).SelectionArea(), 200, 200);
        SelectionArea area = SelectionArea.Of(outer)!;
        var expected = new StringBuilder();
        for (int g = 0; g < 40; g++)
        {
            expected.Append(expected.Length > 0 ? "\n" : "").Append("group ").Append(g);
            for (int j = 0; j < 6; j++)
                expected.Append("\ng").Append(g).Append(" item ").Append(j);
        }

        area.SelectAll();
        Assert.AreEqual(expected.ToString(), area.GetText(), "nested lists in items not built are built for the copy");
        Assert.AreEqual(innerBuilt - LiveInner(outer), innerEnded);

        var group1 = (ListNode)outer.LiveItemNode(1)!.Children[1];
        Drag(ui, At((TextNode)outer.LiveItemNode(0)!.Children[0], 2), At((TextNode)group1.LiveItemNode(2)!, 4));
        Assert.AreEqual("oup 0\ng0 item 0\ng0 item 1\ng0 item 2\ng0 item 3\ng0 item 4\ng0 item 5\ngroup 1\ng1 item 0\ng1 item 1\ng1 i", area.GetText());
        outer.ScrollToIndex(30);
        ui.Settle();
        outer.ScrollToIndex(0);
        ui.Settle();
        group1 = (ListNode)outer.LiveItemNode(1)!.Children[1];
        Assert.AreEqual((0, 9), Part((TextNode)group1.LiveItemNode(1)!), "a nested item built again takes its part");
        Assert.AreEqual((0, 4), Part((TextNode)group1.LiveItemNode(2)!));
        Assert.AreEqual((0, 0), Part((TextNode)group1.LiveItemNode(3)!));

        Drag(ui, At((TextNode)group1.LiveItemNode(2)!, 4), At((TextNode)group1.LiveItemNode(0)!, 4));
        SelectionRange range = area.Selection!.Value;
        Assert.AreNotEqual(range.Anchor, range.Focus, "same outer slot and offset, different inner keys");
        Assert.AreEqual(2, range.Anchor.Depth);
        Assert.AreEqual(1, range.Anchor.ItemKey);
        Assert.AreEqual(1, range.Anchor.SlotAt(0));
        Assert.AreEqual(2, range.Anchor.ItemKeyAt(1));
        Assert.AreEqual(0, range.Anchor.SlotAt(1));
        Assert.AreEqual(0, range.Focus.ItemKeyAt(1));

        var changes = new List<SelectionChange>();
        area.SelectionChanged += changes.Add;
        rows.Insert(0, 10);
        ui.Settle();
        Assert.IsEmpty(changes);
        rows.Insert(2, 11);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.ContentChanged, changes.Single().Reason);
        outer.ScrollToIndex(30);
        ui.Settle();
        int built = innerBuilt;
        Assert.IsNull(outer.LiveItemNode(1));
        Assert.AreEqual(range, area.Selection);
        Assert.AreEqual(built, innerBuilt);
        Assert.AreEqual("tem 0\ng1 item 11\ng1 item 1\ng1 i", area.GetText());
    }

    [TestMethod]
    public void ARangeTakenWhileANestedListIsAwayDoesNotKeepItsRowKeys()
    {
        WeakReference<object[]> keys = Capture(out SelectionRange snapshot);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(keys.TryGetTarget(out _));
        Assert.AreEqual(0, snapshot.Anchor.ItemKeyAt(1));
        Assert.AreEqual(2, snapshot.Focus.ItemKeyAt(1));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference<object[]> Capture(out SelectionRange snapshot)
        {
            int[] rows = [0, 1, 2, 3, 4, 5];
            using var f = new Fixture(template: _ => Column(List(() => rows, i => i, i => Text(Title(i))).Height(60)));
            var inner = (ListNode)f.List.LiveItemNode(0)!.Children[0];
            Drag(f.Ui, At((TextNode)inner.LiveItemNode(0)!, 1), At((TextNode)inner.LiveItemNode(2)!, 3));
            SelectionRange mounted = f.Area.Selection!.Value;
            f.Show(30);
            snapshot = f.Area.Selection!.Value;
            Assert.AreEqual(mounted, snapshot);
            Assert.AreEqual(mounted.GetHashCode(), snapshot.GetHashCode());
            object[]? keys = f.Area.Focus.AwayAt(1);
            Assert.IsNotNull(keys);
            f.Area.Clear();
            return new WeakReference<object[]>(keys);
        }
    }

    [TestMethod]
    public void ANestedListChangedWhileItsItemIsOutOfViewIsFollowedByKey()
    {
        var groups = new StateList<int>(Enumerable.Range(0, 40));
        var rows = new StateList<int>(Enumerable.Range(0, 6));
        ListNode<int, int> outer = null!;
        using Harness ui = Harness.Open(() => Column((outer = List(() => groups, g => g, g => Column(
                Text("group " + g.ToString(CultureInfo.InvariantCulture)),
                List(() => g == 1 ? rows : Enumerable.Range(0, 6), j => j,
                    j => Text("g" + g.ToString(CultureInfo.InvariantCulture) + " item " + j.ToString(CultureInfo.InvariantCulture))).Height(60)))).Grow())
            .AlignItems(Align.Stretch).SelectionArea(), 200, 200);
        SelectionArea area = SelectionArea.Of(outer)!;
        var changes = new List<SelectionChange>();
        area.SelectionChanged += changes.Add;
        ListNode Inner() => (ListNode)outer.LiveItemNode(1)!.Children[1];
        TextNode Row(int index) => (TextNode)Inner().LiveItemNode(index)!;
        void Away()
        {
            outer.ScrollToIndex(30);
            ui.Settle();
            Assert.IsNull(outer.LiveItemNode(1));
        }

        void Back()
        {
            outer.ScrollToIndex(0);
            ui.Settle();
        }

        Drag(ui, At((TextNode)outer.LiveItemNode(0)!.Children[0], 2), At(Row(2), 4));
        changes.Clear();
        Away();
        rows.RemoveAt(0);
        rows.Add(99); // As many rows as before: the end's key now sits one row earlier.
        string group0 = "oup 0\ng0 item 0\ng0 item 1\ng0 item 2\ng0 item 3\ng0 item 4\ng0 item 5\ngroup 1\n";
        Assert.AreEqual(group0 + "g1 item 1\ng1 i", area.GetText(), "a copy out of view reads the end's row by its key");
        Back();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason, "a selected row left while away");
        SelectionRange range = area.Selection!.Value;
        Assert.IsTrue(range.IsIncomplete);
        Assert.AreEqual(2, range.Focus.ItemKeyAt(1));
        Assert.AreEqual((0, 9), Part(Row(0)));
        Assert.AreEqual((0, 4), Part(Row(1)), "the highlight is on the end's row, not on the row now at its old index");
        Assert.AreEqual((0, 0), Part(Row(2)));
        Assert.AreEqual(group0 + "g1 item 1\ng1 i", area.GetText());

        Away();
        rows.Remove(2);
        Back();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes[^1].Reason);
        Assert.AreEqual(1, area.Selection!.Value.Focus.ItemKeyAt(1), "the end moves back to the nearest row left inside");
        Assert.AreEqual(group0 + "g1 item 1", area.GetText());

        Drag(ui, At(Row(1), 2), At(Row(2), 4));
        changes.Clear();
        Away();
        rows.RemoveRange(0, 3);
        Back();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        Assert.IsFalse(area.HasSelection, "nothing left between the ends");
    }

    [TestMethod]
    public void AnEndWhoseRowsAreAllGoneMovesOutOfItsListAndKeepsTheRest()
    {
        var groups = new StateList<int>(Enumerable.Range(0, 40));
        var rows = new StateList<int>(Enumerable.Range(0, 6));
        ListNode<int, int> outer = null!;
        TextNode head = null!, foot = null!;
        static string Name(int n) => n.ToString(CultureInfo.InvariantCulture);
        using Harness ui = Harness.Open(() => Column(head = Text("head"), (outer = List(() => groups, g => g, g => Column(
                Text("group " + Name(g)),
                List(() => g == 1 ? rows : Enumerable.Range(0, 6), j => j, j => Text("g" + Name(g) + " item " + Name(j))).Height(60),
                Text("end " + Name(g))))).Grow(), foot = Text("foot"))
            .AlignItems(Align.Stretch).SelectionArea(), 200, 300);
        SelectionArea area = SelectionArea.Of(outer)!;
        var changes = new List<SelectionChange>();
        area.SelectionChanged += changes.Add;
        TextNode Slot(int group, int slot) => (TextNode)outer.LiveItemNode(group)!.Children[slot];
        TextNode Row(int index) => (TextNode)((ListNode)outer.LiveItemNode(1)!.Children[1]).LiveItemNode(index)!;

        // The end's rows and every row before them go: the end moves to just before the nested list.
        Drag(ui, At(Slot(0, 2), 1), At(Row(2), 4));
        changes.Clear();
        rows.RemoveRange(0, 3);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        SelectionRange range = area.Selection!.Value;
        Assert.IsTrue(range.IsIncomplete);
        Assert.AreEqual((1, 1, 0, "group 1".Length), (range.Focus.Depth, range.Focus.ItemKey, range.Focus.SlotAt(0), range.Focus.Offset));
        Assert.AreEqual("nd 0\ngroup 1", area.GetText());
        Assert.AreEqual((0, 7), Part(Slot(1, 0)));
        Assert.AreEqual((0, 0), Part(Row(0)));

        // The start's row and every row after it go while the group is out of view: the start moves to just after the
        // nested list, in the copy out of view and when the group is built again.
        Drag(ui, At(Row(1), 4), At(Slot(2, 0), 3));
        changes.Clear();
        outer.ScrollToIndex(30);
        ui.Settle();
        Assert.IsNull(outer.LiveItemNode(1));
        rows.RemoveRange(1, 2);
        Assert.AreEqual("end 1\ngro", area.GetText());
        outer.ScrollToIndex(0);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        range = area.Selection!.Value;
        Assert.IsTrue(range.IsIncomplete);
        Assert.AreEqual((1, 1, 2, 0), (range.Anchor.Depth, range.Anchor.ItemKey, range.Anchor.SlotAt(0), range.Anchor.Offset));
        Assert.AreEqual("end 1\ngro", area.GetText());
        Assert.AreEqual((0, 5), Part(Slot(1, 2)));
        Assert.AreEqual((0, 0), Part(Row(0)));

        Drag(ui, At(Row(0), 2), At(Slot(1, 2), 0));
        changes.Clear();
        rows.RemoveAt(0);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        Assert.IsFalse(area.HasSelection, "nothing left between the ends once the start moves out");

        // The same for the outermost list: its ends move to the text beside it.
        Drag(ui, At(head, 1), At(Slot(0, 2), 2));
        changes.Clear();
        groups.RemoveAt(0);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.Evicted, changes.Single().Reason);
        Assert.IsTrue(area.Selection!.Value.IsIncomplete);
        Assert.AreEqual("ead", area.GetText());
        Drag(ui, At(foot, 2), At(Slot(0, 0), 2));
        groups.RemoveRange(0, groups.Count);
        ui.Settle();
        Assert.AreEqual("fo", area.GetText());
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, true, false)]
    [DataRow(true, true, true)]
    public void EvictionBetweenAdjacentListsKeepsOnlyWhatRemains(bool removeFirst, bool away, bool prepend)
    {
        var groups = new StateList<int>(Enumerable.Range(0, 40));
        var before = new StateList<int>(Enumerable.Range(0, 2));
        var after = new StateList<int>(Enumerable.Range(0, 2));
        ListNode<int, int> outer = null!;
        static string Name(int n) => n.ToString(CultureInfo.InvariantCulture);
        Node Rows(int g, StateList<int> rows, string name) =>
            List(() => g == 1 ? rows : Enumerable.Range(0, 2), j => j, j => Text(name + Name(g) + " " + Name(j))).Height(40);
        using Harness ui = Harness.Open(() => Column((outer = List(() => groups, g => g, g => Column(
                Text("group " + Name(g)), Rows(g, before, "before "), Rows(g, after, "after "), Text("end " + Name(g))))).Grow())
            .AlignItems(Align.Stretch).SelectionArea(), 200, 300);
        SelectionArea area = SelectionArea.Of(outer)!;
        TextNode Row(int slot, int index) => (TextNode)((ListNode)outer.LiveItemNode(1)!.Children[slot]).LiveItemNode(index)!;

        // One end is exactly at the boundary. Evict the rows holding the other end.
        if (removeFirst)
            Drag(ui, At(Row(1, 0), 2), At(Row(2, 0), 0));
        else
            Drag(ui, At(Row(1, 1), "before 1 1".Length), At(Row(2, 1), 3));
        Assert.AreEqual(removeFirst ? "fore 1 0\nbefore 1 1\n" : "\nafter 1 0\naft", area.GetText());

        var changes = new List<(SelectionChangeReason, bool)>();
        area.SelectionChanged += change => changes.Add((change.Reason, area.HasSelection));
        if (away)
        {
            outer.ScrollToIndex(30);
            ui.Settle();
            Assert.IsNull(outer.LiveItemNode(1));
        }

        (removeFirst ? before : after).RemoveRange(0, 2);
        if (prepend)
            after.Insert(0, 7); // The end follows its key, so this row precedes it.
        string expected = prepend ? "after 1 7\n" : "";
        if (away)
        {
            Assert.AreEqual(expected, area.GetText());
            outer.ScrollToIndex(0);
        }

        ui.Settle();
        Assert.AreEqual((SelectionChangeReason.Evicted, prepend), changes.Single());
        Assert.AreEqual(expected, area.GetText());
        if (prepend)
            Assert.IsTrue(area.Selection!.Value.IsIncomplete);
        else
            Assert.IsNull(area.Selection);
    }

    [TestMethod]
    public void ASelectionStartingAtANestedListsSlotReportsInsertionsAsContentChanges()
    {
        StateList<int> groups = [0, 1];
        StateList<int> rows = [0, 1];
        ListNode<int, int> outer = null!;
        using Harness ui = Harness.Open(() => Column((outer = List(() => groups, g => g, _ => Column(
            List(() => rows, i => i, i => Text("row " + i.ToString(CultureInfo.InvariantCulture))).Height(60)))).Grow())
            .AlignItems(Align.Stretch).SelectionArea(), 200, 200);
        SelectionArea area = SelectionArea.Of(outer)!;
        TextNode Row(int group) => (TextNode)((ListNode)outer.LiveItemNode(group)!.Children[0]).LiveItemNode(1)!;

        Drag(ui, At(Row(0), 2), At(Row(1), 3));
        groups.RemoveAt(0);
        ui.Settle();
        Assert.AreEqual("row 0\nrow", area.GetText());

        var changes = new List<SelectionChange>();
        area.SelectionChanged += changes.Add;
        rows.Insert(0, 2);
        ui.Settle();
        Assert.AreEqual(SelectionChangeReason.ContentChanged, changes.Single().Reason);
        Assert.AreEqual("row 2\nrow 0\nrow", area.GetText());
    }

    private static int LiveInner(ListNode outer)
    {
        int live = 0;
        foreach ((_, Node item) in outer.Materialized)
            live += ((ListNode)item.Children[1]).MaterializedCount;
        return live;
    }

    [TestMethod]
    public void NothingBuiltForACopyEntersTheSemanticTreeOrTakesFocus()
    {
        using var f = new Fixture();
        SemanticTree tree = Activate(f.Ui);
        Node? focused = f.Ui.Host.Input.Focused;
        f.Area.SelectAll();
        Assert.IsTrue(f.Area.Copy());
        Settle(f.Ui);
        Assert.IsFalse(Dump(tree).Contains(Title(100), StringComparison.Ordinal), "an item read for the copy is not exposed");
        StringAssert.Contains(Dump(tree), Title(0));
        Assert.AreSame(focused, f.Ui.Host.Input.Focused);
    }
}
