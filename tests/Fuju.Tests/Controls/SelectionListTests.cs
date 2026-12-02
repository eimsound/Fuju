using System.Globalization;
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
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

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

        public Fixture(int count = 200, bool fastPath = false, Func<int, Node>? template = null)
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
                if (fastPath)
                    List.SelectionText(i => Title(i) + "\n" + Body(i));
                return Column(List.Grow()).AlignItems(Align.Stretch).SelectionArea();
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
    public void TheFastPathCopiesWholeItemsFromTheirDataAndBuildsOnlyTheEnds()
    {
        using var f = new Fixture(fastPath: true);
        Drag(f.Ui, At(f.TextOf(2, 0), 3), At(f.TextOf(2, 0), 5));
        f.Show(100);
        Drag(f.Ui, At(f.TextOf(105, 1), 4), At(f.TextOf(105, 1), 4), KeyModifiers.Shift);
        string expected = Expected(f.Items, (2, 0, 3), (105, 1, 4));
        Assert.AreEqual(expected, f.Area.GetText(), "on screen: whole items through the fast path");

        f.Show(190);
        int built = f.Built;
        Assert.AreEqual(expected, f.Area.GetText());
        Assert.AreEqual(2, f.Built - built, "only the two end items, cut at their positions, are built");
    }

    [TestMethod]
    public void SelectAllBuildsNothingAndCopiesEveryItem()
    {
        using var f = new Fixture();
        int[] live = f.List.Materialized.Select(m => m.Index).ToArray();
        int built = f.Built;
        f.Ui.Window.Move(At(f.TextOf(0, 0), 1));
        Drag(f.Ui, At(f.TextOf(0, 0), 1), At(f.TextOf(0, 0), 1));
        f.Ui.Window.KeyDown('a', KeyModifiers.Control);
        f.Ui.Settle();
        Assert.AreEqual(built, f.Built, "select-all builds no item");
        CollectionAssert.AreEqual(live, f.List.Materialized.Select(m => m.Index).ToArray());
        Assert.AreEqual((0, 7), Part(f.TextOf(0, 0)));

        f.Ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual(Expected(f.Items, (0, 0, 0), (199, 1, Body(199).Length)), f.Ui.Platform.TestClipboard.Text);
        f.Show(199);
        Assert.AreEqual((0, 11), Part(f.TextOf(199, 1)), "the last item, built later, is selected to its end");
    }

    [TestMethod]
    public void SelectAllWithTheFastPathBuildsNothingToCopy()
    {
        using var f = new Fixture(fastPath: true);
        int built = f.Built;
        f.Area.SelectAll();
        Assert.AreEqual(Expected(f.Items, (0, 0, 0), (199, 1, Body(199).Length)), f.Area.GetText());
        Assert.AreEqual(built, f.Built);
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
    public void AppendingToTheSourceLeavesTheSelectionAlone()
    {
        using Fixture f = Selected();
        string before = f.Area.GetText();
        SelectionEndpoint anchor = f.Area.Anchor, focus = f.Area.Focus;
        f.Items.Add(100);
        f.Items.Insert(0, 101);
        f.Ui.Settle();
        Assert.AreEqual(before, f.Area.GetText());
        Assert.AreEqual((anchor.Index + 1, anchor.Slot, anchor.Offset), Position(f.Area.Anchor), "an item before follows its key");
        Assert.AreEqual((focus.Index + 1, focus.Slot, focus.Offset), Position(f.Area.Focus));
    }

    [TestMethod]
    public void ItemsAddedOrRemovedBetweenTheEndsJoinOrLeaveTheSelection()
    {
        using Fixture f = Selected();
        f.Items.Insert(4, 1000);
        f.Ui.Settle();
        Assert.AreEqual(Expected(f.Items, (2, 0, 3), (6, 1, 4)), f.Area.GetText());
        Assert.AreEqual((0, 10), Part(f.TextOf(4, 0)), "the new item is built selected");
        f.Items.Remove(3);
        f.Ui.Settle();
        Assert.AreEqual(Expected(f.Items, (2, 0, 3), (5, 1, 4)), f.Area.GetText());
        StringAssert.Contains(f.Area.GetText(), "title 1000");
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
            f.Ui.Settle();
            Assert.IsFalse(f.Area.HasSelection, "nothing left between the ends");
            Assert.AreEqual((0, 0), Part(f.TextOf(2, 0)));
        }
    }

    [TestMethod]
    public void AMovedEndItemIsFollowedByItsKey()
    {
        using Fixture f = Selected();
        f.Items.Move(5, 0);
        f.Ui.Settle();
        Assert.AreEqual(5, f.Items[0]);
        Assert.AreEqual((3, 0, 3), Position(f.Area.Anchor));
        Assert.AreEqual((0, 1, 4), Position(f.Area.Focus));
        Assert.AreEqual(Expected(f.Items, (0, 1, 4), (3, 0, 3)), f.Area.GetText(), "the selection now runs the other way");
        Assert.AreEqual((4, 9), Part(f.TextOf(0, 1)));
        Assert.AreEqual((0, 0), Part(f.TextOf(4, 0)), "items no longer between the ends lose their part");
    }

    [TestMethod]
    public void TextChangingInABuiltItemFollowsTheEditRule()
    {
        var titles = new Signal<string>("title 3");
        using var f = new Fixture(20, template: i => Column(i == 3 ? Text(() => titles.Value) : Text(Title(i)), Text(Body(i))));
        Drag(f.Ui, At(f.TextOf(2, 0), 3), At(f.TextOf(3, 0), 4));
        Assert.AreEqual("le 2\nbody of 2\ntitl", f.Area.GetText());
        titles.Value = "a title 3";
        f.Ui.Settle();
        Assert.AreEqual("le 2\nbody of 2\na titl", f.Area.GetText());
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
        Assert.IsFalse(f.Ui.Window.FramePending);
    }

    [TestMethod]
    public void TheWheelDuringADragKeepsTheAnchor()
    {
        using var f = new Fixture();
        f.Ui.Window.Down(At(f.TextOf(1, 0), 2));
        f.Ui.Window.Move(At(f.TextOf(3, 0), 2));
        f.Ui.Window.Scroll(100, 100, 0, 600);
        f.Ui.Settle();
        Point at = At(f.TextOf(f.List.FirstVisibleIndex + 2, 1), 3);
        f.Ui.Window.Move(at);
        f.Ui.Window.Up(at);
        f.Ui.Settle();
        Assert.AreEqual((1, 0, 2), Position(f.Area.Anchor));
        Assert.AreEqual(Expected(f.Items, (1, 0, 2), Position(f.Area.Focus)), f.Area.GetText());
    }

    [TestMethod]
    public void ShiftClickAfterScrollingFarAwayExtendsFromTheAnchor()
    {
        using var f = new Fixture();
        Drag(f.Ui, At(f.TextOf(1, 1), 2), At(f.TextOf(1, 1), 2));
        f.Show(150);
        Drag(f.Ui, At(f.TextOf(152, 0), 5), At(f.TextOf(152, 0), 5), KeyModifiers.Shift);
        Assert.AreEqual(Expected(f.Items, (1, 1, 2), (152, 0, 5)), f.Area.GetText());
        Assert.AreEqual((0, 5), Part(f.TextOf(152, 0)));
        Assert.AreEqual((0, 11), Part(f.TextOf(151, 1)));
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
    public void ItemsWithSeveralParticipantsKeepTheirPositionsAndPartsWhenRebuilt()
    {
        var chips = new Dictionary<int, Chip>();
        using var f = new Fixture(template: i => Column(Text(Title(i)), Stack().Width(20).Height(10).SelectionParticipant(chips[i] = new Chip(i)), Text(Body(i))));
        Drag(f.Ui, At((TextNode)f.List.LiveItemNode(3)!.Children[0], 2), At((TextNode)f.List.LiveItemNode(4)!.Children[2], 3));
        Assert.AreEqual((4, 2, 3), Position(f.Area.Focus), "the body is the item's third participant");
        f.Show(150);
        Assert.AreEqual("tle 3\n[chip 3]\nbody of 3\ntitle 4\n[chip 4]\nbod", f.Area.GetText());
        f.Show(0);
        Assert.AreEqual((0, 1), chips[3].Selected, "a chip built again takes its part");
        Assert.AreEqual((0, 1), chips[4].Selected);
        Assert.AreEqual((0, 0), chips[5].Selected);
    }

    private sealed class Chip(int key) : ISelectionParticipant
    {
        public (int Start, int End) Selected;

        public int Length => 1;

        public int HitTest(Point point) => point.X < 10 ? 0 : 1;

        public int GetRects(int start, int end, Span<Rect> rects) => 0;

        public void SetSelection(int start, int end) => Selected = (start, end);

        public void GetContent(int start, int end, SelectionContent content) =>
            content.Append("[chip " + key.ToString(CultureInfo.InvariantCulture) + "]");
    }

    [TestMethod]
    public void AContainerInAnItemSuppliesItsContentOnScreenOrNot()
    {
        using var f = new Fixture(template: i => Column(
            Text(Title(i)),
            Column(Text("a"), Text("b")).SelectionContent((part, content) =>
            {
                content.Append((part.IsWhole ? "[whole " : "[part ") + i.ToString(CultureInfo.InvariantCulture) + "]");
                return true;
            })));
        Drag(f.Ui, At(f.TextOf(1, 0), 0), At((TextNode)f.List.LiveItemNode(3)!.Children[1].Children[0], 1));
        const string Expected = "title 1\n[whole 1]\ntitle 2\n[whole 2]\ntitle 3\n[part 3]";
        Assert.AreEqual(Expected, f.Area.GetText(), "built items");
        f.Show(150);
        Assert.AreEqual(Expected, f.Area.GetText(), "built for the copy");
    }

    [TestMethod]
    public void AListNestedInAnItemSelectsAndCopiesThrough()
    {
        var groups = new StateList<int>();
        for (int i = 0; i < 40; i++)
            groups.Add(i);
        ListNode<int, int> outer = null!;
        int innerBuilt = 0, innerEnded = 0;
        using Harness ui = Harness.Open(() => Column((outer = List(() => groups, g => g, g => Column(
                Text("group " + g.ToString(CultureInfo.InvariantCulture)),
                List(() => Enumerable.Range(0, 6), j => j, j =>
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
    }

    private static int LiveInner(ListNode outer)
    {
        int live = 0;
        foreach ((_, Node item) in outer.Materialized)
            live += ((ListNode)item.Children[1]).MaterializedCount;
        return live;
    }

    [TestMethod]
    public void AListCanBeTheAreaItself()
    {
        ListNode<int, int> list = null!;
        using Harness ui = Harness.Open(() => Column((list = List(() => Enumerable.Range(0, 100), i => i, i => Column(Text(Title(i)), Text(Body(i))))).Grow().SelectionArea())
            .AlignItems(Align.Stretch), 200, 200);
        SelectionArea area = SelectionArea.Of(list)!;
        Assert.AreSame(list, area.Container);
        Drag(ui, At((TextNode)list.LiveItemNode(0)!.Children[1], 5), At((TextNode)list.LiveItemNode(2)!.Children[0], 3));
        Assert.AreEqual("of 0\ntitle 1\nbody of 1\ntit", area.GetText());
        area.SelectAll();
        Assert.AreEqual(Expected(Enumerable.Range(0, 100).ToArray(), (0, 0, 0), (99, 1, Body(99).Length)), area.GetText());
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
        Assert.AreEqual(f.Built - f.List.MaterializedCount, f.Ended);
    }

    [TestMethod]
    public void ScrollingAListWithASelectionElsewhereAllocatesNoMoreThanWithout()
    {
        long Measure(bool selected)
        {
            using var f = new Fixture(1000);
            if (selected)
                Drag(f.Ui, At(f.TextOf(0, 0), 1), At(f.TextOf(1, 1), 3));
            void Round()
            {
                for (int i = 300; i < 700; i += 9)
                {
                    f.List.ScrollBy(0, 9 * 28);
                    f.Ui.Settle();
                }

                f.Show(300);
            }

            f.Show(300);
            Round();
            Round();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Round();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

            long idle = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++)
                f.Ui.Window.Frame();
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - idle, "idle frames");
            return bytes;
        }

        long without = Measure(selected: false), with = Measure(selected: true);
        Console.WriteLine("allocation: scrolling 400 items: " + without.ToString(CultureInfo.InvariantCulture) + " bytes without a selection, " +
            with.ToString(CultureInfo.InvariantCulture) + " with one");
        Assert.IsLessThanOrEqualTo(without, with);
    }

    [TestMethod]
    public void DraggingAcrossItemsAllocatesNothing()
    {
        using var f = new Fixture();
        Point start = At(f.TextOf(1, 0), 2), middle = At(f.TextOf(3, 1), 3), far = At(f.TextOf(5, 0), 4);

        void Round()
        {
            f.Ui.Window.Down(start);
            f.Ui.Window.Move(middle);
            f.Ui.Settle();
            f.Ui.Window.Move(far);
            f.Ui.Settle();
            f.Ui.Window.Move(middle);
            f.Ui.Settle();
            f.Ui.Window.Up(middle);
            f.Ui.Settle();
        }

        for (int i = 0; i < 3; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            Round();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void ASelectionThroughAListReplaysAsAFullRepaint()
    {
        using var f = new Fixture();
        Drag(f.Ui, At(f.TextOf(1, 0), 2), At(f.TextOf(4, 1), 3));
        ControlTestSupport.AssertSameAsFullRepaint(f.Ui, "a selection through items");
        f.List.ScrollBy(0, 40);
        f.Ui.Settle();
        ControlTestSupport.AssertSameAsFullRepaint(f.Ui, "scrolled, items built with their parts");
        f.Show(100);
        f.Show(0);
        ControlTestSupport.AssertSameAsFullRepaint(f.Ui, "scrolled away and back");
    }

    // ---- The other lazy containers inside an area ----

    [TestMethod]
    public void ATableInAnAreaIsPassedOverWithoutBuildingItsRows()
    {
        int cells = 0;
        TableViewNode<int, int> table = null!;
        using Harness ui = Harness.Open(() => Column(
                Text("before"),
                table = TableView(() => Enumerable.Range(0, 500), r => r, TableViewColumn<int>("Number", r =>
                {
                    cells++;
                    return Text(r.ToString(CultureInfo.InvariantCulture));
                })).Height(150),
                Text("after"))
            .AlignItems(Align.Stretch).SelectionArea(), 300, 300);
        SelectionArea area = SelectionArea.Of(ui.All<TextNode>().First(t => t.Content == "before"))!;
        int built = cells;
        area.SelectAll();
        Assert.AreEqual("before\nNumber\nafter", area.GetText(), "rows take presses: their text is not the area's; a header that does not sort is text");
        Assert.AreEqual(built, cells);
        Assert.IsNull(SelectionArea.Of(ui.All<TextNode>().First(t => t.Content == "3")));
        ui.Host.Input.ClearFocus();
        ui.Settle();
        Assert.AreEqual("before\nNumber\nafter", area.GetText());
    }

    [TestMethod]
    public void ATreeInAnAreaIsPassedOverWithoutBuildingItsRows()
    {
        var roots = Enumerable.Range(0, 300).ToArray();
        int rows = 0;
        using Harness ui = Harness.Open(() => Column(
                Text("before"),
                TreeView(() => roots, r => r, _ => null, r =>
                {
                    rows++;
                    return Text("node " + r.ToString(CultureInfo.InvariantCulture));
                }).Height(150),
                Text("after"))
            .AlignItems(Align.Stretch).SelectionArea(), 300, 300);
        SelectionArea area = SelectionArea.Of(ui.All<TextNode>().First(t => t.Content == "before"))!;
        int built = rows;
        area.SelectAll();
        Assert.AreEqual("before\nafter", area.GetText());
        Assert.AreEqual(built, rows);
    }

    [TestMethod]
    public void AGridViewInAnAreaIsPassedOver()
    {
        using Harness ui = Harness.Open(() => Column(
                Text("before"),
                GridView(() => Enumerable.Range(0, 300), r => r, r => Text("tile " + r.ToString(CultureInfo.InvariantCulture))).Height(150),
                Text("after"))
            .AlignItems(Align.Stretch).SelectionArea(), 300, 300);
        SelectionArea area = SelectionArea.Of(ui.All<TextNode>().First(t => t.Content == "before"))!;
        area.SelectAll();
        Assert.AreEqual("before\nafter", area.GetText(), "tiles take presses");
        Assert.IsNull(SelectionArea.Of(ui.All<TextNode>().First(t => t.Content == "tile 0")));
    }

    [TestMethod]
    public void AHierarchyListInAnAreaCopiesItsRowsLikeAList()
    {
        var roots = Enumerable.Range(0, 100).ToArray();
        int built = 0, ended = 0;
        HierarchyListNode<int, int> list = null!;
        using Harness ui = Harness.Open(() => Column((list = HierarchyList(() => roots, r => r, _ => null, e =>
            {
                built++;
                Scope.CurrentScope!.CancellationToken.Register(() => ended++);
                return Text("row " + e.Item.ToString(CultureInfo.InvariantCulture));
            })).Grow())
            .AlignItems(Align.Stretch).SelectionArea(), 200, 200);
        SelectionArea area = SelectionArea.Of(list)!;
        area.SelectAll();
        Assert.AreEqual(string.Join("\n", roots.Select(r => "row " + r.ToString(CultureInfo.InvariantCulture))), area.GetText());
        Assert.AreEqual(built - list.MaterializedCount, ended);
        list.ScrollToIndex(90);
        ui.Settle();
        Assert.AreEqual((0, 6), Part(ui.All<TextNode>().First(t => t.Content == "row 95")));
    }
}
