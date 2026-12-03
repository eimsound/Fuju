using System.Globalization;
using System.Text;
using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>The semantic tree against the fake platform: what is exposed, how it follows changes, and what it costs.</summary>
[TestClass]
public sealed class SemanticTreeTests
{
    /// <summary>Delivers frames until every window is idle, allowing for the controls' animations.</summary>
    internal static void Settle(Harness h)
    {
        for (int round = 0; round < 50; round++)
        {
            int delivered = 0;
            for (int i = 0; i < h.Platform.Windows.Count; i++)
                delivered += h.Platform.Windows[i].Settle(400);
            h.Platform.DrainPosted();
            if (delivered == 0)
                return;
        }
    }

    internal static SemanticTree Activate(Harness h)
    {
        SemanticTree tree = h.Host.Semantics ?? throw new AssertFailedException("The window has no semantic tree.");
        tree.Activate();
        Settle(h);
        return tree;
    }

    /// <summary>The tree as text: one line per element, "Role 'name' = value", indented by depth.</summary>
    internal static string Dump(SemanticTree tree)
    {
        var text = new StringBuilder();
        Write(tree.Root!, 0);
        return text.ToString();

        void Write(SemanticRecord record, int depth)
        {
            SemanticProperties p = record.Properties;
            text.Append(' ', depth * 2).Append(record.Kind == SemanticRecordKind.TextRun ? "TextRun" : p.Role.ToString());
            if (p.Name is not null)
                text.Append(" '").Append(p.Name).Append('\'');
            if (p.Value is not null)
                text.Append(" = '").Append(p.Value).Append('\'');
            text.Append('\n');
            for (int i = 0; i < record.ChildCount; i++)
                Write(record.Children[i], depth + 1);
        }
    }

    internal static SemanticRecord FindElement(SemanticTree tree, SemanticRole role, string? name = null)
    {
        SemanticRecord? found = Search(tree.Root!);
        return found ?? throw new AssertFailedException($"No {role} '{name}' in\n{Dump(tree)}");

        SemanticRecord? Search(SemanticRecord record)
        {
            if (record.Properties.Role == role && (name is null || record.Properties.Name == name))
                return record;
            for (int i = 0; i < record.ChildCount; i++)
            {
                if (Search(record.Children[i]) is { } inside)
                    return inside;
            }

            return null;
        }
    }

    private static Node Counter(Signal<int> count) =>
        Column(
            Text(() => $"Clicked {count.Value} times"),
            Row(Button("-", () => count.Value--), Button("+", () => count.Value++)).Gap(8),
            Show(() => count.Value >= 10, () => Text("That is plenty"))).Padding(16).Gap(12);

    [TestMethod]
    public void NothingIsBuiltUntilAnAssistiveTechnologyAsks()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = h.Host.Semantics!;
        Assert.IsFalse(tree.IsActive);
        Assert.IsNull(h.Host.ActiveSemantics);
        Assert.AreEqual(0, tree.Count);
        count.Value = 3;
        Settle(h);
        Assert.AreEqual(0, tree.Count);
        Assert.AreEqual(0, h.Window.Accessibility!.Changes);
    }

    [TestMethod]
    public void TheCounterIsAWindowWithItsTextAndTwoButtonsNamedByTheirLabels()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = Activate(h);
        Assert.AreEqual("Window 'Test'\n  Label = 'Clicked 0 times'\n  Button '-'\n  Button '+'\n", Dump(tree));
        SemanticRecord plus = FindElement(tree, SemanticRole.Button, "+");
        Assert.AreEqual(SemanticActions.Click | SemanticActions.Focus, plus.Properties.Actions);
    }

    [TestMethod]
    public void AChangeSendsOnlyTheElementsThatChanged()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = Activate(h);
        _ = AccessKitUpdate(tree);
        int changes = h.Window.Accessibility!.Changes, elements = h.Window.Accessibility.ChangedElements;

        count.Value = 1;
        Settle(h);
        Assert.AreEqual("Clicked 1 times", FindElement(tree, SemanticRole.Label).Properties.Value);
        Assert.IsGreaterThan(changes, h.Window.Accessibility.Changes);
        Assert.AreEqual(elements + 1, h.Window.Accessibility.ChangedElements, "Only the label changed.");

        count.Value = 10;
        Settle(h);
        StringAssert.Contains(Dump(tree), "Label = 'That is plenty'");
        count.Value = 2;
        Settle(h);
        Assert.IsFalse(Dump(tree).Contains("plenty", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnActionTakesTheClickPath()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        SemanticTree tree = Activate(h);
        SemanticRecord plus = FindElement(tree, SemanticRole.Button, "+");
        Assert.IsTrue(tree.Perform(plus.Id, new SemanticActionRequest(SemanticAction.Click)));
        Assert.IsTrue(tree.Perform(plus.Id, new SemanticActionRequest(SemanticAction.Click)));
        Settle(h);
        Assert.AreEqual(2, count.Value);
        Assert.IsTrue(tree.Perform(plus.Id, new SemanticActionRequest(SemanticAction.Focus)));
        Assert.AreEqual(plus.Id, tree.FocusId);
    }

    [TestMethod]
    public void FocusIsSentAtOnceOutsideAFrame()
    {
        Node? second = null;
        using var h = Harness.Open(() => Column(Button("A", () => { }), second = Button("B", () => { })));
        SemanticTree tree = Activate(h);
        _ = AccessKitUpdate(tree);
        int changes = h.Window.Accessibility!.Changes;
        second!.Focus();
        Assert.AreEqual(changes + 1, h.Window.Accessibility.Changes, "The focus change was sent without waiting for a frame.");
        Assert.AreEqual(SemanticTree.Find(second)!.Id, tree.FocusId);
    }

    [TestMethod]
    public void ADisabledNodeAndEverythingInItAreDisabled()
    {
        var enabled = new Signal<bool>(true);
        using var h = Harness.Open(() => Column(Button("A", () => { }), Text("x")).Enabled(() => enabled.Value));
        SemanticTree tree = Activate(h);
        Assert.AreEqual(0, (int)(FindElement(tree, SemanticRole.Button, "A").Properties.Flags & SemanticFlags.Disabled));
        enabled.Value = false;
        Settle(h);
        Assert.AreNotEqual(0, (int)(FindElement(tree, SemanticRole.Button, "A").Properties.Flags & SemanticFlags.Disabled));
        Assert.IsFalse(tree.Perform(FindElement(tree, SemanticRole.Button, "A").Id, new SemanticActionRequest(SemanticAction.Click)));
    }

    [TestMethod]
    public void ModifiersNameDescribeHideAndRelate()
    {
        TextNode label = Text("Volume");
        var name = new Signal<string?>("First");
        using var h = Harness.Open(() => Column(
            label,
            Column(Text("not shown")).AccessibilityHidden(),
            Row().Clickable(() => { }).AccessibleName(() => name.Value).AccessibleDescription("More"),
            Row().Focusable().LabelledBy(label).Role(SemanticRole.Slider),
            Text("Title").Heading(2)));
        SemanticTree tree = Activate(h);
        string dump = Dump(tree);
        Assert.IsFalse(dump.Contains("not shown", StringComparison.Ordinal), dump);
        SemanticRecord button = FindElement(tree, SemanticRole.Button, "First");
        Assert.AreEqual("More", button.Properties.Description);
        SemanticRecord slider = FindElement(tree, SemanticRole.Slider);
        Assert.AreSame(label, slider.Properties.LabelledBy);
        SemanticRecord heading = FindElement(tree, SemanticRole.Heading, "Title");
        Assert.AreEqual(2, heading.Properties.Level);
        Assert.AreEqual(0, heading.ChildCount, "A heading folds its text into its name.");

        name.Value = "Second";
        Settle(h);
        Assert.AreEqual("Second", button.Properties.Name);
    }

    [TestMethod]
    public void HidingAndShowingANodeRemovesAndRestoresItsElements()
    {
        var visible = new Signal<bool>(true);
        using var h = Harness.Open(() => Column(Text("Keep"), Column(Button("Gone", () => { })).Visible(() => visible.Value)));
        SemanticTree tree = Activate(h);
        int before = tree.Count;
        visible.Value = false;
        Settle(h);
        Assert.IsFalse(Dump(tree).Contains("Gone", StringComparison.Ordinal));
        Assert.AreEqual(before - 1, tree.Count, "The hidden button's element was dropped.");
        visible.Value = true;
        Settle(h);
        StringAssert.Contains(Dump(tree), "Button 'Gone'");
    }

    [TestMethod]
    public void ControlsExposeTheirStates()
    {
        var on = new Signal<bool>(false);
        var level = new Signal<double>(30);
        var choice = new Signal<int>(1);
        using var h = Harness.Open(() => Column(
            CheckBox("Agree", () => on.Value, v => on.Value = v),
            Slider(() => level.Value, v => level.Value = v, 0, 100),
            RadioButtons(() => choice.Value, i => choice.Value = i, "One", "Two")), 600, 600);
        SemanticTree tree = Activate(h);
        SemanticRecord box = FindElement(tree, SemanticRole.CheckBox, "Agree");
        Assert.AreEqual(SemanticProperties.False, box.Properties.Toggled);
        tree.Perform(box.Id, new SemanticActionRequest(SemanticAction.Click));
        Settle(h);
        Assert.IsTrue(on.Value);
        Assert.AreEqual(SemanticProperties.True, box.Properties.Toggled);

        SemanticRecord slider = FindElement(tree, SemanticRole.Slider);
        Assert.AreEqual(30.0, slider.Properties.Number);
        Assert.AreEqual(100.0, slider.Properties.Maximum);
        tree.Perform(slider.Id, new SemanticActionRequest(SemanticAction.Increment));
        Settle(h);
        Assert.AreEqual(31.0, level.Value);
        Assert.AreEqual(31.0, slider.Properties.Number);
        tree.Perform(slider.Id, new SemanticActionRequest(SemanticAction.SetValue) { Number = 72.5 });
        Settle(h);
        Assert.AreEqual(72.5, level.Value);

        SemanticRecord one = FindElement(tree, SemanticRole.RadioButton, "One");
        SemanticRecord two = FindElement(tree, SemanticRole.RadioButton, "Two");
        Assert.AreEqual(SemanticProperties.True, two.Properties.Toggled);
        tree.Perform(one.Id, new SemanticActionRequest(SemanticAction.Click));
        Settle(h);
        Assert.AreEqual(0, choice.Value);
        Assert.AreEqual(SemanticProperties.True, one.Properties.Toggled);
        Assert.AreEqual(SemanticProperties.False, two.Properties.Toggled);
    }

    [TestMethod]
    public void AVirtualisedListGivesEachItemItsPlaceInTheWholeList()
    {
        int[] items = Enumerable.Range(0, 10_000).ToArray();
        ListNode<int, int>? list = null;
        using var h = Harness.Open(() => Column(list = List(() => items, i => i, i => Text("Item " + i.ToString(CultureInfo.InvariantCulture)).Height(20)).Height(100)), 200, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord listElement = FindElement(tree, SemanticRole.List);
        Assert.IsLessThan(40, listElement.ChildCount, "Only materialised items are elements.");
        SemanticRecord first = listElement.Children[0];
        Assert.AreEqual(SemanticRole.ListItem, first.Properties.Role);
        Assert.AreEqual(1, first.Properties.PositionInSet);
        Assert.AreEqual(10_000, first.Properties.SizeOfSet);

        list!.ScrollToIndex(5000);
        Settle(h);
        SemanticRecord shown = listElement.Children[0];
        Assert.IsGreaterThan(4900, shown.Properties.PositionInSet);
        Assert.AreEqual(10_000, shown.Properties.SizeOfSet);
        Assert.IsLessThan(40, tree.Count);
    }

    [TestMethod]
    public void BoundsFollowLayoutAndScrolling()
    {
        ScrollViewNode? scroll = null;
        using var h = Harness.Open(() => Column(Text("Top").Height(50), scroll = ScrollView(Column(Text("A").Height(30), Button("Deep", () => { }).Height(30)).Padding(0, 100)).Height(80)).Padding(10), 300, 400);
        SemanticTree tree = Activate(h);
        SemanticRecord view = FindElement(tree, SemanticRole.ScrollView);
        SemanticRecord deep = FindElement(tree, SemanticRole.Button, "Deep");
        Assert.AreEqual(10f, view.X);
        Assert.AreEqual(60f, view.Y);
        Assert.AreEqual(130f, deep.Y, "Relative to the scroll view: padding 100 plus the first child's 30.");
        scroll!.ScrollTo(0, 70);
        Settle(h);
        Assert.AreEqual(70.0, view.Properties.ScrollY);
        Assert.AreEqual(60f, deep.Y);
        Assert.AreEqual(60f, view.Y, "The scroll view itself did not move.");
    }

    [TestMethod]
    public void BoundsMirrorInRightToLeftLayout()
    {
        using var h = Harness.Open(() => Row(Button("First", () => { }).Width(50)).Direction(LayoutDirection.RightToLeft), 300, 100);
        SemanticTree tree = Activate(h);
        Assert.AreEqual(250f, FindElement(tree, SemanticRole.Button, "First").X);
    }

    [TestMethod]
    public void ATextFieldExposesItsTextLinesAndSelectionAndTakesEdits()
    {
        var text = new Signal<string>("Hello world");
        using var h = Harness.Open(() => Column(TextField(() => text.Value, v => text.Value = v).Placeholder("Name")), 300, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord field = FindElement(tree, SemanticRole.TextInput);
        Assert.AreEqual("Hello world", field.Properties.Value);
        Assert.AreEqual("Name", field.Properties.Placeholder);
        SemanticRecord run = field.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun);
        Assert.AreEqual("Hello world", run.Run!.Text);
        Assert.AreEqual(11, run.Run.CharacterCount);
        Assert.AreEqual(2, run.Run.WordCount);

        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.SetTextSelection) { SelectionAnchor = 0, SelectionFocus = 5 });
        Settle(h);
        Assert.AreEqual(5, field.Properties.SelectionFocus);
        tree.Perform(field.Id, new SemanticActionRequest(SemanticAction.ReplaceSelectedText) { Text = "Goodbye" });
        Settle(h);
        Assert.AreEqual("Goodbye world", text.Value);
        Assert.AreEqual("Goodbye world", field.Properties.Value);
        Assert.AreEqual("Goodbye world", field.ChildSpan.ToArray().Single(r => r.Kind == SemanticRecordKind.TextRun).Run!.Text);
    }

    [TestMethod]
    public void APasswordBoxDoesNotExposeItsText()
    {
        using var h = Harness.Open(() => PasswordBox("secret"), 300, 100);
        SemanticTree tree = Activate(h);
        SemanticRecord field = FindElement(tree, SemanticRole.PasswordInput);
        Assert.IsNull(field.Properties.Value);
        Assert.IsFalse(Dump(tree).Contains("secret", StringComparison.Ordinal));
    }

    [TestMethod]
    public void APopupsContentIsPartOfItsWindowsTreeWhereItsSurfaceIs()
    {
        var open = new Signal<bool>(false);
        Node? anchor = null;
        using var h = Harness.Open(() => Column(Row(anchor = Button("Menu", () => open.Value = true)).Padding(40),
            ShowPopup(() => open.Value, () => Column(Button("Item", () => { })).Role(SemanticRole.Menu), new PopupOptions { Anchor = anchor })), 400, 300);
        SemanticTree tree = Activate(h);
        Assert.IsFalse(Dump(tree).Contains("Item", StringComparison.Ordinal));
        open.Value = true;
        Settle(h);
        SemanticRecord menu = FindElement(tree, SemanticRole.Menu);
        SemanticRecord item = FindElement(tree, SemanticRole.Button, "Item");
        Rect placement = ((PopupNode)FindPopup(h.Root)).Placement;
        SemanticTree.ToWindow(menu.Node!, out _, out float x, out float y);
        Assert.AreEqual(placement.X, x);
        Assert.AreEqual(placement.Y, y);
        Assert.IsNotNull(item);
        open.Value = false;
        Settle(h);
        Assert.IsFalse(Dump(tree).Contains("Item", StringComparison.Ordinal));
    }

    private static Node FindPopup(Node node)
    {
        if (node is PopupNode)
            return node;
        foreach (Node child in node.Children)
        {
            if (FindPopup(child) is { } found)
                return found;
        }

        return null!;
    }

    [TestMethod]
    public void AnAnnouncementIsALiveRegionOfTheWindow()
    {
        using var h = Harness.Open(() => Text("x"));
        SemanticTree tree = Activate(h);
        h.Host.Announce("Saved");
        Settle(h);
        SemanticRecord status = FindElement(tree, SemanticRole.Status, "Saved");
        Assert.AreEqual(LiveRegion.Polite, status.Properties.Live);
        h.Host.Announce("Saved");
        Settle(h);
        Assert.AreNotEqual(status.Id, FindElement(tree, SemanticRole.Status, "Saved").Id, "The same message again is a new element, so it is read again.");
    }

    [TestMethod]
    public void IdleAndRepeatedFramesAllocateNothingWhileActive()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        Activate(h);
        Node root = h.Root;
        for (int i = 0; i < 3; i++)
        {
            root.InvalidateOwnPaint();
            Settle(h);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
        {
            root.InvalidateOwnPaint();
            Settle(h);
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("allocation: 50 repaints with an active semantic tree: " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void TheTreeCostsNothingPerFrameWhileInactive()
    {
        var count = new Signal<int>(0);
        using var h = Harness.Open(() => Counter(count));
        for (int i = 0; i < 3; i++)
        {
            count.Value++;
            Settle(h);
        }

        // Counted from the second round: the first warms its call sites, which a Native AOT executable resolves
        // on first use.
        long before = 0;
        for (int i = 0; i <= 20; i++)
        {
            if (i == 1)
                before = GC.GetAllocatedBytesForCurrentThread();
            h.Root.InvalidateOwnPaint();
            Settle(h);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(0, h.Host.Semantics!.Count);
    }

    [TestMethod]
    public void ChurnKeepsTheTreeConsistent()
    {
        var items = new StateList<int>();
        var mode = new Signal<int>(0);
        using var h = Harness.Open(() => Column(
            For(() => items, i => i, i => Button("B" + i.ToString(CultureInfo.InvariantCulture), () => { })),
            Dynamic(() => mode.Value switch { 0 => Text("zero"), 1 => Button("one", () => { }), _ => null })), 400, 2000);
        SemanticTree tree = Activate(h);
        var random = new Random(7);
        for (int step = 0; step < 200; step++)
        {
            switch (random.Next(4))
            {
                case 0:
                    items.Add(step);
                    break;
                case 1 when items.Count > 0:
                    items.RemoveAt(random.Next(items.Count));
                    break;
                case 2 when items.Count > 1:
                    items.Move(0, items.Count - 1);
                    break;
                default:
                    mode.Value = random.Next(3);
                    break;
            }

            Settle(h);
            CheckConsistent(tree);
            _ = AccessKitUpdate(tree);
        }
    }

    [TestMethod]
    public void LiveWindowTitleUpdatesFollowAppWindowTitle()
    {
        // Without Window.Control: AppWindow is created lazily and still drives the window element's name.
        using (var h = Harness.Open(() => Column(Button("Rename", () => AppWindow.Current.Title = "From button"))))
        {
            SemanticTree tree = Activate(h);
            Assert.AreEqual("Test", tree.Root!.Properties.Name);
            var sent = new List<SemanticRecord>();
            h.Window.Accessibility!.Delivery = _ => tree.TakeUpdate(false, sent);
            int changes = h.Window.Accessibility.Changes;

            h.Host.AppWindow.Title = "Updated";
            Settle(h);
            Assert.AreEqual("Updated", tree.Root.Properties.Name);
            Assert.AreEqual("Updated", h.Host.ReadAccessibility()!.Name);
            Assert.AreEqual(changes + 1, h.Window.Accessibility.Changes);
            Assert.HasCount(1, sent);
            Assert.AreSame(tree.Root, sent[0]);

            // Setting the same title sends nothing.
            sent.Clear();
            h.Host.AppWindow.Title = "Updated";
            Settle(h);
            Assert.AreEqual(changes + 1, h.Window.Accessibility.Changes);
            Assert.IsEmpty(sent);

            // A handler changing AppWindow.Current.Title updates the tree as well.
            SemanticRecord button = FindElement(tree, SemanticRole.Button, "Rename");
            Assert.IsTrue(tree.Perform(button.Id, new SemanticActionRequest(SemanticAction.Click)));
            Settle(h);
            Assert.AreEqual("From button", tree.Root.Properties.Name);
            Assert.HasCount(1, sent);
            Assert.AreSame(tree.Root, sent[0]);
        }

        // With Window.Control: early, inactive and live changes are followed.
        var control = new AppWindow { Title = "Initial" };
        using (var h = Harness.Open(new Window("Fallback", () => Text("x")) { Control = control }))
        {
            SemanticTree tree = h.Host.Semantics!;
            Assert.IsFalse(tree.IsActive);
            control.Title = "Before activate";
            Settle(h);
            Assert.AreEqual(0, tree.Count);

            Activate(h);
            Assert.AreEqual("Before activate", tree.Root!.Properties.Name);

            control.Title = "Live";
            Settle(h);
            Assert.AreEqual("Live", tree.Root.Properties.Name);
            Assert.AreEqual("Live", h.Host.ReadAccessibility()!.Name);
        }
    }

    /// <summary>Every element is its parent's child, every child's parent is the element, identifiers are unique.</summary>
    internal static void CheckConsistent(SemanticTree tree)
    {
        var seen = new HashSet<ulong>();
        Visit(tree.Root!);
        Assert.AreEqual(tree.Count, seen.Count, "Every element is reachable and none is unreachable.");

        void Visit(SemanticRecord record)
        {
            Assert.IsTrue(seen.Add(record.Id), "An element appears twice.");
            Assert.IsFalse(record.Dropped);
            if (record.Node is { } node)
                Assert.AreSame(record, node.SemanticRecord);
            for (int i = 0; i < record.ChildCount; i++)
            {
                Assert.AreSame(record, record.Children[i].Parent);
                Visit(record.Children[i]);
            }
        }
    }

    /// <summary>Consumes the pending changes as the platform would, without AccessKit (the native tests write real updates).</summary>
    private static int AccessKitUpdate(SemanticTree tree) => tree.TakeUpdate(false, []).Length;

    [TestMethod]
    public void ReadRootAndFocusedElementIdReflectActiveTreeAndFocusChanges()
    {
        using var h = Harness.Open(() => Column(Button("First"), Button("Second")));
        Fuju.Platform.AccessibilityTree tree = h.Host.Semantics!;
        Assert.IsFalse(tree.IsActive);

        AccessibleElement? root = tree.ReadRoot();
        Assert.IsTrue(tree.IsActive);
        Assert.IsNotNull(root);
        Assert.AreEqual(SemanticRole.Window, root.Role);
        Assert.AreEqual(root.Id, tree.FocusedElementId);

        AccessibleElement second = root.DescendantsAndSelf().Single(e => e.Role == SemanticRole.Button && e.Name == "Second");
        Assert.IsTrue(tree.Perform(second.Id, new SemanticActionRequest(SemanticAction.Focus)));
        Settle(h);
        Assert.AreEqual(second.Id, tree.FocusedElementId);
    }

    [TestMethod]
    public void ScrollActionsBlurDisabledScrollIntoViewRestartAndTransformBoundsWorkCleanly()
    {
        var tx = new Signal<float>(20);
        var ty = new Signal<float>(10);
        var scale = new Signal<float>(1f);
        ScrollViewNode scroller = null!;
        StackLayout disabledInside = null!;
        StackLayout transformed = null!;

        using var h = Harness.Open(() => Column(
            scroller = ScrollView(Column(
                    transformed = Stack().Width(40).Height(20).Background(Color.Rgb(200, 0, 0))
                        .AccessibleName("Moved")
                        .Style(() => new Fuju.Styling.Style().Translate(tx.Value, ty.Value).Scale(scale.Value)),
                    Spacer().Width(200).Height(240),
                    disabledInside = Button("Far", () => { }).Enabled(false)),
                ScrollAxes.Both).Width(100).Height(100)), width: 200, height: 200);

        SemanticTree tree = Activate(h);
        SemanticRecord scrollEl = FindElement(tree, SemanticRole.ScrollView);

        // ScrollDown / ScrollUp / ScrollRight / ScrollLeft / SetScrollOffset.
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.ScrollDown)));
        Settle(h);
        Assert.IsGreaterThan(0f, scroller.ScrollOffset.Y);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.ScrollRight)));
        Settle(h);
        Assert.IsGreaterThan(0f, scroller.ScrollOffset.X);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.SetScrollOffset) { Point = new Point(30, 80) }));
        Settle(h);
        Assert.AreEqual(new Point(30, 80), scroller.ScrollOffset);

        // ScrollIntoView works even on a disabled node.
        SemanticRecord disabledEl = FindElement(tree, SemanticRole.Button, "Far");
        Assert.IsTrue(tree.Perform(disabledEl.Id, new SemanticActionRequest(SemanticAction.ScrollIntoView)));
        Settle(h);
        Assert.IsGreaterThan(80f, scroller.ScrollOffset.Y);

        // Blur clears focus from focused ScrollView.
        scroller.Focus();
        Settle(h);
        Assert.IsTrue(scroller.IsFocused);
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.Blur)));
        Settle(h);
        Assert.IsFalse(scroller.IsFocused);

        // Transform updates AccessibleElement.Bounds and returning to identity restores exact layout bounds.
        Assert.IsTrue(tree.Perform(scrollEl.Id, new SemanticActionRequest(SemanticAction.SetScrollOffset) { Point = Point.Zero }));
        Settle(h);
        Rect atTranslated = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(20f, atTranslated.X, 0.5f);
        Assert.AreEqual(10f, atTranslated.Y, 0.5f);

        scale.Value = 2f;
        Settle(h);
        Rect atScaled = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(80f, atScaled.Width, 1f);
        Assert.AreEqual(40f, atScaled.Height, 1f);

        tx.Value = 0f;
        ty.Value = 0f;
        scale.Value = 1f;
        Settle(h);
        Rect atIdentity = h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.Name == "Moved").Bounds;
        Assert.AreEqual(new Rect(0, 0, 40, 20), atIdentity);

        // Deactivate -> Activate lifecycle keeps tree consistent.
        h.Host.Semantics!.Deactivate();
        h.Platform.DrainPosted();
        Assert.IsFalse(h.Host.Semantics.IsActive);
        SemanticTree restarted = Activate(h);
        Assert.IsTrue(restarted.IsActive);
        CheckConsistent(restarted);
    }
}
