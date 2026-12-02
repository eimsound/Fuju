using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// Selection areas: one selection across the text (and custom participants) of a subtree, by the pointer and the
/// keyboard; what takes part; copying; scrolling at an edge; the tree changing under a selection; what a moving
/// selection repaints and allocates.
/// </summary>
[TestClass]
public sealed class SelectionAreaTests
{
    private const float Advance = 7;

    /// <summary>A window point on the caret position <paramref name="index"/> of a text, on its first line.</summary>
    private static Point At(TextNode text, int index)
    {
        Rect bounds = text.BoundsInWindow;
        Rect caret = SelectableText.CaretRect(text, index);
        return new Point(bounds.X + caret.X + 0.5f, bounds.Y + caret.Y + (caret.Height / 2));
    }

    private static Point Mid(Rect r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));

    private static void Drag(Harness ui, Point from, Point to, int clicks = 1, KeyModifiers modifiers = KeyModifiers.None)
    {
        ui.Window.Move(from);
        ui.Window.Down(from, clickCount: clicks, modifiers: modifiers);
        ui.Window.Move(to);
        ui.Window.Up(to, clickCount: clicks, modifiers: modifiers);
        ui.Settle();
    }

    private static void Click(Harness ui, Point at, int clicks = 1, KeyModifiers modifiers = KeyModifiers.None) => Drag(ui, at, at, clicks, modifiers);

    private static (int, int) Part(TextNode text) =>
        text.Behavior is SelectableText part ? (part.SelectionStart, part.SelectionEnd) : (0, 0);

    private static Harness ThreeTexts(out TextNode a, out TextNode b, out TextNode c, out Node column)
    {
        TextNode first = null!, second = null!, third = null!;
        Node area = null!;
        Harness ui = Harness.Open(() => area = Column(first = Text("alpha one"), second = Text("beta two"), third = Text("gamma three")).SelectionArea());
        (a, b, c, column) = (first, second, third, area);
        return ui;
    }

    [TestMethod]
    public void ADragSelectsAcrossTextsForwardAndBackward()
    {
        using Harness ui = ThreeTexts(out TextNode a, out TextNode b, out TextNode c, out Node column);
        SelectionArea area = SelectionArea.Of(a)!;
        Assert.AreSame(column, area.Container);
        Assert.AreSame(area, SelectionArea.Of(c));

        Drag(ui, At(a, 6), At(b, 4));
        Assert.AreEqual("one\nbeta", area.GetText());
        Assert.AreEqual((6, 9), Part(a));
        Assert.AreEqual((0, 4), Part(b));
        Assert.IsNull(c.Behavior, "text never selected has no part and no layers");
        Assert.IsTrue(column.IsFocused, "the area took focus from the press");

        Drag(ui, At(a, 2), At(c, 5));
        Assert.AreEqual("pha one\nbeta two\ngamma", area.GetText());

        Drag(ui, At(c, 5), At(a, 2));
        Assert.AreEqual("pha one\nbeta two\ngamma", area.GetText(), "backward");
        Assert.AreEqual((2, 9), Part(a));
        Assert.AreEqual((0, 8), Part(b));
        Assert.AreEqual((0, 5), Part(c));

        Drag(ui, At(b, 1), At(b, 3));
        Assert.AreEqual("et", area.GetText());
        Assert.AreEqual((0, 0), Part(a), "the parts outside the new selection are cleared");
        Assert.AreEqual((0, 0), Part(c));
    }

    [TestMethod]
    public void DoubleAndTripleClicksSelectWordsAndParagraphsAndDragOnByThem()
    {
        using Harness ui = ThreeTexts(out TextNode a, out TextNode b, out TextNode c, out _);
        SelectionArea area = SelectionArea.Of(a)!;
        Click(ui, At(a, 7), clicks: 2);
        Assert.AreEqual("one", area.GetText());

        Drag(ui, At(a, 7), At(c, 2), clicks: 2);
        Assert.AreEqual("one\nbeta two\ngamma", area.GetText(), "dragging after a double click extends by words");
        Drag(ui, At(c, 7), At(b, 6), clicks: 2);
        Assert.AreEqual("two\ngamma three", area.GetText(), "backward, from the end of the first word");

        Click(ui, At(b, 2), clicks: 3);
        Assert.AreEqual("beta two", area.GetText());
        Drag(ui, At(b, 2), At(c, 1), clicks: 3);
        Assert.AreEqual("beta two\ngamma three", area.GetText(), "by paragraphs");
    }

    [TestMethod]
    public void ShiftClickExtendsTheSelection()
    {
        using Harness ui = ThreeTexts(out TextNode a, out _, out TextNode c, out _);
        SelectionArea area = SelectionArea.Of(a)!;
        Click(ui, At(a, 2));
        Assert.IsFalse(area.HasSelection, "a click leaves a caret");
        Click(ui, At(c, 3), modifiers: KeyModifiers.Shift);
        Assert.AreEqual("pha one\nbeta two\ngam", area.GetText());
    }

    [TestMethod]
    public void ShiftWithTheMovementKeysCrossesFromTextToText()
    {
        using Harness ui = ThreeTexts(out TextNode a, out TextNode b, out _, out _);
        SelectionArea area = SelectionArea.Of(a)!;
        Click(ui, At(a, 9));
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual("\n", area.GetText(), "the end of one text and the start of the next are a step apart");
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual("\nb", area.GetText());
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("\nbeta ", area.GetText(), "by word");
        ui.Window.KeyDown(NamedKey.End, KeyModifiers.Shift);
        Assert.AreEqual("\nbeta two", area.GetText(), "to the paragraph's end");
        ui.Window.KeyDown(NamedKey.End, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("\nbeta two\ngamma three", area.GetText(), "to the area's end");
        ui.Window.KeyDown(NamedKey.Home, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("alpha one", area.GetText(), "to the area's start");

        Click(ui, At(b, 0));
        ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Shift);
        Assert.AreEqual("\n", area.GetText(), "back across the boundary");
        ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("one\n", area.GetText());
        ui.Window.KeyDown(NamedKey.Home, KeyModifiers.Shift);
        Assert.AreEqual("alpha one\n", area.GetText());
    }

    [TestMethod]
    public void ShiftWithUpAndDownMovesByLinesWithinATextAndFromTextToText()
    {
        TextNode a = null!, b = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("one two three four").Wrap().Width(9 * Advance), b = Text("five six")).SelectionArea());
        SelectionArea area = SelectionArea.Of(a)!;
        Click(ui, At(a, 2));
        ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Shift);
        Assert.AreEqual("e two th", area.GetText(), "to the same place across on the text's next line");
        ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Shift);
        Assert.AreEqual("e two three fo", area.GetText());
        ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Shift);
        Assert.AreEqual("e two three four\nfi", area.GetText(), "from a text's last line into the next text");
        ui.Window.KeyDown(NamedKey.ArrowDown, KeyModifiers.Shift);
        Assert.AreEqual("e two three four\nfive six", area.GetText(), "on the area's last line, to its end");
        ui.Window.KeyDown(NamedKey.ArrowUp, KeyModifiers.Shift);
        Assert.AreEqual("e two three four", area.GetText(), "up from a text into the last line of the one before");
        for (int i = 0; i < 3; i++)
            ui.Window.KeyDown(NamedKey.ArrowUp, KeyModifiers.Shift);
        Assert.AreEqual("on", area.GetText(), "and back up, to the area's start from its first line");
    }

    [TestMethod]
    public void SelectAllAndCopyPutALineBreakBetweenTexts()
    {
        TextNode a = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("alpha one"), Text(""), Text("beta two"), Text(Span("see "), Hyperlink("docs", () => { }))).SelectionArea());
        Click(ui, At(a, 1));
        ui.Window.KeyDown('a', KeyModifiers.Control);
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("alpha one\nbeta two\nsee docs", ui.Platform.TestClipboard.Text, "an empty text adds no line; a link's text is the text's");
        Assert.AreEqual("alpha one\nbeta two\nsee docs", SelectionArea.Of(a)!.GetText());

        SelectionArea.Of(a)!.Clear();
        Assert.IsFalse(SelectionArea.Of(a)!.Copy(), "nothing to copy");
    }

    [TestMethod]
    public void APressOnALinkOrAButtonClicksAndSelectsNothing()
    {
        int links = 0, buttons = 0;
        TextNode text = null!, after = null!;
        Node button = null!;
        using Harness ui = Harness.Open(() => Column(
                text = Text(Span("see "), Hyperlink("docs", () => links++)),
                button = Button("Go", () => buttons++),
                after = Text("after"))
            .SelectionArea().AlignItems(Align.Start));
        SelectionArea area = SelectionArea.Of(text)!;
        HyperlinkNode link = ui.One<HyperlinkNode>();

        Click(ui, Mid(link.BoundsInWindow));
        Assert.AreEqual(1, links);
        Assert.IsFalse(area.HasSelection);
        Assert.IsTrue(link.IsFocused);

        Click(ui, Mid(button.BoundsInWindow));
        Assert.AreEqual(1, buttons, "a press on a button is its click");
        Drag(ui, Mid(button.BoundsInWindow), At(after, 3));
        Assert.IsFalse(area.HasSelection, "a drag from it starts no selection");
        Assert.IsNull(SelectionArea.Of(ui.All<TextNode>().Single(t => t.Content == "Go")), "a button's text is not the area's");

        // Links in the text stay Tab stops; the area is none.
        Assert.IsTrue(link.IsTabStop);
        Assert.IsFalse(area.Container.IsTabStop);
    }

    [TestMethod]
    public void AnExcludedSubtreeAndTheTextOfControlsAndTextBoxesAreLeftOut()
    {
        TextNode first = null!, skipped = null!, last = null!;
        using Harness ui = Harness.Open(() => Column(
                first = Text("first"),
                Column(skipped = Text("skipped")).SelectionArea(false),
                Button("Go", () => { }),
                CheckBox("Check", () => false, _ => { }),
                TextField("field").Header("Head"),
                last = Text("last"))
            .SelectionArea(), 300, 400);
        SelectionArea area = SelectionArea.Of(first)!;
        Assert.IsNull(SelectionArea.Of(skipped));
        Assert.IsNull(SelectionArea.Of(ui.All<TextNode>().Single(t => t.Content == "Head")));
        area.SelectAll();
        Assert.AreEqual("first\nlast", area.GetText());
        area.Clear();

        Drag(ui, Mid(skipped.BoundsInWindow), At(last, 2));
        Assert.IsFalse(area.HasSelection, "a press in an excluded block starts nothing");
    }

    [TestMethod]
    public void ANestedAreaIsIndependent()
    {
        TextNode a = null!, n1 = null!, n2 = null!, c = null!;
        using Harness ui = Harness.Open(() => Column(
                a = Text("outer one"),
                Column(n1 = Text("inner one"), n2 = Text("inner two")).SelectionArea(),
                c = Text("outer two"))
            .SelectionArea());
        SelectionArea outer = SelectionArea.Of(a)!, inner = SelectionArea.Of(n1)!;
        Assert.AreNotSame(outer, inner);
        Assert.AreSame(outer, SelectionArea.Of(c));

        outer.SelectAll();
        Assert.AreEqual("outer one\nouter two", outer.GetText(), "the outer selection passes over the inner area");
        Assert.IsNull(n1.Behavior);

        Drag(ui, At(n1, 6), At(n2, 5));
        Assert.AreEqual("one\ninner", inner.GetText());
        Assert.AreEqual("outer one\nouter two", outer.GetText(), "each area keeps its own selection");

        Drag(ui, At(a, 6), At(n2, 3));
        Assert.DoesNotContain("inner", outer.GetText(), "a drag over the inner area does not reach into it");
    }

    [TestMethod]
    public void AJoinedAreaIsAnAreaOnItsOwnAndPartOfTheAreaAroundIt()
    {
        static Node Document(out TextNode title, out TextNode body) =>
            Column(title = Text("# Title"), Row(body = Text("body text").Selectable()))
                .SelectionArea(SelectionAreaMode.Joined)
                .SelectionContent((part, content) =>
                {
                    if (!part.IsWhole)
                        return false;
                    content.Append("Title body");
                    content.Set("text/markdown", "# Title\n\nbody text");
                    return true;
                });

        // On its own it is an area, the outermost joining one: selectable text inside is part of it.
        TextNode t1 = null!, b1 = null!;
        Node alone = null!;
        using (Harness ui = Harness.Open(() => Column(Text("above"), alone = Document(out t1, out b1))))
        {
            SelectionArea area = SelectionArea.Of(t1)!;
            Assert.AreSame(alone, area.Container);
            Assert.AreSame(area, SelectionArea.Of(b1));
            Drag(ui, At(t1, 2), At(b1, 4));
            Assert.AreEqual("Title\nbody", area.GetText());
            Assert.IsTrue(alone.IsFocused, "it took focus as an area does");
            ui.Window.KeyDown('a', KeyModifiers.Control);
            ui.Window.KeyDown('c', KeyModifiers.Control);
            Assert.AreEqual("Title body", ui.Platform.TestClipboard.Text);
            Assert.AreEqual("# Title\n\nbody text", ui.Platform.TestClipboard.GetFormat("text/markdown"));
        }

        // Inside an area it is part of that area.
        TextNode before = null!, t2 = null!, b2 = null!, after = null!;
        Node page = null!, joined = null!;
        using (Harness ui = Harness.Open(() => page = Column(before = Text("before"), joined = Document(out t2, out b2), after = Text("after")).SelectionArea()))
        {
            SelectionArea outer = SelectionArea.Of(before)!;
            Assert.AreSame(page, outer.Container);
            Assert.AreSame(outer, SelectionArea.Of(t2));
            Assert.AreSame(outer, SelectionArea.Of(b2));
            Assert.AreSame(outer, SelectionArea.Of(joined));

            Drag(ui, At(before, 3), At(b2, 4));
            Assert.AreEqual("ore\n# Title\nbody", outer.GetText(), "from the text outside into it");
            Assert.IsTrue(page.IsFocused, "the outer area took the press and the focus");
            Drag(ui, At(t2, 2), At(after, 2));
            Assert.AreEqual("Title\nbody text\naf", outer.GetText(), "from inside it out, the press on its own node");
            Drag(ui, At(before, 3), At(after, 2));
            Assert.AreEqual("ore\nTitle body\naf", outer.GetText(), "through it, where its provider supplies the whole of it");

            ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
            Assert.AreEqual("ore\nTitle body\naft", outer.GetText(), "the keys are the outer area's, wherever the press was");
            ui.Window.KeyDown('a', KeyModifiers.Control);
            ui.Window.KeyDown('c', KeyModifiers.Control);
            Assert.AreEqual("before\nTitle body\nafter", ui.Platform.TestClipboard.Text);
            Assert.AreEqual("# Title\n\nbody text", ui.Platform.TestClipboard.GetFormat("text/markdown"), "its provider's formats are in the outer copy");
        }
    }

    [TestMethod]
    public void SelectableTextInsideAnAreaIsPartOfIt()
    {
        TextNode a = null!, b = null!;
        Node column = null!;
        using Harness ui = Harness.Open(() => column = Column(a = Text("alpha"), b = Text("beta").Selectable()).SelectionArea());
        SelectionArea area = SelectionArea.Of(a)!;
        Assert.AreSame(area, SelectionArea.Of(b));
        Drag(ui, At(b, 0), At(b, 3));
        Assert.AreEqual("bet", area.GetText());
        Drag(ui, At(a, 1), At(b, 2));
        Assert.AreEqual("lpha\nbe", area.GetText());
        Assert.IsTrue(column.IsFocused, "the area has focus, not the text");
    }

    private sealed class Picture : ISelectionParticipant
    {
        public (int Start, int End) Selected;

        public int Length => 1;

        public int HitTest(Point point) => point.X < 20 ? 0 : 1;

        public int GetRects(int start, int end, Span<Rect> rects)
        {
            if (end <= start)
                return 0;
            rects[0] = new Rect(0, 0, 40, 20);
            return 1;
        }

        public void SetSelection(int start, int end) => Selected = (start, end);

        public void GetContent(int start, int end, SelectionContent content)
        {
            content.Append("[picture]");
            content.Set("text/html", "<img alt=\"picture\">");
        }
    }

    [TestMethod]
    public void ACustomParticipantIsHitSelectedAndCopied()
    {
        var picture = new Picture();
        TextNode a = null!, c = null!;
        Node node = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("before"), node = Stack().Width(40).Height(20).SelectionParticipant(picture), c = Text("after"))
            .SelectionArea().AlignItems(Align.Start));
        SelectionArea area = SelectionArea.Of(node)!;

        Drag(ui, At(a, 3), At(c, 2));
        Assert.AreEqual((0, 1), picture.Selected);
        Assert.AreEqual("ore\n[picture]\naf", area.GetText());

        Rect bounds = node.BoundsInWindow;
        Drag(ui, At(a, 3), new Point(bounds.X + 5, Mid(bounds).Y));
        Assert.AreEqual((0, 0), picture.Selected, "its left half is its start");
        Drag(ui, At(a, 3), new Point(bounds.X + 30, Mid(bounds).Y));
        Assert.AreEqual((0, 1), picture.Selected, "its right half its end");
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("ore\n[picture]", ui.Platform.TestClipboard.Text);
        Assert.AreEqual("<img alt=\"picture\">", ui.Platform.TestClipboard.GetFormat("text/html"));

        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual("ore\n[picture]\n", area.GetText(), "the keys step past it into the next text");
        area.Clear();
        Assert.AreEqual((0, 0), picture.Selected);
    }

    [TestMethod]
    public void AContainerSuppliesTheContentOfItsPart()
    {
        SelectionPart seen = default;
        bool innerAsked = false;
        TextNode intro = null!, title = null!, body = null!, end = null!;
        using Harness ui = Harness.Open(() => Column(
                intro = Text("intro"),
                Column(
                        title = Text("# Title"),
                        body = Text("body").SelectionContent((_, _) => innerAsked = true))
                    .SelectionContent((part, content) =>
                    {
                        seen = part;
                        content.Append(part.IsWhole ? "WHOLE" : "PART");
                        content.Set("text/markdown", "# Title\n\nbody");
                        return true;
                    }),
                end = Text("end"),
                Text("plain").SelectionContent((_, _) => false))
            .SelectionArea());
        SelectionArea area = SelectionArea.Of(intro)!;
        Click(ui, At(intro, 1));
        ui.Window.KeyDown('a', KeyModifiers.Control);
        ui.Window.KeyDown('c', KeyModifiers.Control);
        Assert.AreEqual("intro\nWHOLE\nend\nplain", ui.Platform.TestClipboard.Text, "a provider that declines leaves its text as it is");
        Assert.AreEqual("# Title\n\nbody", ui.Platform.TestClipboard.GetFormat("text/markdown"));
        Assert.IsTrue(seen.IsWhole);
        Assert.AreSame(title, seen.StartNode);
        Assert.AreSame(body, seen.EndNode);
        Assert.AreEqual(4, seen.EndOffset);
        Assert.IsFalse(innerAsked, "a provider inside one that answered is not asked");

        Drag(ui, At(title, 2), At(end, 1));
        Assert.AreEqual("PART\ne", area.GetText());
        Assert.IsFalse(seen.IsWhole);
        Assert.AreSame(title, seen.StartNode);
        Assert.AreEqual(2, seen.StartOffset);
        Assert.AreSame(body, seen.EndNode);
        Assert.AreEqual(4, seen.EndOffset);
    }

    [TestMethod]
    public void DraggingBeyondAScrollViewsEdgeScrollsItWhileThePointerIsHeldThere()
    {
        var lines = new TextNode[40];
        ScrollViewNode scroll = null!;
        using Harness ui = Harness.Open(() =>
        {
            var nodes = new Node[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                nodes[i] = lines[i] = Text("line " + i);
            return Column(scroll = ScrollView(Column(nodes).SelectionArea()).Height(100));
        }, 200, 300);
        SelectionArea area = SelectionArea.Of(lines[0])!;

        ui.Window.Down(At(lines[1], 0));
        ui.Window.Move(new Point(190, 150));
        Assert.EndsWith("line 7", area.GetText(), "the selection follows the content at the edge");
        Assert.IsTrue(area.IsEdgeScrolling);
        for (int i = 0; i < 20; i++)
            ui.Window.Frame();
        Assert.IsGreaterThan(100, scroll.ScrollOffset.Y, "held beyond the edge, the view scrolls with the clock");
        string text = area.GetText();
        int last = int.Parse(text[(text.LastIndexOf(' ') + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsGreaterThan(14, last, "and the selection extends as content arrives");

        ui.Window.Move(new Point(10, 50));
        ui.Window.Frame();
        ui.Window.Frame();
        float offset = scroll.ScrollOffset.Y;
        Assert.IsFalse(area.IsEdgeScrolling, "back inside, it stops");
        ui.Window.Move(new Point(10, -40));
        ui.Window.Frame();
        ui.Window.Frame();
        Assert.IsLessThan(offset, scroll.ScrollOffset.Y, "above the top edge it scrolls back");
        ui.Window.Up(new Point(10, -40));
        ui.Settle();
        Assert.IsFalse(area.IsEdgeScrolling);
        Assert.IsFalse(ui.Window.FramePending, "a released drag asks for no frames");
    }

    [TestMethod]
    public void TextChangingInAMemberKeepsTheSelectionOnItsText()
    {
        var second = new Signal<string>("beta two");
        TextNode a = null!, b = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("alpha one"), b = Text(() => second.Value), Text("gamma")).SelectionArea());
        SelectionArea area = SelectionArea.Of(a)!;
        Drag(ui, At(a, 6), At(b, 4));
        Assert.AreEqual("one\nbeta", area.GetText());

        second.Value = "beta two and more";
        ui.Settle();
        Assert.AreEqual("one\nbeta", area.GetText(), "text appended after the selection leaves it alone");
        second.Value = "a beta two and more";
        ui.Settle();
        Assert.AreEqual("one\na beta", area.GetText(), "text inserted before its end moves the end with the text");
        Assert.AreEqual((0, 6), Part(b));
    }

    [TestMethod]
    public void AMemberLeavingTheTreeDropsOnlyASelectionThatEndsInIt()
    {
        var shown = new Signal<bool>(true);
        TextNode a = null!, b = null!, c = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("alpha one"), Show(() => shown.Value, () => b = Text("beta two")), c = Text("gamma three")).SelectionArea());
        SelectionArea area = SelectionArea.Of(a)!;
        Drag(ui, At(a, 2), At(b, 3));
        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(area.HasSelection, "its end is gone");
        Assert.AreEqual((0, 0), Part(a));
        Assert.IsNull(area.Anchor.Node);

        shown.Value = true;
        ui.Settle();
        Drag(ui, At(a, 2), At(c, 3));
        shown.Value = false;
        ui.Settle();
        Assert.AreEqual("pha one\ngam", area.GetText(), "a member between the ends leaves the rest selected");
        shown.Value = true;
        ui.Settle();
        Assert.AreEqual((0, 8), Part(b), "text that comes back between the ends takes its part");
        Assert.AreEqual("pha one\nbeta two\ngam", area.GetText());
        ControlTestSupport.AssertSameAsFullRepaint(ui, "a member mounted inside the selection");
    }

    private static SemanticRecord? RecordOf(SemanticRecord record, Node node)
    {
        if (record.Node == node)
            return record;
        for (int i = 0; i < record.ChildCount; i++)
        {
            if (RecordOf(record.Children[i], node) is { } found)
                return found;
        }

        return null;
    }

    private static (int, int) ExposedSelection(SemanticTree tree, Node node)
    {
        SemanticProperties properties = RecordOf(tree.Root!, node)!.Properties;
        return (properties.SelectionAnchor, properties.SelectionFocus);
    }

    [TestMethod]
    public void EachMemberTextExposesItsPartAndTheAreaCopies()
    {
        TextNode a = null!, b = null!, c = null!;
        Node column = null!;
        using Harness ui = Harness.Open(() => column = Column(a = Text("alpha one"), b = Text("beta two"), c = Text("gamma three")).SelectionArea());
        SemanticTree tree = Activate(ui);
        SemanticRecord area = RecordOf(tree.Root!, column)!;
        CollectionAssert.Contains(area.Properties.CustomActions, "Copy");
        Assert.AreNotEqual(SemanticActions.None, RecordOf(tree.Root!, c)!.Properties.Actions & SemanticActions.SetTextSelection, "member text takes a selection");

        Drag(ui, At(a, 6), At(b, 4));
        Settle(ui);
        Assert.AreEqual((6, 9), ExposedSelection(tree, a));
        Assert.AreEqual((0, 4), ExposedSelection(tree, b));
        Assert.AreEqual((0, 0), ExposedSelection(tree, c));

        Assert.IsTrue(tree.Perform(area.Id, new SemanticActionRequest(SemanticAction.CustomAction) { CustomAction = 0 }));
        Settle(ui);
        Assert.AreEqual("one\nbeta", ui.Platform.TestClipboard.Text);

        Assert.IsTrue(tree.Perform(RecordOf(tree.Root!, c)!.Id, new SemanticActionRequest(SemanticAction.SetTextSelection) { SelectionAnchor = 0, SelectionFocus = 5 }));
        Settle(ui);
        Assert.AreEqual("gamma", SelectionArea.Of(c)!.GetText(), "a selection set in one text replaces the area's");
        Assert.AreEqual((0, 0), ExposedSelection(tree, a));
    }

    [TestMethod]
    public void TheCursorIsTheTextCursorOverTextOnly()
    {
        TextNode a = null!;
        Node button = null!, gap = null!;
        using Harness ui = Harness.Open(() => Column(a = Text("alpha"), button = Button("Go", () => { }), gap = Stack().Height(20)).SelectionArea());
        ui.Window.Move(At(a, 2));
        Assert.AreEqual(CursorShape.Text, ui.Window.Cursor);
        ui.Window.Move(Mid(button.BoundsInWindow));
        Assert.AreEqual(CursorShape.Arrow, ui.Window.Cursor);
        ui.Window.Move(Mid(gap.BoundsInWindow));
        Assert.AreEqual(CursorShape.Arrow, ui.Window.Cursor);
    }

    [TestMethod]
    public void AMovingSelectionRepaintsOnlyTheLayersWhosePartChanged()
    {
        using Harness ui = ThreeTexts(out TextNode a, out TextNode b, out TextNode c, out _);
        ui.Window.Down(At(a, 2));
        ui.Window.Move(At(b, 3));
        ui.Settle();
        var partA = (SelectableText)a.Behavior!;
        var partB = (SelectableText)b.Behavior!;
        int paintedA = partA.SelectionLayer.PaintCount, paintedB = partB.SelectionLayer.PaintCount;

        ui.Window.Move(At(b, 6));
        ui.Window.Frame();
        Assert.AreEqual(paintedA, partA.SelectionLayer.PaintCount, "the first text's part did not change");
        Assert.IsGreaterThan(paintedB, partB.SelectionLayer.PaintCount);
        Assert.IsNull(c.Behavior, "the third text was never reached");
        Assert.IsLessThanOrEqualTo(4, ui.Host.PaintContext!.PaintedNodes, "the layer and its ancestors, not the glyphs");
        ui.Window.Up(At(b, 6));
    }

    [TestMethod]
    public void ASelectionAcrossTextsAndALinkReplaysAsAFullRepaint()
    {
        TextNode a = null!, b = null!, c = null!;
        using Harness ui = Harness.Open(() => Column(
                a = Text("alpha one"),
                b = Text(Span("see "), Span("bold").Bold(), Hyperlink(" docs", () => { })),
                c = Text("gamma three").Wrap().Width(40))
            .SelectionArea().AlignItems(Align.Start));
        Drag(ui, At(a, 2), At(b, 6));
        ControlTestSupport.AssertSameAsFullRepaint(ui, "across two texts");
        ui.Window.Down(At(a, 2));
        ui.Window.Move(new Point(c.BoundsInWindow.X + 10, c.BoundsInWindow.Bottom - 3));
        ui.Window.FrameAtSameTime();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "across three, into a wrapped text");
        ui.Window.Move(At(a, 5));
        ui.Window.FrameAtSameTime();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "back into the first");
        ui.Window.Up(At(a, 5));
    }

    [TestMethod]
    public void AMirroredAreaSelectsRightToLeftTextInVisualOrder()
    {
        const string First = "אאא בבב", Second = "גגג דדד";
        TextNode a = null!, b = null!;
        using Harness ui = Harness.Open(() => Column(a = Text(First), b = Text(Second), Text("latin")).SelectionArea().AlignItems(Align.Start), 300, 200);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        SelectionArea area = SelectionArea.Of(a)!;
        Assert.IsGreaterThan(At(a, 4).X, At(a, 0).X, "the text starts at the right");

        Drag(ui, At(a, 4), At(b, 3));
        Assert.AreEqual(First[4..] + "\n" + Second[..3], area.GetText(), "the drag goes leftwards");
        ui.Window.KeyDown(NamedKey.ArrowLeft, KeyModifiers.Shift);
        Assert.AreEqual(First[4..] + "\n" + Second[..4], area.GetText(), "Left extends forward in mirrored layout");
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual(First[4..] + "\n" + Second[..2], area.GetText());
        ui.Settle();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "a mirrored selection across texts");
    }

    [TestMethod]
    public void DraggingAcrossTextsAllocatesNothing()
    {
        using Harness ui = ThreeTexts(out TextNode a, out TextNode b, out TextNode c, out _);
        Point start = At(a, 2), middle = At(b, 3), far = At(c, 7), back = At(a, 5);

        void Round()
        {
            ui.Window.Down(start);
            ui.Window.Move(middle);
            ui.Settle();
            ui.Window.Move(far);
            ui.Settle();
            ui.Window.Move(back);
            ui.Settle();
            ui.Window.Move(far);
            ui.Settle();
            ui.Window.Up(far);
            ui.Settle();
            ui.Window.Frame();
        }

        for (int i = 0; i < 3; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++)
            Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("allocation: 30 drags across three texts: " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
    }
}
